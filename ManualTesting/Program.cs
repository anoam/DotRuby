using System.Diagnostics;
using System.Globalization;
using DotRuby.Interpreter;

const string timesPrefix = "--times=";
var options = args.Length >= 2 ? args[1..^1] : [];
var useJson = options.Contains("--ast=json");
var vmFlag = options.Contains("--vm");
if (args.Length < 2 || options.Length != (useJson ? 1 : 0) + (vmFlag ? 1 : 0) ||
    !args[0].StartsWith(timesPrefix, StringComparison.Ordinal) ||
    !int.TryParse(args[0].AsSpan(timesPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var times) ||
    times < 1)
{
    Console.Error.WriteLine("Usage: ManualTesting --times=N [--ast=json] [--vm] <script.rb>");
    return 2;
}

var path = args[^1];
try
{
    var interpreter = new RubyInterpreter(Console.Out);
    var start = Stopwatch.GetTimestamp();
    var source = File.ReadAllText(path);
    var read = Stopwatch.GetElapsedTime(start);

    start = Stopwatch.GetTimestamp();
    using var script = useJson ? interpreter.PrepareFileJson(path, source) : interpreter.PrepareFile(path, source);
    var prepare = Stopwatch.GetElapsedTime(start);

    start = Stopwatch.GetTimestamp();
    for (var run = 0; run < times; run++)
        script.Execute();
    Console.Out.Flush();
    var execution = Stopwatch.GetElapsedTime(start);

    Console.Error.WriteLine(FormattableString.Invariant(
        $"runs={times} read_ms={read.TotalMilliseconds:F3} prepare_ms={prepare.TotalMilliseconds:F3} execution_ms={execution.TotalMilliseconds:F3} per_run_ms={execution.TotalMilliseconds / times:F6}"));
    return 0;
}
catch (RubyRaisedException error)
{
    Console.Error.WriteLine($"{path} (byte {error.ByteOffset}): {error.Message} ({error.Error.Class.Name})");
    return 1;
}
catch (Exception error) when (error is RubyExecutionException or IOException or UnauthorizedAccessException
    or DllNotFoundException or EntryPointNotFoundException or InvalidDataException or System.Text.Json.JsonException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
