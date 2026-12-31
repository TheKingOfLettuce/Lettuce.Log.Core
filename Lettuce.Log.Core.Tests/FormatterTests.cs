namespace Lettuce.Log.Core.Tests {
    public class FormatterTests {
        private static (Logger Logger, RecordingDestination Destination) CreateLogger(string template) {
            Logger logger = new Logger(template);
            RecordingDestination destination = new RecordingDestination();
            logger.AddDestination(destination);
            return (logger, destination);
        }

        [Theory]
        [InlineData("", "")]
        [InlineData("no keys", "no keys")]
        [InlineData("{Message}", "hello")]
        [InlineData("{Message}{Message}", "hellohello")]
        [InlineData("<{Message}> - <{Message}>", "<hello> - <hello>")]
        [InlineData("{message} {Unknown}", "{message} {Unknown}")]
        [InlineData("{Level}|{Message}", "INFORMATION|hello")]
        public void BuiltInKeys_AreFilledIn(string template, string expected) {
            (Logger logger, RecordingDestination destination) = CreateLogger(template);

            logger.Info("hello");

            Assert.Equal(expected, Assert.Single(destination.Messages));
        }

        [Theory]
        [InlineData(LogEventLevel.VERBOSE, "    VERBOSE")]
        [InlineData(LogEventLevel.DEBUG, "      DEBUG")]
        [InlineData(LogEventLevel.INFORMATION, "INFORMATION")]
        [InlineData(LogEventLevel.WARNING, "    WARNING")]
        [InlineData(LogEventLevel.ERROR, "      ERROR")]
        [InlineData(LogEventLevel.FATAL, "      FATAL")]
        [InlineData((LogEventLevel)42, "         42")]
        public void Level_IsPaddedToTheSameWidth(LogEventLevel level, string expected) {
            (Logger logger, RecordingDestination destination) = CreateLogger("{Level}");
            logger.ChangeLevel(LogEventLevel.VERBOSE);

            logger.LogMessage(level, "hello");

            Assert.Equal(expected, Assert.Single(destination.Messages));
        }

        [Fact]
        public void AddFormatter_Null_Throws() {
            using Logger logger = new Logger("{Message}");

            Assert.Throws<ArgumentNullException>(() => logger.AddFormatter(null!));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void AddFormatter_NullOrEmptyKey_Throws(string? key) {
            using Logger logger = new Logger("{Message}");

            Assert.Throws<ArgumentException>(() => logger.AddFormatter(new FakeFormatter(key!, "value")));
        }

        [Fact]
        public void AddFormatter_AfterDispose_Throws() {
            Logger logger = new Logger("{Message}");
            logger.Dispose();

            Assert.Throws<ObjectDisposedException>(() => logger.AddFormatter(new FakeFormatter("{Key}", "value")));
        }

        [Fact]
        public void Formatters_ReplaceTheirKeys() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{A}-{Message}-{B}");
            logger.AddFormatter(new FakeFormatter("{B}", "second"));
            logger.AddFormatter(new FakeFormatter("{A}", "first"));

            logger.Info("hello");

            Assert.Equal("first-hello-second", Assert.Single(destination.Messages));
        }

        [Fact]
        public void Formatter_SameKeyAddedTwice_FirstWins() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{Key}");
            logger.AddFormatter(new FakeFormatter("{Key}", "first"));
            logger.AddFormatter(new FakeFormatter("{Key}", "second"));

            logger.Info("hello");

            Assert.Equal("first", Assert.Single(destination.Messages));
        }

        [Fact]
        public void Formatter_KeyIsReadOnceAndValueIsReadPerMessage() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{Count}");
            FakeFormatter formatter = new FakeFormatter("{Count}", call => call.ToString());
            logger.AddFormatter(formatter);

            logger.Info("hello");
            logger.Info("hello");

            Assert.Equal(new[] { "1", "2" }, destination.Messages);
            Assert.Equal(1, formatter.KeyReads);
        }

        [Fact]
        public void Formatter_RepeatedKey_UsesTheSameValueWithinAMessage() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{Count} {Message} {Count}");
            logger.AddFormatter(new FakeFormatter("{Count}", call => call.ToString()));

            logger.Info("a");
            logger.Info("b");

            Assert.Equal(new[] { "1 a 1", "2 b 2" }, destination.Messages);
        }

        [Fact]
        public void Formatter_NotInTemplate_IsNotCalled() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{Message}");
            FakeFormatter formatter = new FakeFormatter("{Key}", "value");
            logger.AddFormatter(formatter);

            logger.Info("hello");

            Assert.Equal("hello", Assert.Single(destination.Messages));
            Assert.Equal(0, formatter.FormatCalls);
        }

        [Fact]
        public void Formatter_FilteredMessage_IsNotCalled() {
            (Logger logger, _) = CreateLogger("{Key}");
            FakeFormatter formatter = new FakeFormatter("{Key}", "value");
            logger.AddFormatter(formatter);

            logger.Debug("hello");

            Assert.Equal(0, formatter.FormatCalls);
        }

        [Fact]
        public void KeysInsideMessagesAndValues_AreLeftAsIs() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{Key} {Message}");
            logger.AddFormatter(new FakeFormatter("{Key}", "{Message}"));

            logger.Info("{Level} {Key}");

            Assert.Equal("{Message} {Level} {Key}", Assert.Single(destination.Messages));
        }

        [Fact]
        public void DynamicFormatter_OnlyAppliesToItsOwnMessage() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{Key} {Message}");

            logger.Info("a", new ILogFormatter[] { new FakeFormatter("{Key}", "value") });
            logger.Info("b");

            Assert.Equal(new[] { "value a", "{Key} b" }, destination.Messages);
        }

        [Fact]
        public void DynamicFormatter_DoesNotOverrideLoggerFormatter() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{A} {B}");
            logger.AddFormatter(new FakeFormatter("{A}", "logger"));

            logger.Info("hello", new ILogFormatter[] {
                new FakeFormatter("{A}", "dynamic"),
                new FakeFormatter("{B}", "dynamic")
            });

            Assert.Equal("logger dynamic", Assert.Single(destination.Messages));
        }
    }
}
