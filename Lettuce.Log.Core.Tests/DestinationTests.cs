namespace Lettuce.Log.Core.Tests {
    public class DestinationTests {
        [Fact]
        public void AddDestination_Null_Throws() {
            using Logger logger = new Logger("{Message}");

            Assert.Throws<ArgumentNullException>(() => logger.AddDestination(null!));
        }

        [Fact]
        public void AddDestination_AfterDispose_Throws() {
            Logger logger = new Logger("{Message}");
            logger.Dispose();

            Assert.Throws<ObjectDisposedException>(() => logger.AddDestination(new RecordingDestination()));
        }

        [Fact]
        public void Destination_ReceivesFormattedMessageAndLevel() {
            using Logger logger = new Logger("[{Message}]");
            RecordingDestination destination = new RecordingDestination();
            logger.AddDestination(destination);

            logger.Warning("hello");

            Assert.Equal(("[hello]", LogEventLevel.WARNING), Assert.Single(destination.Entries));
        }

        [Fact]
        public void AllDestinations_ReceiveMessagesInOrder() {
            using Logger logger = new Logger("{Message}");
            RecordingDestination first = new RecordingDestination();
            RecordingDestination second = new RecordingDestination();
            logger.AddDestination(first);
            logger.AddDestination(second);

            logger.Info("one");
            logger.Info("two");

            Assert.Equal(new[] { "one", "two" }, first.Messages);
            Assert.Equal(new[] { "one", "two" }, second.Messages);
        }

        [Fact]
        public void Destination_OnlyReceivesMessagesLoggedAfterItWasAdded() {
            using Logger logger = new Logger("{Message}");
            RecordingDestination destination = new RecordingDestination();

            logger.Info("before");
            logger.AddDestination(destination);
            logger.Info("after");

            Assert.Equal(new[] { "after" }, destination.Messages);
        }

        [Fact]
        public void ThrowingDestination_DoesNotStopOthersAndIsReported() {
            using Logger logger = new Logger("{Message}");
            InvalidOperationException exception = new InvalidOperationException("broken");
            ThrowingDestination broken = new ThrowingDestination(exception);
            RecordingDestination working = new RecordingDestination();
            logger.AddDestination(broken);
            logger.AddDestination(working);
            List<(ILogDestination, Exception)> errors = new();
            logger.DestinationError += (destination, e) => errors.Add((destination, e));

            logger.Info("hello");

            Assert.Equal(new[] { "hello" }, working.Messages);
            Assert.Equal((broken, exception), Assert.Single(errors));
        }

        [Fact]
        public void ThrowingDestination_WithoutErrorHandler_DoesNotThrow() {
            using Logger logger = new Logger("{Message}");
            RecordingDestination working = new RecordingDestination();
            logger.AddDestination(new ThrowingDestination(new InvalidOperationException()));
            logger.AddDestination(working);

            logger.Info("hello");

            Assert.Equal(new[] { "hello" }, working.Messages);
        }

        [Fact]
        public void ThrowingErrorHandler_DoesNotStopOtherDestinations() {
            using Logger logger = new Logger("{Message}");
            RecordingDestination working = new RecordingDestination();
            logger.AddDestination(new ThrowingDestination(new InvalidOperationException()));
            logger.AddDestination(working);
            logger.DestinationError += (_, _) => throw new InvalidOperationException("broken handler");

            logger.Info("hello");

            Assert.Equal(new[] { "hello" }, working.Messages);
        }

        [Fact]
        public void Dispose_DisposesEachDisposableDestinationOnce() {
            Logger logger = new Logger("{Message}");
            DisposableDestination first = new DisposableDestination();
            DisposableDestination second = new DisposableDestination();
            logger.AddDestination(first);
            logger.AddDestination(new RecordingDestination());
            logger.AddDestination(second);

            logger.Dispose();
            logger.Dispose();

            Assert.Equal(1, first.DisposeCount);
            Assert.Equal(1, second.DisposeCount);
        }

        [Fact]
        public void Dispose_ThrowingDestination_StillDisposesOthersAndIsReported() {
            Logger logger = new Logger("{Message}");
            InvalidOperationException exception = new InvalidOperationException("broken");
            ThrowingDestination broken = new ThrowingDestination(exception);
            DisposableDestination working = new DisposableDestination();
            logger.AddDestination(broken);
            logger.AddDestination(working);
            List<(ILogDestination, Exception)> errors = new();
            logger.DestinationError += (destination, e) => errors.Add((destination, e));

            logger.Dispose();

            Assert.Equal(1, working.DisposeCount);
            Assert.Equal((broken, exception), Assert.Single(errors));
        }
    }
}
