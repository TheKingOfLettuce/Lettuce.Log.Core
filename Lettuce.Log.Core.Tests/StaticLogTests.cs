namespace Lettuce.Log.Core.Tests {
    /// <summary>
    /// <see cref="Log"/> is global state, keep every test that touches it in this class so they never run in parallel
    /// </summary>
    public class StaticLogTests {
        [Fact]
        public void ReassignLogger_Null_ThrowsAndKeepsLogger() {
            Logger current = Log.Logger;

            Assert.Throws<ArgumentException>(() => Log.ReassignLogger(null!));

            Assert.Same(current, Log.Logger);
        }

        [Theory]
        [InlineData(true, 1)]
        [InlineData(false, 0)]
        public void ReassignLogger_DisposesPreviousWhenAsked(bool disposePrevious, int expectedDisposes) {
            DisposableDestination destination = new DisposableDestination();
            Logger previous = new Logger("{Message}");
            previous.AddDestination(destination);
            Log.ReassignLogger(previous);
            Logger next = new Logger("{Message}");

            Log.ReassignLogger(next, disposePrevious);

            Assert.Same(next, Log.Logger);
            Assert.Equal(expectedDisposes, destination.DisposeCount);
        }

        [Fact]
        public void ReassignLogger_SameInstance_IsNotDisposed() {
            DisposableDestination destination = new DisposableDestination();
            Logger logger = new Logger("{Message}");
            logger.AddDestination(destination);
            Log.ReassignLogger(logger);

            Log.ReassignLogger(logger);

            Assert.Equal(0, destination.DisposeCount);
        }

        [Fact]
        public void LevelMethods_ForwardToTheWrappedLogger() {
            Logger logger = new Logger("{Key} {Message}", LogEventLevel.VERBOSE);
            RecordingDestination destination = new RecordingDestination();
            logger.AddDestination(destination);
            Log.ReassignLogger(logger);
            ILogFormatter[] formats = { new FakeFormatter("{Key}", "value") };

            Log.Verbose("v", formats);
            Log.Debug("d", formats);
            Log.Info("i", formats);
            Log.Warning("w", formats);
            Log.Error("e", formats);
            Log.Fatal("f", formats);
            Log.LogMessage(LogEventLevel.INFORMATION, "m", formats);

            Assert.Equal(new[] {
                ("value v", LogEventLevel.VERBOSE),
                ("value d", LogEventLevel.DEBUG),
                ("value i", LogEventLevel.INFORMATION),
                ("value w", LogEventLevel.WARNING),
                ("value e", LogEventLevel.ERROR),
                ("value f", LogEventLevel.FATAL),
                ("value m", LogEventLevel.INFORMATION)
            }, destination.Entries);
        }
    }
}
