namespace Lettuce.Log.Core.Tests {
    /// <summary>
    /// The logger reuses the split template between messages with the same dynamic keys,
    /// these make sure it is never reused when it should not be
    /// </summary>
    public class DynamicFormatterCacheTests {
        private static (Logger Logger, RecordingDestination Destination) CreateLogger(string template) {
            Logger logger = new Logger(template);
            RecordingDestination destination = new RecordingDestination();
            logger.AddDestination(destination);
            return (logger, destination);
        }

        private static ILogFormatter[] Formats(params (string Key, string Value)[] formats)
            => formats.Select(format => (ILogFormatter)new FakeFormatter(format.Key, format.Value)).ToArray();

        [Fact]
        public void SameKeys_UseTheValuesOfEachMessage() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{A}/{B} {Message}");

            logger.Info("x", Formats(("{A}", "a1"), ("{B}", "b1")));
            logger.Info("y", Formats(("{A}", "a2"), ("{B}", "b2")));

            Assert.Equal(new[] { "a1/b1 x", "a2/b2 y" }, destination.Messages);
        }

        [Fact]
        public void SameKeys_InADifferentOrder_UseTheRightValues() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{A}/{B}");

            logger.Info("x", Formats(("{A}", "a1"), ("{B}", "b1")));
            logger.Info("x", Formats(("{B}", "b2"), ("{A}", "a2")));

            Assert.Equal(new[] { "a1/b1", "a2/b2" }, destination.Messages);
        }

        [Fact]
        public void ChangingKeySets_AreSplitAgain() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{A}/{B}");

            for (int i = 0; i < 2; i++) {
                logger.Info("x", Formats(("{A}", "a")));
                logger.Info("x", Formats(("{B}", "b")));
                logger.Info("x", Formats(("{A}", "a"), ("{B}", "b")));
                logger.Info("x", Array.Empty<ILogFormatter>());
                logger.Info("x");
            }

            string[] expected = { "a/{B}", "{A}/b", "a/b", "{A}/{B}", "{A}/{B}" };
            Assert.Equal(expected.Concat(expected), destination.Messages);
        }

        [Fact]
        public void AddFormatter_AfterLogging_TakesPriorityOverDynamicFormatter() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{A}/{B}");
            ILogFormatter[] formats = Formats(("{A}", "dynamic"), ("{B}", "dynamic"));

            logger.Info("x", formats);
            logger.AddFormatter(new FakeFormatter("{A}", "logger"));
            logger.Info("x", formats);

            Assert.Equal(new[] { "dynamic/dynamic", "logger/dynamic" }, destination.Messages);
        }

        [Fact]
        public void DuplicateKeys_FirstWins() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{A}");
            FakeFormatter unused = new FakeFormatter("{A}", "second");

            logger.Info("x", new ILogFormatter[] { new FakeFormatter("{A}", "first"), unused });
            logger.Info("x", new ILogFormatter[] { new FakeFormatter("{A}", "first"), unused });

            Assert.Equal(new[] { "first", "first" }, destination.Messages);
            Assert.Equal(0, unused.FormatCalls);
        }

        [Fact]
        public void DuplicateKeys_DoNotReuseTheSplitOfDifferentKeys() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{A}/{B}");

            logger.Info("x", Formats(("{A}", "a"), ("{B}", "b")));
            logger.Info("x", Formats(("{A}", "first"), ("{A}", "second")));

            Assert.Equal(new[] { "a/b", "first/{B}" }, destination.Messages);
        }

        [Fact]
        public void RepeatedKey_ReadsTheValueOncePerMessage() {
            (Logger logger, RecordingDestination destination) = CreateLogger("{Count} {Message} {Count}");
            ILogFormatter[] formats = { new FakeFormatter("{Count}", call => call.ToString()) };

            logger.Info("a", formats);
            logger.Info("b", formats);

            Assert.Equal(new[] { "1 a 1", "2 b 2" }, destination.Messages);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void NullOrEmptyKey_ThrowsAndLaterMessagesStillWork(string? key) {
            (Logger logger, RecordingDestination destination) = CreateLogger("{A}");
            logger.Info("x", Formats(("{A}", "before")));

            Assert.Throws<ArgumentException>(() => logger.Info("x", Formats((key!, "value"))));
            logger.Info("x", Formats(("{A}", "after")));

            Assert.Equal(new[] { "before", "after" }, destination.Messages);
        }

        [Fact]
        public void SameKeys_AllocateFarLessThanSplittingAgain() {
            Logger logger = new Logger("{A} {B} {C} {Message}");
            logger.AddDestination(new DiscardingDestination());
            // every call site has its own formatters, only the keys are shared
            ILogFormatter[][] sameKeys = Enumerable.Range(0, 100)
                .Select(i => Formats(("{A}", "a" + i), ("{B}", "b" + i), ("{C}", "c" + i))).ToArray();
            ILogFormatter[][] changingKeys = Enumerable.Range(0, 100)
                .Select(i => i % 2 == 0
                    ? Formats(("{A}", "a"), ("{B}", "b"), ("{C}", "c"))
                    : Formats(("{C}", "c"), ("{B}", "b"), ("{A}", "a"))).ToArray();

            long reused = MeasureAllocations(logger, sameKeys);
            long splitAgain = MeasureAllocations(logger, changingKeys);

            Assert.True(reused * 3 < splitAgain, $"reused: {reused} bytes, split again: {splitAgain} bytes");
        }

        private static long MeasureAllocations(Logger logger, ILogFormatter[][] formats) {
            long start = 0;
            // the first round is a warm up
            for (int round = 0; round < 2; round++) {
                start = GC.GetAllocatedBytesForCurrentThread();
                foreach (ILogFormatter[] format in formats) {
                    logger.Info("hello", format);
                }
            }
            return GC.GetAllocatedBytesForCurrentThread() - start;
        }

        [Fact]
        public void ConcurrentLogging_WithDifferentKeySets_NeverMixesValues() {
            const int count = 20000;
            (Logger logger, RecordingDestination destination) = CreateLogger("{A}/{B}/{Message}");

            Parallel.For(0, count, i => {
                (string, string) a = ("{A}", "a" + i);
                (string, string) b = ("{B}", "b" + i);
                logger.Info(i.ToString(), (i % 3) switch {
                    0 => Formats(a, b),
                    1 => Formats(b, a),
                    _ => Formats(a)
                });
            });

            IEnumerable<string> expected = Enumerable.Range(0, count)
                .Select(i => i % 3 == 2 ? $"a{i}/{{B}}/{i}" : $"a{i}/b{i}/{i}");
            Assert.Equal(expected.OrderBy(m => m, StringComparer.Ordinal), destination.Messages.OrderBy(m => m, StringComparer.Ordinal));
        }

        private sealed class DiscardingDestination : ILogDestination {
            public void LogMessage(string message, LogEventLevel level) { }
        }
    }
}
