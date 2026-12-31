using System;
using System.Collections.Generic;

namespace Lettuce.Log.Core {
    /// <summary>
    /// Logger class that handles writing logs to a list of <see cref="ILogDestination"/> <br/>
    /// that are formatted by a list of <see cref="ILogFormatter"/>
    /// </summary>
    public sealed class Logger : IDisposable {
        /// <summary>
        /// The current <see cref="LogEventLevel"/> this log instance is set to
        /// </summary>
        public LogEventLevel CurrentLevel => _currentLevel;

        // padded level names, indexed by level (the enum values run from 0 with no gaps)
        private static readonly string[] _levelNames =
            Array.ConvertAll((LogEventLevel[])Enum.GetValues(typeof(LogEventLevel)), PadLevel);

        // copy-on-write arrays: writers swap in a new array under _writeLock,
        // readers (logging) grab the current array without locking and never see it change
        private volatile ILogDestination[] _destinations = Array.Empty<ILogDestination>();
        // the template, already split into literal text and the keys to fill in
        private volatile Segment[] _segments;
        // the last split made for dynamic formatters, null until one is used
        private volatile DynamicLayout? _dynamicLayout;
        private readonly object _writeLock = new object();
        private volatile LogEventLevel _currentLevel;

        private volatile bool _disposed;

        /// <summary>
        /// Raised when an <see cref="ILogDestination"/> throws while logging or disposing, the exception is otherwise ignored <br/>
        /// Runs on the thread that was logging, avoid logging back to this logger from here as the destination may fail again
        /// </summary>
        public event Action<ILogDestination, Exception>? DestinationError;

        /// <summary>
        /// Takes in a template for how log messages should be formatted
        /// </summary>
        /// <param name="template">the template to use for log formats</param>
        /// <param name="startingLevel">the starting <see cref="LogEventLevel"/> of this logger, defaults to <see cref="LogEventLevel.INFORMATION"/></param>
        /// <exception cref="ArgumentNullException">throws if the template is null</exception>
        public Logger(string template, LogEventLevel startingLevel = LogEventLevel.INFORMATION) {
            if (template == null)
                throw new ArgumentNullException(nameof(template));

            Segment[] segments = { new Segment(SegmentKind.Literal, template) };
            segments = SplitLiterals(segments, "{Message}", new Segment(SegmentKind.Message));
            _segments = SplitLiterals(segments, "{Level}", new Segment(SegmentKind.Level));
            _currentLevel = startingLevel;
        }

        /// <summary>
        /// Adds a <see cref="ILogDestination"/> to the list of places the log message goes
        /// </summary>
        /// <param name="destination">the place for logs to go</param>
        /// <exception cref="ArgumentNullException">throws if the destination is null</exception>
        public void AddDestination(ILogDestination destination) {
            if (destination == null)
                throw new ArgumentNullException(nameof(destination));

            lock (_writeLock) {
                if (_disposed)
                    throw new ObjectDisposedException("Logger has been disposed");
                _destinations = Append(_destinations, destination);
            }
        }

        /// <summary>
        /// Adds a <see cref="ILogFormatter"/> to the list of formats <br/>
        /// The <see cref="ILogFormatter.FormatKey"/> is read once, when the formatter is added
        /// </summary>
        /// <param name="formatter">the log formatter to add</param>
        /// <exception cref="ArgumentNullException">throws if the formatter is null</exception>
        /// <exception cref="ArgumentException">throws if the formatter has a null or empty <see cref="ILogFormatter.FormatKey"/></exception>
        public void AddFormatter(ILogFormatter formatter) {
            if (formatter == null)
                throw new ArgumentNullException(nameof(formatter));

            lock (_writeLock) {
                if (_disposed)
                    throw new ObjectDisposedException("Logger has been disposed");
                _segments = SplitLiterals(_segments, formatter);
            }
        }

        private static T[] Append<T>(T[] source, T item) {
            T[] result = new T[source.Length + 1];
            Array.Copy(source, result, source.Length);
            result[source.Length] = item;
            return result;
        }

        /// <summary>
        /// Changes the <see cref="LogEventLevel"/> to the provided <paramref name="level"/>
        /// </summary>
        /// <param name="level">the new <see cref="LogEventLevel"/> to set</param>
        public void ChangeLevel(LogEventLevel level) => _currentLevel = level;

        /// <summary>
        /// Logs a <see cref="LogEventLevel.VERBOSE"/> message with context info
        /// </summary>
        /// <param name="message">the message to log</param>
        /// <param name="dynamicFormats">(optional) the list of <see cref="ILogFormatter"/> to use for log message formatting that are not a part of the logger</param>
        public void Verbose(string message, ILogFormatter[]? dynamicFormats = null)
            => LogMessage(LogEventLevel.VERBOSE, message, dynamicFormats);
        
        /// <summary>
        /// Logs a <see cref="LogEventLevel.DEBUG"/> message with context info
        /// </summary>
        /// <param name="message">the message to log</param>
        /// <param name="dynamicFormats">(optional) the list of <see cref="ILogFormatter"/> to use for log message formatting that are not a part of the logger</param>
        public void Debug(string message, ILogFormatter[]? dynamicFormats = null)
            => LogMessage(LogEventLevel.DEBUG, message, dynamicFormats);
        
        /// <summary>
        /// Logs a <see cref="LogEventLevel.INFORMATION"/> message with context info
        /// </summary>
        /// <param name="message">the message to log</param>
        /// <param name="dynamicFormats">(optional) the list of <see cref="ILogFormatter"/> to use for log message formatting that are not a part of the logger</param>
        public void Info(string message, ILogFormatter[]? dynamicFormats = null)
            => LogMessage(LogEventLevel.INFORMATION, message, dynamicFormats);
        
        /// <summary>
        /// Logs a <see cref="LogEventLevel.WARNING"/> message with context info
        /// </summary>
        /// <param name="message">the message to log</param>
        /// <param name="dynamicFormats">(optional) the list of <see cref="ILogFormatter"/> to use for log message formatting that are not a part of the logger</param>
        public void Warning(string message, ILogFormatter[]? dynamicFormats = null)
            => LogMessage(LogEventLevel.WARNING, message, dynamicFormats);
        
        /// <summary>
        /// Logs a <see cref="LogEventLevel.ERROR"/> message with context info
        /// </summary>
        /// <param name="message">the message to log</param>
        /// <param name="dynamicFormats">(optional) the list of <see cref="ILogFormatter"/> to use for log message formatting that are not a part of the logger</param>
        public void Error(string message, ILogFormatter[]? dynamicFormats = null)
            => LogMessage(LogEventLevel.ERROR, message, dynamicFormats);
        
        /// <summary>
        /// Logs a <see cref="LogEventLevel.FATAL"/> message with context info
        /// </summary>
        /// <param name="message">the message to log</param>
        /// <param name="dynamicFormats">(optional) the list of <see cref="ILogFormatter"/> to use for log message formatting that are not a part of the logger</param>
        public void Fatal(string message, ILogFormatter[]? dynamicFormats = null)
            => LogMessage(LogEventLevel.FATAL, message, dynamicFormats);

        /// <summary>
        /// Logs a message with context info and a given <see cref="LogEventLevel"/> <br/>
        /// Does nothing if the logger has been disposed
        /// </summary>
        /// <param name="level">the logging level</param>
        /// <param name="message">the message to log</param>
        /// <param name="dynamicFormats">(optional) the list of <see cref="ILogFormatter"/> to use for log message formatting that are not a part of the logger</param>
        public void LogMessage(LogEventLevel level, string message, ILogFormatter[]? dynamicFormats = null) {
            if (_disposed || _currentLevel > level) {
                return;
            }

            ILogDestination[] destinations = _destinations;
            if (destinations.Length == 0) {
                return;
            }

            string logMessage = FormatMessage(level, message, dynamicFormats);

            foreach (ILogDestination destination in destinations) {
                try {
                    destination.LogMessage(logMessage, level);
                }
                catch (Exception e) {
                    ReportError(destination, e);
                }
            }
        }

        private void ReportError(ILogDestination destination, Exception exception) {
            try {
                DestinationError?.Invoke(destination, exception);
            }
            catch {
                // a broken error handler should not break logging either
            }
        }

        private string FormatMessage(LogEventLevel level, string message, ILogFormatter[]? dynamicFormats) {
            Segment[] segments = _segments;
            if (dynamicFormats != null && dynamicFormats.Length > 0) {
                segments = GetDynamicSegments(segments, dynamicFormats);
            }

            string?[] parts = new string?[segments.Length];
            for (int i = 0; i < segments.Length; i++) {
                parts[i] = segments[i].Kind switch {
                    SegmentKind.Message => message,
                    SegmentKind.Level => GetLevelName(level),
                    SegmentKind.Formatter => GetFormat(segments, parts, i),
                    SegmentKind.Dynamic => GetDynamicFormat(segments, parts, i, dynamicFormats!),
                    _ => segments[i].Text
                };
            }

            return string.Concat(parts);
        }

        // the split only depends on the template and the keys, so reuse the last one while those are the same
        private Segment[] GetDynamicSegments(Segment[] source, ILogFormatter[] formatters) {
            DynamicLayout? layout = _dynamicLayout;
            if (layout != null && layout.Matches(source, formatters)) {
                return layout.Segments;
            }

            string[] keys = new string[formatters.Length];
            Segment[] segments = source;
            for (int i = 0; i < keys.Length; i++) {
                keys[i] = formatters[i].FormatKey;
                segments = SplitLiterals(segments, keys[i], new Segment(SegmentKind.Dynamic, dynamicIndex: i));
            }

            _dynamicLayout = new DynamicLayout(source, keys, segments);
            return segments;
        }

        private static string? GetDynamicFormat(Segment[] segments, string?[] parts, int index, ILogFormatter[] formatters) {
            int dynamicIndex = segments[index].DynamicIndex;
            for (int i = 0; i < index; i++) {
                if (segments[i].Kind == SegmentKind.Dynamic && segments[i].DynamicIndex == dynamicIndex) {
                    return parts[i];
                }
            }

            return formatters[dynamicIndex].GetFormat();
        }

        private static string PadLevel(LogEventLevel level) => level.ToString().PadLeft(11);

        // falls back for values outside of the enum, such as (LogEventLevel)42
        private static string GetLevelName(LogEventLevel level)
            => (int)level < _levelNames.Length ? _levelNames[(int)level] : PadLevel(level);

        // a key can be in the template more than once, reuse the value so every spot in a message matches
        private static string? GetFormat(Segment[] segments, string?[] parts, int index) {
            ILogFormatter formatter = segments[index].Formatter!;
            for (int i = 0; i < index; i++) {
                if (ReferenceEquals(segments[i].Formatter, formatter)) {
                    return parts[i];
                }
            }

            return formatter.GetFormat();
        }

        private static Segment[] SplitLiterals(Segment[] segments, ILogFormatter formatter)
            => SplitLiterals(segments, formatter.FormatKey, new Segment(SegmentKind.Formatter, null, formatter));

        // replaces each occurrence of the key in the literal text with the given segment
        // returns the same array if the key is not found
        private static Segment[] SplitLiterals(Segment[] segments, string key, Segment replacement) {
            if (string.IsNullOrEmpty(key))
                throw new ArgumentException("Format key cannot be null or empty", nameof(key));

            List<Segment>? result = null;
            for (int i = 0; i < segments.Length; i++) {
                Segment segment = segments[i];
                int start = 0;
                int found;
                while (segment.Text != null && (found = segment.Text.IndexOf(key, start, StringComparison.Ordinal)) >= 0) {
                    if (result == null) {
                        result = new List<Segment>();
                        for (int j = 0; j < i; j++) {
                            result.Add(segments[j]);
                        }
                    }

                    if (found > start) {
                        result.Add(new Segment(SegmentKind.Literal, segment.Text.Substring(start, found - start)));
                    }
                    result.Add(replacement);
                    start = found + key.Length;
                }

                if (start == 0) {
                    result?.Add(segment);
                }
                else if (start < segment.Text!.Length) {
                    result!.Add(new Segment(SegmentKind.Literal, segment.Text.Substring(start)));
                }
            }

            return result?.ToArray() ?? segments;
        }

        private enum SegmentKind {
            Literal,
            Message,
            Level,
            Formatter,
            Dynamic
        }

        // immutable, so it can be shared between threads
        private sealed class DynamicLayout {
            public readonly Segment[] Segments;
            private readonly Segment[] _source;
            private readonly string[] _keys;

            public DynamicLayout(Segment[] source, string[] keys, Segment[] segments) {
                _source = source;
                _keys = keys;
                Segments = segments;
            }

            public bool Matches(Segment[] source, ILogFormatter[] formatters) {
                if (!ReferenceEquals(_source, source) || _keys.Length != formatters.Length) {
                    return false;
                }

                for (int i = 0; i < _keys.Length; i++) {
                    if (_keys[i] != formatters[i].FormatKey) {
                        return false;
                    }
                }

                return true;
            }
        }

        private readonly struct Segment {
            public readonly SegmentKind Kind;
            public readonly string? Text;
            public readonly ILogFormatter? Formatter;
            public readonly int DynamicIndex;

            public Segment(SegmentKind kind, string? text = null, ILogFormatter? formatter = null, int dynamicIndex = -1) {
                DynamicIndex = dynamicIndex;
                Kind = kind;
                Text = text;
                Formatter = formatter;
            }
        }
        /// <summary>
        /// Disposes of the logger by disposing of any <see cref="ILogDestination"/>
        /// </summary>
        public void Dispose() {
            ILogDestination[] destinations;
            lock (_writeLock) {
                if (_disposed) {
                    return;
                }

                _disposed = true;
                destinations = _destinations;
            }

            foreach (ILogDestination destination in destinations) {
                if (destination is IDisposable disposable) {
                    try {
                        disposable.Dispose();
                    }
                    catch (Exception e) {
                        ReportError(destination, e);
                    }
                }
            }
        }
    }
}