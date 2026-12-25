using static DotRuby.Interpreter.ExecutionPlan;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private bool MatchesCase(RubyValue candidate, RubyValue subject, ExecutionFrame frame, int offset)
    {
        var context = new RubyCallContext(frame.Self, offset, AllowsPrivate: true, SourceContext: frame.SourceContext,
            DefinitionPolicy: frame.DefinitionPolicy);
        ReadOnlySpan<RubyValue> arguments = [subject];
        return IsTruthy(candidate.SendMessage(this, "===", arguments, in context));
    }

    private bool MatchWhenSplat(RubyValue candidates, RubyValue? subject, ExecutionFrame frame, int offset)
    {
        if (candidates.Reference == nil)
            return false;
        if (candidates.Reference is not RubyArray array)
        {
            var convert = GetLookupClass(candidates).FindMethod("to_a");
            if (convert is { } method)
            {
                var converted = method.Invoke(candidates, []);
                if (converted.Reference is RubyArray convertedArray)
                    return MatchesAny(convertedArray);
                if (converted.Reference != nil)
                    throw ClassTypeError(offset, "to_a must return Array");
            }

            return Matches(candidates);
        }

        return MatchesAny(array);

        bool Matches(RubyValue value) => subject is { } tested
            ? MatchesCase(value, tested, frame, offset)
            : IsTruthy(value);

        bool MatchesAny(RubyArray values)
        {
            foreach (var value in values.Elements)
                if (Matches(value))
                    return true;
            return false;
        }
    }

    private abstract record DefinedCheck;
    private sealed record DefinedText(string Text) : DefinedCheck;
    private sealed record DefinedMissing : DefinedCheck;
    private sealed record DefinedGlobal(string Name) : DefinedCheck;
    private sealed record DefinedInstance(InstanceVariableKey Name) : DefinedCheck;
    private sealed record DefinedConstant(ConstantSite Site, BytecodeProgram? Parent, DefinedCheck? ParentCheck) : DefinedCheck;
    private sealed record DefinedCall(string Name, bool AllowsPrivate, BytecodeProgram? Receiver,
        DefinedCheck? ReceiverCheck, DefinedCheck[] Arguments) : DefinedCheck;
    private sealed record DefinedAll(DefinedCheck[] Items) : DefinedCheck;
    private sealed record DefinedSuper : DefinedCheck;
    private sealed record DefinedYield : DefinedCheck;

    private RubyValue CheckDefined(DefinedCheck check, ExecutionFrame frame)
    {
        var description = DefinedDescription(check, frame);
        return description is null ? nil : new RubyString(stringClass, description);
    }

    private string? DefinedDescription(DefinedCheck check, ExecutionFrame frame)
    {
        switch (check)
        {
            case DefinedText text:
                return text.Text;
            case DefinedGlobal variable:
                return globals.ContainsKey(variable.Name) ? "global-variable" : null;
            case DefinedInstance variable:
                return !ReadInstanceVariableSlot(frame.Self, variable.Name).IsUnset
                    ? "instance-variable" : null;
            case DefinedConstant constant:
                if (constant.ParentCheck is not null && DefinedDescription(constant.ParentCheck, frame) is null)
                    return null;
                try
                {
                    RubyValue? parent = constant.Parent is { } code ? ExecuteBytecode(code, frame) : (RubyValue?)null;
                    var owner = ResolveConstantNamespace(constant.Site, frame, parent);
                    ReadConstant(constant.Site, owner, frame);
                    return "constant";
                }
                catch (RubyRaisedException)
                {
                    return null;
                }
            case DefinedCall call:
                if (call.Arguments.Any(argument => DefinedDescription(argument, frame) is null))
                    return null;
                if (call.ReceiverCheck is not null && DefinedDescription(call.ReceiverCheck, frame) is null)
                    return null;
                RubyValue receiver;
                try
                {
                    receiver = call.Receiver is { } code ? ExecuteBytecode(code, frame) : frame.Self;
                }
                catch (RubyRaisedException)
                {
                    return null;
                }

                var method = GetLookupClass(receiver).FindMethod(call.Name);
                if (method is not { } resolved)
                    return null;
                return resolved.Visibility switch
                {
                    RubyMethodVisibility.Protected => IsDefinedProtectedCall(frame.Self, receiver, resolved, call) ? "method" : null,
                    RubyMethodVisibility.Private => call.AllowsPrivate ? "method" : null,
                    _ => "method"
                };
            case DefinedAll all:
                return all.Items.All(item => DefinedDescription(item, frame) is not null) ? "expression" : null;
            case DefinedYield:
                return frame.Invocation?.Block is null ? null : "yield";
            case DefinedSuper:
                return frame.Invocation is { } invocation &&
                    GetLookupClass(frame.Self).FindMethod(invocation.Method.Name, invocation.Owner) is not null
                    ? "super" : null;
            default:
                return null;
        }
    }

    private sealed partial class BytecodeCompiler
    {
        private InstanceVariableKey LexicalInstanceVariableName(string name) =>
            InstanceVariableKey.FromSourceName(name, sourceContext?.Encoding ?? RubyEncodingKind.Utf8);

        private DefinedCheck CompileDefined(Expression value)
        {
            BytecodeProgram CompileValue(Expression expression) =>
                new BytecodeCompiler(optimizeRootLambdaExits: optimizeRootLambdaExits, regionParent: this,
                    retryTarget: retryTarget, sourceContext: sourceContext).Compile(expression, 0);

            return value switch
            {
                Statements { Body.Length: 1 } statements => CompileDefined(statements.Body[0]),
                LocalRead => new DefinedText("local-variable"),
                InstanceVariableRead variable => new DefinedInstance(LexicalInstanceVariableName(variable.Name)),
                GlobalRead global => new DefinedGlobal(global.Name),
                CurrentError => new DefinedText("global-variable"),
                LocalWrite or LocalMultiWrite or LocalCopy or LocalOperatorWrite or InstanceVariableWrite or ConstantWrite or GlobalWrite =>
                    new DefinedText("assignment"),
                Intrinsic intrinsic => new DefinedText(intrinsic.Value.ToString().ToLowerInvariant()),
                ConstantRead constant => new DefinedConstant(
                    new ConstantSite(constant.Offset, constant.Name, constant.Qualified),
                    constant.Namespace is { } parent ? CompileValue(parent) : null,
                    constant.Namespace is { } parentCheck ? CompileDefined(parentCheck) : null),
                Call { SafeNavigation: true } => new DefinedText("expression"),
                Call { Name: { } name } call => new DefinedCall(name, call.AllowsPrivate,
                    call.Receiver is { } receiver ? CompileValue(receiver) : null,
                    call.Receiver is { } receiverCheck ? CompileDefined(receiverCheck) : null,
                    call.Arguments.Select(CompileDefined).ToArray()),
                ArrayExpression array => new DefinedAll(array.Elements.Select(CompileDefined).ToArray()),
                Yield => new DefinedYield(),
                SuperCall => new DefinedSuper(),
                Unsupported => new DefinedMissing(),
                _ => new DefinedText("expression")
            };
        }
    }
}
