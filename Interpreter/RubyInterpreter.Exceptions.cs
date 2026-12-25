namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyRaisedException? activeError;
    private CatchScope? activeCatch;

    private sealed class ReturnExit(ExecutionFrame target, RubyValue value) : Exception
    {
        public ExecutionFrame Target { get; } = target;
        public RubyValue Value { get; } = value;
    }

    private sealed class LoopExit(object target, ExecutionPlan.LoopAction action, RubyValue value) : Exception
    {
        public object Target { get; } = target;
        public ExecutionPlan.LoopAction Action { get; } = action;
        public RubyValue Value { get; } = value;
    }

    private enum LambdaExitAction { Break, Next, Redo, Return }

    private sealed class LambdaExit(LambdaBoundary target, LambdaExitAction action, RubyValue value) : Exception
    {
        public LambdaBoundary Target { get; } = target;
        public LambdaExitAction Action { get; } = action;
        public RubyValue Value { get; } = value;
    }

    private sealed class RetryExit(object target) : Exception
    {
        public object Target { get; } = target;
    }

    private sealed record CatchScope(RubyValue Tag, CatchScope? Outer);

    private sealed class ThrowExit(CatchScope target, RubyValue value) : Exception
    {
        public CatchScope Target { get; } = target;
        public RubyValue Value { get; } = value;
    }

    private RubyValue ExecuteProtectedBody(BytecodeHandler handler, ExecutionFrame frame, out bool lambdaReturn)
    {
        lambdaReturn = false;
        var previousError = activeError;
        try
        {
            while (true)
            {
                RubyValue result;
                try
                {
                    result = ExecuteBytecode(handler.Body, frame, new RubyValue[handler.Body.StackSize], out lambdaReturn);
                }
                catch (RubyRaisedException raised)
                {
                    activeError = raised;
                    try
                    {
                        foreach (var clause in handler.Rescues)
                        {
                            if (!MatchesRescue(clause, raised.Error, frame, raised.ByteOffset))
                                continue;
                            if (clause.Target is { } target)
                                frame.Set(target, raised.Error);
                            return ExecuteBytecode(clause.Body, frame);
                        }

                        throw;
                    }
                    catch (RetryExit retry) when (retry.Target == handler.RetryTarget)
                    {
                        continue;
                    }
                    finally
                    {
                        activeError = previousError;
                    }
                }

                return !lambdaReturn && handler.Else is { } alternative ? ExecuteBytecode(alternative, frame) : result;
            }
        }
        catch (RubyRaisedException raised)
        {
            activeError = raised;
            throw;
        }
        finally
        {
            try
            {
                if (handler.Ensure is { } ensure)
                    ExecuteBytecode(ensure, frame);
            }
            finally
            {
                activeError = previousError;
            }
        }
    }

    private bool MatchesRescue(BytecodeRescue clause, RubyException error, ExecutionFrame frame, int offset)
    {
        if (clause.Types.Length == 0)
            return IsAncestor(error.Class, standardErrorClass);

        foreach (var expression in clause.Types)
        {
            if (ExecuteBytecode(expression, frame).Reference is not RubyModule type)
                throw ClassTypeError(offset, "class or module required for rescue clause");
            if (IsAncestor(error.Class, type))
                return true;
        }

        return false;
    }

    private static bool IsAncestor(RubyClass type, RubyModule ancestor) =>
        type.Ancestors().Any(entry => entry.Module == ancestor);

    private RubyValue RaiseError(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length == 0)
            throw activeError ?? new RubyRaisedException(new RubyException(runtimeErrorClass, ""), -1);
        if (arguments.Length > 2)
            throw ArgumentError(arguments.Length, "0..2");

        var error = arguments[0].Reference switch
        {
            RubyString message when arguments.Length == 1 => new RubyException(runtimeErrorClass, message.Value),
            RubyException instance when arguments.Length == 1 => instance,
            RubyException instance => new RubyException(instance.Class, ExceptionText(instance.Class, arguments[1])),
            RubyClass type when IsAncestor(type, exceptionClass) => CreateException(type, arguments[1..], block: null),
            _ => throw ClassTypeError(-1, "exception class/object expected")
        };
        throw new RubyRaisedException(error, -1);
    }

    private RubyException CreateException(RubyClass type, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var instance = new RubyException(type, type.Name);
        type.FindMethod("initialize")!.Value.Invoke(instance, arguments, block);
        return instance;
    }

    private RubyValue InitializeNameError(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        var errorReceiver = ExtractExceptionReceiver(ref arguments);
        var name = arguments.Length > 1 ? arguments[^1] : nil;
        if (arguments.Length > 1)
            arguments = arguments[..^1];
        var next = GetLookupClass(receiver).FindMethod("initialize", after: owner)!.Value;
        next.Invoke(receiver, arguments, block, sourceContext, definitionPolicy);
        if (receiver.Reference is RubyNameError error)
            error.SetNameAndReceiver(name.Reference is RubySymbol symbol ? symbol.Name : (name.Reference as RubyString)?.Value,
                errorReceiver.IsUnset ? null : errorReceiver.ToObject(integerClass));
        return receiver;
    }

    private RubyValue InitializeFrozenError(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        var errorReceiver = ExtractExceptionReceiver(ref arguments);
        var initialize = GetLookupClass(receiver).FindMethod("initialize", after: owner)!.Value;
        initialize.Invoke(receiver, arguments, block, sourceContext, definitionPolicy);
        if (!errorReceiver.IsUnset)
            receiver.Reference!.WriteInstanceVariable("receiver", errorReceiver);
        return receiver;
    }

    private RubyValue ExtractExceptionReceiver(ref ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.IsEmpty || arguments[^1].Reference is not RubyHash { IsKeywordArguments: true } keywords)
            return default;

        arguments = arguments[..^1];
        var unknown = keywords.Entries.Where(entry => entry.Key.Reference is not RubySymbol { Name: "receiver" })
            .Select(entry => DescribeMatchValue(entry.Key)).ToList();
        if (unknown.Count != 0)
            throw KeywordError(KeywordList("unknown", unknown));
        return keywords.Get(InternSymbol("receiver"));
    }

    private RubyValue NameErrorName(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        return receiver.Reference is RubyNameError error && !error.RubyName.IsUnset ? error.RubyName : nil;
    }

    private RubyValue NameErrorReceiver(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        if (receiver.Reference is RubyNameError error && !error.RubyReceiver.IsUnset)
            return error.RubyReceiver;
        throw CreateBinaryMessageError(argumentErrorClass, "no receiver is available", block);
    }

    private RubyValue FrozenErrorReceiver(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        var errorReceiver = receiver.Reference!.ReadInstanceVariable("receiver");
        return !errorReceiver.IsUnset ? errorReceiver :
            throw CreateBinaryMessageError(argumentErrorClass, "no receiver is available", block);
    }

    private RubyValue InitializeException(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");

        var instance = (RubyException)receiver.Reference!;
        instance.DeferredMessage = null;
        if (!arguments.IsEmpty && arguments[0].Reference is RubyString message &&
            (IsAncestor(instance.Class, keyErrorClass) || IsAncestor(instance.Class, argumentErrorClass) ||
             IsAncestor(instance.Class, typeErrorClass) || IsAncestor(instance.Class, frozenErrorClass) ||
             IsAncestor(instance.Class, syntaxErrorClass) || IsAncestor(instance.Class, loadErrorClass) ||
             IsAncestor(instance.Class, runtimeErrorClass) ||
             IsAncestor(instance.Class, mathDomainErrorClass) || IsAncestor(instance.Class, floatDomainErrorClass) ||
             instance.Class == indexErrorClass || instance.Class == rangeErrorClass ||
             instance.Class == zeroDivisionErrorClass || IsAncestor(instance.Class, encodingErrorClass) ||
             instance is RubyNameError))
        {
            instance.RetainedMessage = message;
            return receiver;
        }
        instance.RetainedMessage = null;
        instance.Message = arguments.IsEmpty ? instance.Class.Name : ExceptionText(instance.Class, arguments[0]);
        return receiver;
    }

    private string ExceptionText(RubyClass type, RubyValue message) =>
        message.Reference == nil ? type.Name : ConvertToString(message).Value;

    private RubyRaisedException ArgumentError(string message) =>
        new(new RubyException(argumentErrorClass, message), -1);

    private RubyRaisedException ArgumentError(int count, string expected) =>
        new(new RubyException(argumentErrorClass, $"wrong number of arguments (given {count}, expected {expected})"), -1);

    private RubyRaisedException ZeroArgumentError(int count, RubyBlock? block) =>
        FixedArgumentError(count, 0, block);

    private RubyRaisedException FixedArgumentError(int count, int expected, RubyBlock? block) =>
        CreateBinaryMessageError(argumentErrorClass, $"wrong number of arguments (given {count}, expected {expected})", block);

    private RubyRaisedException CreateBinaryMessageError(RubyClass type, string message, RubyBlock? block, int offset = -1) =>
        new(CreateException(type, [new RubyString(stringClass, binaryEncoding, message)], block), offset);

    private readonly HashSet<RubyObject> inspectingFrozenWrites = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<(HashSet<RubyObject> Scope, long Number)> inspectingFrozenSmallIntegers = [];

    private RubyRaisedException FrozenWriteError(RubyObject receiver, RubyBlock? block, int offset) =>
        FrozenObjectError(receiver, block, offset, inspectingFrozenWrites);

    private RubyRaisedException FrozenObjectError(RubyValue receiver, RubyBlock? block, int offset,
        HashSet<RubyObject> inspecting)
    {
        var prefix = InspectDiagnostic("can't modify frozen ", ObjectAsString(GetLookupClass(receiver)), ": ");
        var error = CreateException(frozenErrorClass, [prefix], block);
        error.WriteInstanceVariable("receiver", receiver);
        // rb_error_frozen_object initializes the exception with this same String
        // before asking the receiver for its representation.
        var entered = receiver.IsSmallInteger
            ? inspectingFrozenSmallIntegers.Add((inspecting, receiver.SmallInteger))
            : inspecting.Add(receiver.Reference!);
        try
        {
            var description = entered ? InspectValue(receiver) : null;
            // Either initialize or inspect may have frozen the message.
            if (prefix.IsFrozen)
            {
                if (!System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
                    throw SystemStackError();
                throw FrozenObjectError(prefix, block, offset, inspecting);
            }
            if (description is null)
                AppendBytes(prefix, " ..."u8, binaryEncoding);
            else
                AppendBufferString(prefix, description);
        }
        finally
        {
            if (entered)
            {
                if (receiver.IsSmallInteger)
                    inspectingFrozenSmallIntegers.Remove((inspecting, receiver.SmallInteger));
                else
                    inspecting.Remove(receiver.Reference!);
            }
        }
        return new RubyRaisedException(error, offset);
    }

    private RubyValue CatchThrow(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");
        if (block is null)
            throw new RubyRaisedException(new RubyException(localJumpErrorClass, "no block given"), -1);

        var scope = new CatchScope(arguments.IsEmpty ? new RubyObject(objectClass) : arguments[0], activeCatch);
        activeCatch = scope;
        try
        {
            return block([scope.Tag]);
        }
        catch (ThrowExit exit) when (ReferenceEquals(exit.Target, scope))
        {
            return exit.Value;
        }
        finally
        {
            activeCatch = scope.Outer;
        }
    }

    private RubyValue ThrowTag(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length is < 1 or > 2)
            throw ArgumentError(arguments.Length, "1..2");

        var tag = arguments[0];
        var value = arguments.Length == 2 ? arguments[1] : nil;
        for (var scope = activeCatch; scope is not null; scope = scope.Outer)
            if (tag.HasSameIdentity(scope.Tag))
                throw new ThrowExit(scope, value);

        var description = tag.Reference switch
        {
            RubySymbol symbol => symbol.EncodedName is null ? $":{symbol.Name}" : DescribeSymbol(symbol),
            RubyString text => $"\"{text.Value}\"",
            _ => ConvertToString(tag).Value
        };
        var error = new RubyException(uncaughtThrowErrorClass, $"uncaught throw {description}");
        error.WriteInstanceVariable("tag", tag);
        error.WriteInstanceVariable("value", value);
        throw new RubyRaisedException(error, -1);
    }

    private RubySymbol InternSymbol(string name)
    {
        staticIdentifiers.Add(name);
        return InternDynamicSymbol(name);
    }

    private RubySymbol InternDynamicSymbol(string name)
    {
        if (!symbols.TryGetValue(name, out var symbol))
            symbols.Add(name, symbol = new RubySymbol(symbolClass, name) { IsStatic = staticIdentifiers.Contains(name) });
        return symbol;
    }
}
