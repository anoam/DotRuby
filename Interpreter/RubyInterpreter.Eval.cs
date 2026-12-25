using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Parser;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    // Leave enough managed stack for Ruby rescue and ensure to evaluate code.
    private const int MaximumEvalDepth = 128;
    private int evalDepth;

    // The nearest executing Ruby frame stays visible across native sends and
    // is restored when a Ruby callback, nested eval or exception unwinds.
    private ExecutionFrame? currentRubyFrame;

    private RubyValue KernelEval(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length is < 1 or > 4)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 1..4)", block);
        return Evaluate(receiver, arguments[0], arguments.Length >= 2 ? arguments[1] : nil,
            arguments.Length >= 3 ? arguments[2] : default, arguments.Length >= 4 ? arguments[3] : default, block);
    }

    private RubyValue Evaluate(RubyValue receiver, RubyValue sourceArgument, RubyValue scopeArgument,
        RubyValue filenameArgument, RubyValue lineArgument, RubyBlock? block)
    {
        if (evalDepth >= MaximumEvalDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();

        evalDepth++;
        try { return EvaluateSource(receiver, sourceArgument, scopeArgument, filenameArgument, lineArgument, block); }
        finally { evalDepth--; }
    }

    private RubyValue EvaluateSource(RubyValue receiver, RubyValue sourceArgument, RubyValue scopeArgument,
        RubyValue filenameArgument, RubyValue lineArgument, RubyBlock? block)
    {
        var caller = currentRubyFrame;
        var source = StrictToString(sourceArgument, block);
        var filename = filenameArgument.IsUnset ? null : StrictToString(filenameArgument, block);
        var firstLine = lineArgument.IsUnset ? 1 :
            NarrowToNativeInt(ConvertToNativeLong(lineArgument, block), block, initializeError: true);
        var binding = scopeArgument.Reference as RubyBinding;
        if (binding is null && scopeArgument.Reference != nil)
        {
            var type = scopeArgument.Reference == rubyFalse ? new RubyString(stringClass, binaryEncoding, "false")
                : scopeArgument.Reference == rubyTrue ? new RubyString(stringClass, binaryEncoding, "true")
                : ObjectAsString(scopeArgument.GetClass(integerClass), initializeArityError: true);
            var message = InspectDiagnostic("wrong argument type ", type, " (expected binding)");
            throw new RubyRaisedException(CreateException(typeErrorClass, [message], block), -1);
        }
        if (filename is not null && filename.Bytes.Contains((byte)0))
            throw CreateBinaryMessageError(argumentErrorClass, "string contains null byte", block);

        // Source conversion can extend this Binding through a reentrant eval.
        var environment = binding?.Environment;
        var parent = environment?.Frame ?? caller;
        var scope = environment is { } bound ? bound.Locals : CurrentLocalScope(caller);
        var useJson = (caller?.SourceContext ?? parent?.SourceContext)?.UseJson ?? false;
        var display = filename?.Snapshot(frozen: true, copyBorrowed: true) ?? DefaultEvalFilename(caller);
        var context = new SourceContext(Path: null, UseJson: useJson)
        {
            IsEval = true,
            DisplayFilename = display,
            FirstLine = firstLine,
            ExplicitEvalDirectory = filename is null ? null : EvalDirectory(display.Bytes)
        };
        var program = CompileEval(source, context, scope, parent?.Invocation is not null, block);

        var policy = parent?.DefinitionPolicy;
        if (binding is null && policy is not null)
            policy = new RubyMethodDefinitionPolicy(policy.Owner)
                { Visibility = policy.Visibility, ModuleFunction = policy.ModuleFunction };

        var locals = program.SourceContext.EvalLocals!;
        var frame = new ExecutionFrame(environment?.Frame.Self ?? receiver, Math.Max(program.LocalCount, locals.Count), parent,
            sourceContext: program.SourceContext, definitionPolicy: policy);
        if (binding is not null)
        {
            frame.BlockBoundary = binding.CapturedBlock;
            // A compiled declaration is visible even if execution never reaches
            // its assignment. Do not retain local-free evaluation frames.
            if (locals.Count > 0)
                binding.Environment = new BindingEnvironment(frame, locals);
        }
        return ExecuteReturnBoundary(program, frame);
    }

    private static LocalScope? CurrentLocalScope(ExecutionFrame? frame) =>
        frame?.SourceContext?.LocalScopes?.GetValueOrDefault(frame.CurrentCallOffset);

    private RubyString DefaultEvalFilename(ExecutionFrame? caller)
    {
        var source = caller?.SourceContext;
        if (source?.DisplayFilename is not { } filename)
            return new RubyString(stringClass, binaryEncoding, "(eval)");

        var line = source.LineAt(caller!.CurrentCallOffset).ToString(CultureInfo.InvariantCulture);
        return InspectDiagnostic("(eval at ", filename, $":{line})");
    }

    private static string? EvalDirectory(ReadOnlySpan<byte> filename)
    {
        if (filename.StartsWith("(eval at "u8) && filename[^1] == (byte)')')
            return null;

        while (filename.Length > 1 && filename[^1] == (byte)'/')
            filename = filename[..^1];

        var separator = filename.LastIndexOf((byte)'/');
        return separator switch
        {
            < 0 => ".",
            0 => "/",
            _ => TryDecodeUtf8(filename[..separator], out var directory) ? directory : null
        };
    }

    // Ordinary host Prepare* must still run with the previous Parser assembly.
    // Keep the new managed parser member in this eval-only method.
    private BytecodeProgram CompileEval(RubyString text, SourceContext context, LocalScope? scope, bool inMethod, RubyBlock? block)
    {
        var source = text.Bytes.ToArray();
        context = context.WithSourceLines(source);
        PrismAstNode program;
        RubyEncodingKind encoding;
        string? diagnosticEncoding = text.Encoding.Name;
        try
        {
            var serialized = ParseEvalSource(source, text.Encoding, !context.UseJson, scope, inMethod, out diagnosticEncoding);
            if (context.UseJson)
            {
                using var tree = JsonDocument.Parse(serialized);
                program = PrismAstNode.FromJson(tree.RootElement)!;
                encoding = ParseSourceEncoding(tree.RootElement.GetProperty("source_encoding").GetString()!);
            }
            else
            {
                var reader = new PrismBinaryReader(serialized, source);
                program = reader.Read();
                encoding = reader.SourceEncoding;
            }
        }
        catch (PrismSyntaxException error)
        {
            throw EvalSyntaxError(error.Message, error.ByteOffset,
                ParseSourceEncoding(diagnosticEncoding ?? text.Encoding.Name), block, context, source.Length);
        }
        catch (Parsing.UnknownSourceEncodingException error)
        {
            var message = new RubyString(stringClass, binaryEncoding, "unknown encoding name: ");
            AppendBytes(message, error.Label, binaryEncoding);
            throw new RubyRaisedException(CreateException(argumentErrorClass, [message], block: null),
                error.ByteOffset);
        }
        if ((scope is not null || inMethod) && program.InvalidEvalYield(allowed: inMethod) is int offset)
            throw EvalSyntaxError("Invalid yield", offset, encoding, block, context, source.Length);
        return CompileParsedProgram(program, source, encoding, context, scope);
    }

    private static byte[] ParseEvalSource(byte[] source, RubyEncoding initialEncoding, bool binary,
        LocalScope? scope, bool inMethod, out string? effectiveEncoding)
    {
        if (scope is null)
            return Parsing.ParseEncodedChecked(source, initialEncoding.Name, binary, inMethod, out effectiveEncoding);

        var inputKind = initialEncoding.Kind;
        effectiveEncoding = null;
        try
        {
            var result = Parsing.ParseScopedEncodedChecked(source, initialEncoding.Name, binary,
                scope.EncodeEvalScopes(inputKind), out effectiveEncoding);
            if (!NamesChange(effectiveEncoding))
                return result;
        }
        catch (PrismSyntaxException) when (NamesChange(effectiveEncoding))
        {
            // A name can initially parse as a call and cause a syntax error.
            // Report only the result produced with the parser's effective tag.
        }

        return Parsing.ParseScopedEncodedChecked(source, initialEncoding.Name, binary,
            scope.EncodeEvalScopes(ParseSourceEncoding(effectiveEncoding!)), out effectiveEncoding);

        bool NamesChange(string? encodingName)
        {
            if (encodingName is null || string.Equals(encodingName, initialEncoding.Name, StringComparison.Ordinal))
                return false;
            var kind = ParseSourceEncoding(encodingName);
            return kind != inputKind &&
                (scope.HasNonAsciiNamesIn(inputKind) || scope.HasNonAsciiNamesIn(kind));
        }
    }

    private Exception EvalReturn(ExecutionFrame frame, RubyValue value)
    {
        if (frame.LambdaBoundary is { } lambda)
            return lambda.Active ? new LambdaExit(lambda, LambdaExitAction.Return, value)
                : LocalJumpError("unexpected return");

        var target = frame.MethodFrame;
        if (!target.ReturnActive || frame.Invocation is null && frame.BlockBoundary is not null)
            return LocalJumpError("unexpected return");
        return new ReturnExit(target, value);
    }

    private RubyRaisedException EvalSyntaxError(string diagnostic, int offset, RubyEncodingKind encoding,
        RubyBlock? block, SourceContext context, int sourceLength)
    {
        var message = new RubyString(stringClass, EncodingFor(encoding), string.Empty);
        var exception = CreateException(syntaxErrorClass, [message], block);
        if (message.IsFrozen)
            return FrozenWriteError(message, block, offset);
        // EOF immediately after a trailing newline belongs to the last line read.
        var line = context.LineAt(Math.Min(offset, Math.Max(0, sourceLength - 1)));
        AppendBytes(message, context.DisplayFilename!.Bytes, message.Encoding);
        AppendBytes(message, Encoding.ASCII.GetBytes($":{line.ToString(CultureInfo.InvariantCulture)}: "), message.Encoding);
        AppendBytes(message, Encoding.UTF8.GetBytes(diagnostic), message.Encoding);
        return new RubyRaisedException(exception, offset);
    }
}
