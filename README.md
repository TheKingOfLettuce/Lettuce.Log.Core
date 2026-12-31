# Lettuce.Log.Core

The core of the logging system to allow for ease of formatting logs and sending them to various destinations

[![Build](https://github.com/TheKingOfLettuce/Lettuce.Log.Core/actions/workflows/build.yml/badge.svg)](https://github.com/TheKingOfLettuce/Lettuce.Log.Core/actions/workflows/build.yml)


## Quick Start

`Lettuce.Log.Core` is available on [nuget](https://www.nuget.org/packages/Lettuce.Log.Core/)

```csharp
// use global logger
Log.Logger.AddDestination(...);
Log.Logger.AddFormatter(...);

Log.Info("This is an information message");
Log.Error("This is an error message");

// or instantiate your own logger
Logger logger = new Logger(Log.DEFAULT_TEMPLATE);
```


### Logger

`Logger` objects are where you log messages to certain `LogEventLevel`. They are also the collection of `ILogFormatter` and `ILogDestination` objects.

There is also a statically wrapped `Logger` called `Log` to allow for quick and global logging around your systems without having to pass a `Logger` instance around


### ILogFormatter

These objects format the log messages that come in. Each logger when constructing takes in a template for how the log message should be formatted before being fully logged. These templates are essentially keys to look in a string to insert the formatted string you want.

For example, here is the default template: `{Level} {Message}`

By default, `Logger` has the following formatters that get run for each log:
| Template | Content |
| -------- | --------------------- |
| `{Message}`| The log message |
| `{Level}` | The logging level of the message |

Keys are only filled in where they appear in the template, a key inside of a log message is left as is.


### ILogDestination

These object take formatted log messages and logs them somewhere. How they get logged depends on the implementation, check out these commonly used destinations here:

- [Lettuce.Log.Console](https://github.com/TheKingOfLettuce/Lettuce.Log.Console)
- [Lettuce.Log.File](https://github.com/TheKingOfLettuce/Lettuce.Log.File)

If a destination throws, the other destinations still get the message and your app keeps running. Subscribe to `DestinationError` to find out about it:

```csharp
logger.DestinationError += (destination, exception) => Console.Error.WriteLine(exception);
```
