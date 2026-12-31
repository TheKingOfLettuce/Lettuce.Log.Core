namespace Lettuce.Log.Core.Tests {
    public class LoggerTests {
        [Fact]
        public void Constructor_NullTemplate_Throws() {
            Assert.Throws<ArgumentNullException>(() => new Logger(null!));
        }

        [Fact]
        public void CurrentLevel_DefaultsToInformation() {
            using Logger logger = new Logger("{Message}");

            Assert.Equal(LogEventLevel.INFORMATION, logger.CurrentLevel);
        }

        [Fact]
        public void CurrentLevel_UsesStartingLevel() {
            using Logger logger = new Logger("{Message}", LogEventLevel.ERROR);

            Assert.Equal(LogEventLevel.ERROR, logger.CurrentLevel);
        }

        [Theory]
        [InlineData(LogEventLevel.VERBOSE)]
        [InlineData(LogEventLevel.DEBUG)]
        [InlineData(LogEventLevel.INFORMATION)]
        [InlineData(LogEventLevel.WARNING)]
        [InlineData(LogEventLevel.ERROR)]
        [InlineData(LogEventLevel.FATAL)]
        public void LogMessage_OnlyLogsAtOrAboveCurrentLevel(LogEventLevel current) {
            using Logger logger = new Logger("{Message}", current);
            RecordingDestination destination = new RecordingDestination();
            logger.AddDestination(destination);
            LogEventLevel[] levels = Enum.GetValues<LogEventLevel>();

            foreach (LogEventLevel level in levels) {
                logger.LogMessage(level, "hello");
            }

            Assert.Equal(levels.Where(level => level >= current), destination.Entries.Select(entry => entry.Level));
        }

        [Fact]
        public void ChangeLevel_AppliesToLaterMessages() {
            using Logger logger = new Logger("{Message}");
            RecordingDestination destination = new RecordingDestination();
            logger.AddDestination(destination);

            logger.Debug("filtered");
            logger.ChangeLevel(LogEventLevel.DEBUG);
            logger.Debug("logged");

            Assert.Equal(LogEventLevel.DEBUG, logger.CurrentLevel);
            Assert.Equal(new[] { "logged" }, destination.Messages);
        }

        [Fact]
        public void LevelMethods_LogMessageAndFormatsAtTheirLevel() {
            using Logger logger = new Logger("{Key} {Message}", LogEventLevel.VERBOSE);
            RecordingDestination destination = new RecordingDestination();
            logger.AddDestination(destination);
            ILogFormatter[] formats = { new FakeFormatter("{Key}", "value") };

            logger.Verbose("v", formats);
            logger.Debug("d", formats);
            logger.Info("i", formats);
            logger.Warning("w", formats);
            logger.Error("e", formats);
            logger.Fatal("f", formats);

            Assert.Equal(new[] {
                ("value v", LogEventLevel.VERBOSE),
                ("value d", LogEventLevel.DEBUG),
                ("value i", LogEventLevel.INFORMATION),
                ("value w", LogEventLevel.WARNING),
                ("value e", LogEventLevel.ERROR),
                ("value f", LogEventLevel.FATAL)
            }, destination.Entries);
        }

        [Fact]
        public void LogMessage_WithoutDestinations_DoesNotFormat() {
            using Logger logger = new Logger("{Key}");
            FakeFormatter formatter = new FakeFormatter("{Key}", "value");
            logger.AddFormatter(formatter);

            logger.Info("hello");

            Assert.Equal(0, formatter.FormatCalls);
        }

        [Fact]
        public void LogMessage_AfterDispose_DoesNothing() {
            Logger logger = new Logger("{Message}");
            RecordingDestination destination = new RecordingDestination();
            logger.AddDestination(destination);
            logger.Dispose();

            logger.Fatal("hello");

            Assert.Empty(destination.Entries);
        }

        [Fact]
        public void ConcurrentLoggingAndAdding_LosesNothing() {
            const int count = 1000;
            using Logger logger = new Logger("{Message}");
            RecordingDestination destination = new RecordingDestination();
            RecordingDestination[] added = Enumerable.Range(0, count).Select(_ => new RecordingDestination()).ToArray();
            logger.AddDestination(destination);

            Parallel.For(0, count, i => {
                logger.Info(i.ToString());
                logger.AddDestination(added[i]);
            });

            Assert.Equal(
                Enumerable.Range(0, count),
                destination.Messages.Select(int.Parse).OrderBy(number => number));

            logger.Info("last");
            Assert.All(added, item => Assert.Equal("last", item.Messages.Last()));
        }
    }
}
