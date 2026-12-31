namespace Lettuce.Log.Core.Tests {
    /// <summary>
    /// Destination that records everything sent to it
    /// </summary>
    internal class RecordingDestination : ILogDestination {
        private readonly List<(string Message, LogEventLevel Level)> _entries = new();

        public IReadOnlyList<(string Message, LogEventLevel Level)> Entries {
            get {
                lock (_entries) {
                    return _entries.ToArray();
                }
            }
        }

        public IEnumerable<string> Messages => Entries.Select(entry => entry.Message);

        public void LogMessage(string message, LogEventLevel level) {
            lock (_entries) {
                _entries.Add((message, level));
            }
        }
    }

    internal sealed class DisposableDestination : RecordingDestination, IDisposable {
        public int DisposeCount { get; private set; }

        public void Dispose() => DisposeCount++;
    }

    /// <summary>
    /// Destination that throws the given exception when logging and disposing
    /// </summary>
    internal sealed class ThrowingDestination : ILogDestination, IDisposable {
        private readonly Exception _exception;

        public ThrowingDestination(Exception exception) => _exception = exception;

        public void LogMessage(string message, LogEventLevel level) => throw _exception;

        public void Dispose() => throw _exception;
    }

    /// <summary>
    /// Formatter with a configurable key and value that counts how often it is used
    /// </summary>
    internal sealed class FakeFormatter : ILogFormatter {
        private readonly string _key;
        private readonly Func<int, string> _getFormat;

        public FakeFormatter(string key, string value) : this(key, _ => value) { }

        /// <param name="key">the format key</param>
        /// <param name="getFormat">given the number of the call, starting at 1, returns the value</param>
        public FakeFormatter(string key, Func<int, string> getFormat) {
            _key = key;
            _getFormat = getFormat;
        }

        public int KeyReads { get; private set; }
        public int FormatCalls { get; private set; }

        public string FormatKey {
            get {
                KeyReads++;
                return _key;
            }
        }

        public string GetFormat() => _getFormat(++FormatCalls);
    }
}
