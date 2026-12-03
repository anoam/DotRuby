using DotRuby.Interpreter;

var options = args.Length == 0 ? [] : args[..^1];
var optimize = options.Contains("--try--optimize");
var vmFlag = options.Contains("--vm");
if (args.Length == 0 || args[^1].StartsWith("--", StringComparison.Ordinal) ||
    options.Length != (optimize ? 1 : 0) + (vmFlag ? 1 : 0))
{
    Console.Error.WriteLine("Usage: Interpreter [--vm] [--try--optimize] <script.rb>");
    return 2;
}

var path = args[^1];
try
{
    var optimizer = optimize ? PlanOptimizerLoader.Load() : null;
    var source = File.ReadAllText(path);
    var interpreter = new RubyInterpreter(Console.Out, optimizer);
    using var script = interpreter.PrepareFile(path, source);
    script.Execute();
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
