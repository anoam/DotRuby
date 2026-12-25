using System.Numerics;
using static DotRuby.Interpreter.ExecutionPlan;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ExecuteBytecode(BytecodeProgram program, ExecutionFrame frame) =>
        ExecuteBytecode(program, frame, new RubyValue[program.StackSize]);

    private RubyValue ExecuteBytecode(BytecodeProgram program, ExecutionFrame frame, RubyValue[] stack)
        => ExecuteBytecode(program, frame, stack, out _);

    private RubyValue ExecuteBytecode(BytecodeProgram program, ExecutionFrame frame, RubyValue[] stack,
        out bool lambdaReturn)
    {
        var previous = currentRubyFrame;
        currentRubyFrame = frame;
        try
        {
            var frames = classClass.FrameBlocks;
            var block = frame.Invocation?.Block;
            if (ReferenceEquals(frames.Current, block))
                return ExecuteBytecodeLoop(program, frame, stack, out lambdaReturn);

            using var scope = frames.Enter(block);
            return ExecuteBytecodeLoop(program, frame, stack, out lambdaReturn);
        }
        finally { currentRubyFrame = previous; }
    }

    private RubyValue ExecuteBytecodeLoop(BytecodeProgram program, ExecutionFrame frame, RubyValue[] stack,
        out bool lambdaReturn)
    {
        lambdaReturn = false;
        var top = 0;
        var pc = 0;
        while (true)
        {
            try
            {
                return RunBytecode(program, frame, stack, ref top, ref pc, ref lambdaReturn);
            }
            catch (LoopExit exit) when (exit.Target == program.BlockTarget)
            {
                if (exit.Action == LoopAction.Break)
                    throw new BlockBreak(exit.Value, frame.BlockBoundary);
                if (exit.Action == LoopAction.Next)
                    return exit.Value;
                Array.Clear(stack, 0, top);
                top = 0;
                pc = 0;
            }
            catch (LoopExit exit) when (program.Loops.TryGetValue(exit.Target, out var target))
            {
                stack.AsSpan(target.Depth, top - target.Depth).Clear();
                top = target.Depth;
                pc = exit.Action switch
                {
                    LoopAction.Break => target.End,
                    LoopAction.Next => target.Check,
                    _ => target.Body
                };
                if (exit.Action == LoopAction.Break)
                    stack[top++] = exit.Value;
            }
        }
    }

    private RubyValue RunBytecode(BytecodeProgram program, ExecutionFrame frame, RubyValue[] stack,
        ref int top, ref int pc, ref bool lambdaReturn)
    {
        while (true)
        {
            var instruction = program.Instructions[pc++];
            switch (instruction.Code)
            {
                case Opcode.SmallInteger:
                    stack[top++] = RubyValue.FromInteger(instruction.Integer, integerClass);
                    break;
                case Opcode.ProtectedBody:
                {
                    var value = ExecuteProtectedBody(program.Handlers[instruction.Operand], frame, out var exitsLambda);
                    if (exitsLambda)
                    {
                        lambdaReturn = true;
                        return value;
                    }
                    stack[top++] = value;
                    break;
                }
                case Opcode.Yield:
                {
                    if (frame.Invocation?.Block is not { } block)
                        throw new RubyRaisedException(new RubyException(localJumpErrorClass, "no block given (yield)"),
                            instruction.Operand);
                    var count = (int)instruction.Integer;
                    top -= Math.Abs(count);
                    var arguments = stack.AsSpan(top, Math.Abs(count));
                    var result = block(count < 0 ? ((RubyArray)arguments[0].Reference!).Elements : arguments);
                    arguments.Clear();
                    stack[top++] = result;
                    break;
                }
                case Opcode.MethodReturn:
                    throw program.SourceContext.IsEval
                        ? EvalReturn(frame, stack[top - 1])
                        : new ReturnExit(frame.MethodFrame, stack[top - 1]);
                case Opcode.ProtectedLambdaReturn:
                    lambdaReturn = true;
                    return stack[top - 1];
                case Opcode.LambdaExit:
                    throw new LambdaExit(frame.LambdaBoundary ?? throw new InvalidOperationException(
                        "Lambda control flow has no active lambda boundary."),
                        (LambdaExitAction)instruction.Operand, stack[top - 1]);
                case Opcode.Retry:
                    throw new RetryExit(program.RetryTarget!);
                case Opcode.CrossLoop:
                {
                    var exit = program.CrossLoops[instruction.Operand];
                    throw new LoopExit(exit.Target, exit.Action, exit.Action == LoopAction.Redo ? nil : stack[top - 1]);
                }
                case Opcode.GlobalRead:
                    stack[top++] = globals.GetValueOrDefault(program.Strings[instruction.Operand], nil);
                    break;
                case Opcode.GlobalWrite:
                    WriteGlobal(program.Strings[instruction.Operand], stack[top - 1], (int)instruction.Integer);
                    break;
                case Opcode.ReadOnlyGlobalWrite:
                    throw CreateReadOnlyGlobalError(program.Strings[instruction.Operand], (int)instruction.Integer);
                case Opcode.CurrentError:
                    stack[top++] = activeError?.Error ?? nil;
                    break;
                case Opcode.Symbol:
                    stack[top++] = InternSymbol(program.Strings[instruction.Operand]);
                    break;
                case Opcode.Integer:
                    stack[top++] = new RubyInteger(integerClass, program.Integers[instruction.Operand]);
                    break;
                case Opcode.Float:
                    stack[top++] = new RubyFloat(floatClass, program.Floats[instruction.Operand]);
                    break;
                case Opcode.FrozenNumeric:
                {
                    var site = program.FrozenNumbers[instruction.Operand];
                    stack[top++] = site.Value ??= MaterializeFrozenNumeric(site.Literal);
                    break;
                }
                case Opcode.String:
                {
                    var textLiteral = new RubyString(stringClass, utf8Encoding, program.Strings[instruction.Operand]);
                    textLiteral.CacheLiteralCodeRange();
                    stack[top++] = textLiteral;
                    break;
                }
                case Opcode.ByteString:
                    var literal = program.StringLiterals[instruction.Operand];
                    var byteLiteral = stringClass.CreateBytes(literal.Bytes, EncodingFor(literal.Encoding));
                    byteLiteral.CacheLiteralCodeRange();
                    stack[top++] = byteLiteral;
                    break;
                case Opcode.Lambda:
                {
                    var lambda = program.Lambdas[instruction.Operand];
                    stack[top++] = new RubyProc(procClass, lambda.Body, lambda.Parameters, frame);
                    break;
                }
                case Opcode.Intrinsic:
                    stack[top++] = (IntrinsicValue)instruction.Operand switch
                    {
                        IntrinsicValue.Self => frame.Self,
                        IntrinsicValue.Nil => nil,
                        IntrinsicValue.True => rubyTrue,
                        IntrinsicValue.False => rubyFalse,
                        _ => throw new InvalidOperationException("Invalid bytecode intrinsic.")
                    };
                    break;
                case Opcode.ReadLocal:
                    stack[top++] = ReadLocal(frame, new LocalSlot((int)instruction.Integer, instruction.Operand));
                    break;
                case Opcode.WriteLocal:
                    frame.Set(new LocalSlot((int)instruction.Integer, instruction.Operand), stack[top - 1]);
                    break;
                case Opcode.WriteMultipleLocals:
                {
                    var site = program.MultiWrites[instruction.Operand];
                    var value = stack[top - 1];
                    var array = CoerceAssignmentArray(value, site.Offset);
                    var values = array is null ? stack.AsSpan(top - 1, 1) : array.Elements;
                    for (var i = 0; i < site.Targets.Length; i++)
                        frame.Set(site.Targets[i], i < values.Length ? values[i] : nil);
                    break;
                }
                case Opcode.Pop:
                    stack[--top] = default;
                    break;
                case Opcode.Jump:
                    pc = instruction.Operand;
                    break;
                case Opcode.Transfer:
                {
                    var transfer = program.Transfers[instruction.Operand];
                    var value = transfer.KeepValue ? stack[top - 1] : default;
                    stack.AsSpan(transfer.Depth, top - transfer.Depth).Clear();
                    top = transfer.Depth;
                    if (transfer.KeepValue)
                        stack[top++] = value;
                    pc = transfer.Target;
                    break;
                }
                case Opcode.JumpIfFalse:
                case Opcode.JumpIfTrue:
                {
                    var truthy = IsTruthy(stack[--top]);
                    stack[top] = default;
                    if (truthy == (instruction.Code == Opcode.JumpIfTrue))
                        pc = instruction.Operand;
                    break;
                }
                case Opcode.KeepIfFalse:
                case Opcode.KeepIfTrue:
                    if (IsTruthy(stack[top - 1]) == (instruction.Code == Opcode.KeepIfTrue))
                        pc = instruction.Operand;
                    break;
                case Opcode.CopyCaseSubject:
                    stack[top] = stack[top - 2];
                    top++;
                    break;
                case Opcode.CaseSplat:
                {
                    var candidates = stack[top - 1];
                    RubyValue? subject = instruction.Integer != 0 ? stack[top - 2] : (RubyValue?)null;
                    stack[top - 1] = MatchWhenSplat(candidates, subject, frame, instruction.Operand)
                        ? rubyTrue : rubyFalse;
                    break;
                }
                case Opcode.PatternCache:
                    stack[top++] = new PatternCache(objectClass);
                    break;
                case Opcode.PatternMatch:
                {
                    var cache = (PatternCache)stack[top - 1].Reference!;
                    cache.MissingKey = null;
                    stack[top] = Boolean(MatchesPattern(program.Patterns[instruction.Operand], stack[top - 2],
                        frame, (int)instruction.Integer, cache));
                    top++;
                    break;
                }
                case Opcode.NoMatch:
                    throw CreatePatternError(stack[top - 2], (PatternCache)stack[top - 1].Reference!, instruction.Operand,
                        singleClause: instruction.Integer != 0);
                case Opcode.Range:
                    stack[top - 2] = CreateRange(stack[top - 2], stack[top - 1], instruction.Integer != 0,
                        instruction.Operand);
                    stack[--top] = default;
                    break;
                case Opcode.Hash:
                    stack[top++] = new RubyHash(hashClass, hashKeyMethods, keywords: instruction.Operand != 0);
                    break;
                case Opcode.HashSet:
                    ((RubyHash)stack[top - 3].Reference!).SetLiteral(stack[top - 2], stack[top - 1]);
                    stack.AsSpan(top - 2, 2).Clear();
                    top -= 2;
                    break;
                case Opcode.HashMerge:
                {
                    var destination = (RubyHash)stack[top - 2].Reference!;
                    var operand = stack[top - 1];
                    if (!destination.IsKeywordArguments || operand.Reference != nil)
                    {
                        var source = ConvertToHash(operand, instruction.Operand);
                        if (instruction.Integer != 0)
                            stack[top - 2] = source.Copy(keywords: true);
                        else
                            foreach (var (key, value) in source.Entries)
                                destination.Set(key, value);
                    }
                    stack[--top] = default;
                    break;
                }
                case Opcode.Defined:
                    stack[top++] = CheckDefined(program.Definitions[instruction.Operand], frame);
                    break;
                case Opcode.JumpIfNil:
                    if (stack[top - 1].Reference == nil)
                        pc = instruction.Operand;
                    break;
                case Opcode.CheckMethodName:
                {
                    throw ErrorAt(instruction.Operand, "Only UTF-8 text is supported.");
                }
                case Opcode.OptPlus:
                {
                    var left = stack[top - 2];
                    var right = stack[top - 1];
                    if (left.IsSmallInteger && right.IsSmallInteger &&
                        (redefinedIntegerOperators & (1UL << (int)Opcode.OptPlus)) == 0)
                    {
                        stack[top - 2] = RubyValue.FromInteger(left.SmallInteger + right.SmallInteger, integerClass);
                        stack[--top] = default;
                        break;
                    }

                    goto case Opcode.Send;
                }
                case Opcode.OptLessThan:
                case Opcode.OptLessThanOrEqual:
                case Opcode.OptGreaterThan:
                case Opcode.OptGreaterThanOrEqual:
                case Opcode.OptEqual:
                {
                    var left = stack[top - 2];
                    var right = stack[top - 1];
                    if (!left.IsSmallInteger || !right.IsSmallInteger ||
                        (redefinedIntegerOperators & (1UL << (int)instruction.Code)) != 0)
                        goto case Opcode.Send;

                    var matches = instruction.Code switch
                    {
                        Opcode.OptLessThan => left.SmallInteger < right.SmallInteger,
                        Opcode.OptLessThanOrEqual => left.SmallInteger <= right.SmallInteger,
                        Opcode.OptGreaterThan => left.SmallInteger > right.SmallInteger,
                        Opcode.OptGreaterThanOrEqual => left.SmallInteger >= right.SmallInteger,
                        _ => left.SmallInteger == right.SmallInteger
                    };
                    stack[top - 2] = matches ? rubyTrue : rubyFalse;
                    stack[--top] = default;
                    break;
                }
                case Opcode.Send:
                {
                    var site = program.Calls[instruction.Operand];
                    var receiverIndex = top - site.ArgumentCount - 1;
                    var arguments = stack.AsSpan(receiverIndex + 1, site.ArgumentCount);
                    ReadOnlySpan<RubyValue> values = site.Expanded ? ((RubyArray)arguments[0].Reference!).Elements : arguments;
                    var context = new RubyCallContext(frame.Self, site.DiagnosticOffset, site.AllowsPrivate, site.VariableCall,
                        frame.SourceContext, frame.DefinitionPolicy);
                    var name = RequireUtf8(site.Name, site.DiagnosticOffset);
                    var receiver = stack[receiverIndex];
                    // Assignment syntax evaluates to the RHS even when a setter returns another value.
                    var assignedValue = site.AttributeWrite ? values[^1] : default;
                    var previousRestAllocation = pendingRestAllocation;
                    pendingRestAllocation = site.Expanded &&
                        ((RubyArray)arguments[0].Reference!).NativeArgumentSplatCount is { } splatCount &&
                        GetLookupClass(receiver).FindMethod(name) is { } target ? (target.Method, splatCount) : null;
                    var previousCall = frame.CurrentCallOffset;
                    frame.CurrentCallOffset = site.Offset;
                    RubyValue result;
                    try
                    {
                        if (site.LiteralStringFreeze && stringClass.FindMethod(name) is { IsPublic: true } freeze &&
                            freeze.Method.HasSameImplementation(nativeStringFreeze))
                            result = stringClass.SnapshotHashKey((RubyString)receiver.Reference!);
                        else if (site.LiteralArrayExtremum)
                            result = LiteralArrayExtremum(receiver, site.Name == "max");
                        else
                            result = site.Block is { } block
                                ? InvokeBytecodeBlockMessage(receiver, name, values, in context, block, frame)
                                : receiver.SendMessage(this, name, values, in context, keywordNames: site.KeywordNames, keywordStorage: arguments);
                    }
                    finally
                    {
                        frame.CurrentCallOffset = previousCall;
                        pendingRestAllocation = previousRestAllocation;
                    }
                    arguments.Clear();
                    stack[receiverIndex] = site.AttributeWrite ? assignedValue : result;
                    top = receiverIndex + 1;
                    break;
                }
                case Opcode.Super:
                {
                    var forward = instruction.Integer == -1;
                    var expanded = instruction.Integer == -2;
                    var count = forward ? 0 : expanded ? 1 : (int)instruction.Integer;
                    top -= count;
                    var arguments = stack.AsSpan(top, count);
                    var previousCall = frame.CurrentCallOffset;
                    frame.CurrentCallOffset = instruction.Operand;
                    RubyValue result;
                    try
                    {
                        result = InvokeSuper(frame, expanded ? ((RubyArray)arguments[0].Reference!).Elements : arguments,
                            forward, instruction.Operand, expanded ? ((RubyArray)arguments[0].Reference!).NativeArgumentSplatCount : null);
                    }
                    finally { frame.CurrentCallOffset = previousCall; }
                    arguments.Clear();
                    stack[top++] = result;
                    break;
                }
                case Opcode.ToSplat:
                {
                    var value = stack[top - 1];
                    var values = ExpandSplat(value, instruction.Operand);
                    var array = new RubyArray(arrayClass, values);
                    stack[top - 1] = instruction.Integer != 0
                        ? array.WithNativeStorageOf((RubyArray)value.Reference!) : array.WithNativeCapacity(values.Length);
                    break;
                }
                case Opcode.ExpandedArray:
                {
                    var shape = program.ArrayShapes[instruction.Operand];
                    top -= shape.Length;
                    var elements = new List<RubyValue>();
                    var capacityDescriptor = (int)instruction.Integer;
                    long nativeCapacity = capacityDescriptor > 0 ? capacityDescriptor - 1 : 0;
                    var capacityBoundary = capacityDescriptor < 0 ? -capacityDescriptor - 1 : -1;
                    var argumentSplatBoundary = (int)(instruction.Integer >> 32) - 1;
                    var argumentPrefixCount = 0;
                    for (var i = 0; i < shape.Length; i++)
                    {
                        var value = stack[top + i];
                        if (i == capacityBoundary) nativeCapacity = elements.Count;
                        if (i == argumentSplatBoundary) argumentPrefixCount = elements.Count;
                        if (shape[i])
                        {
                            foreach (var element in ((RubyArray)value.Reference!).Elements)
                                elements.Add(element);
                        }
                        else
                            elements.Add(value);
                    }
                    if (capacityDescriptor == 0)
                        nativeCapacity = ((RubyArray)stack[top].Reference!).NativeEmbedCapacity;
                    stack.AsSpan(top, shape.Length).Clear();
                    stack[top++] = new RubyArray(arrayClass, elements.ToArray()).WithNativeCapacity(nativeCapacity)
                        .WithNativeArgumentSplatCount(argumentSplatBoundary < 0 ? null : elements.Count - argumentPrefixCount);
                    break;
                }
                case Opcode.Array:
                {
                    top -= instruction.Operand;
                    var elements = stack.AsSpan(top, instruction.Operand);
                    var array = new RubyArray(arrayClass, elements.ToArray()).WithNativeCapacity(instruction.Integer);
                    elements.Clear();
                    stack[top++] = array;
                    break;
                }
                case Opcode.ToString:
                    stack[top - 1] = ConvertToString(stack[top - 1]);
                    break;
                case Opcode.Interpolate:
                {
                    var site = program.Interpolations[instruction.Operand];
                    top -= site.DynamicCount;
                    var values = stack.AsSpan(top, site.DynamicCount);
                    RubyValue result;
                    if (site.Parts is string?[] { Length: > 0 } textParts && textParts[0] is not null &&
                        TryConcatenateUtf8Text(textParts, values, out var text))
                        result = site.Symbol ? InternDynamicSymbol(text) : new RubyString(stringClass, utf8Encoding, text);
                    else
                    {
                        var interpolation = site.Parts is [null]
                            ? (RubyString)values[0].Reference!
                            : ConcatenateByteInterpolation(site.Parts, values, site.SourceEncoding);
                        result = site.Symbol ? InternDynamicSymbol(interpolation) : interpolation;
                    }
                    values.Clear();
                    stack[top++] = result;
                    break;
                }
                case Opcode.ResolveNamespace:
                {
                    var site = program.Constants[instruction.Operand];
                    RubyValue? parent = instruction.Integer != 0 ? stack[--top] : (RubyValue?)null;
                    stack[top++] = ResolveConstantNamespace(site, frame, parent);
                    break;
                }
                case Opcode.ReadConstant:
                    stack[top - 1] = ReadConstant(program.Constants[instruction.Operand],
                        (RubyModule)stack[top - 1].Reference!, frame);
                    break;
                case Opcode.WriteConstant:
                    (frame.ConstantScope?.Namespace ?? objectClass)
                        .SetConstant(program.Strings[instruction.Operand], stack[top - 1]);
                    break;
                case Opcode.ReadInstanceVariable:
                    stack[top++] = ReadInstanceVariable(frame.Self, program.InstanceVariableNames[instruction.Operand]);
                    break;
                case Opcode.WriteInstanceVariable:
                    WriteInstanceVariable(frame.Self, program.InstanceVariableNames[instruction.Operand], stack[top - 1],
                        (int)instruction.Integer);
                    break;
                case Opcode.DefineMethod:
                    stack[top++] = DefineBytecodeMethod(program.Methods[instruction.Operand], frame);
                    break;
                case Opcode.OpenClass:
                case Opcode.OpenModule:
                {
                    var site = program.Classes[instruction.Operand];
                    RubyValue? superclass = site.HasSuperclass ? stack[--top] : (RubyValue?)null;
                    if (site.HasSuperclass)
                        stack[top] = default;
                    var owner = (RubyModule)stack[top - 1].Reference!;
                    var opened = instruction.Code == Opcode.OpenClass ? OpenClass(site.Target, owner, superclass) :
                        OpenModule(site.Target, owner);
                    var nesting = new ConstantScope(opened, frame.ConstantScope);
                    stack[top - 1] = ExecuteBytecode(site.Body,
                        new ExecutionFrame(opened, site.Body.LocalCount, constantScope: nesting,
                            sourceContext: site.Body.SourceContext,
                            definitionPolicy: new RubyMethodDefinitionPolicy(opened)));
                    break;
                }
                case Opcode.OpenSingletonClass:
                {
                    var site = program.SingletonClasses[instruction.Operand];
                    var singleton = OpenSingletonClass(stack[top - 1], site.Offset);
                    var nesting = new ConstantScope(singleton, frame.ConstantScope);
                    stack[top - 1] = ExecuteBytecode(site.Body,
                        new ExecutionFrame(singleton, site.Body.LocalCount, constantScope: nesting,
                            sourceContext: site.Body.SourceContext, definitionPolicy: new RubyMethodDefinitionPolicy(singleton)));
                    break;
                }
                case Opcode.BlockBreak:
                    throw new BlockBreak(stack[top - 1], frame.BlockBoundary);
                case Opcode.Raise:
                {
                    var error = program.Errors[instruction.Operand];
                    throw ErrorAt(error.Offset, error.Message);
                }
                case Opcode.Return:
                    return stack[top - 1];
                default:
                    throw new InvalidOperationException("Invalid bytecode instruction.");
            }
        }
    }

    private RubyValue InvokeBytecodeBlockMessage(RubyValue receiver, string name, ReadOnlySpan<RubyValue> arguments,
        in RubyCallContext context, BytecodeBlock block, ExecutionFrame frame)
    {
        var boundary = new BlockBoundary();
        try
        {
            var invocation = new BytecodeBlockInvocation(this, block, frame, boundary);
            return InvokeMessage(receiver, name, arguments, in context, invocation.Invoke);
        }
        catch (BlockBreak exit) when (ReferenceEquals(exit.Target, boundary))
        {
            return exit.Value;
        }
        finally
        {
            boundary.Active = false;
        }
    }

    private sealed class BytecodeBlockInvocation(RubyInterpreter interpreter, BytecodeBlock block,
        ExecutionFrame frame, BlockBoundary boundary)
    {
        // Captured blocks retain heap frames and their own reusable operand stack.
        // Transfers still target the original send/method, never an unrelated caller.
        private RubyValue[]? stack;

        internal BytecodeProgram Body => block.Body;
        internal ExecutionFrame Parent => frame;
        internal bool CanYieldPair => block.Parameters.Length > 1;

        internal int Arity => block.ForTarget is null ? block.Parameters.Length : 1;

        internal RubyValue Invoke(ReadOnlySpan<RubyValue> values)
        {
            var operands = stack ?? new RubyValue[block.Body.StackSize];
            stack = null;
            try
            {
                return interpreter.RunBytecodeBlock(block, frame, values, operands, boundary);
            }
            catch (BlockBreak exit) when (exit.Target is { Active: false })
            {
                throw interpreter.LocalJumpError("break from proc-closure");
            }
            catch (ReturnExit exit) when (!exit.Target.ReturnActive)
            {
                throw interpreter.LocalJumpError("unexpected return");
            }
            catch (LambdaExit exit) when (!exit.Target.Active)
            {
                throw interpreter.LocalJumpError("unexpected return");
            }
            finally
            {
                Array.Clear(operands);
                stack = operands;
            }
        }
    }

    private RubyRaisedException LocalJumpError(string message) =>
        new(new RubyException(localJumpErrorClass, message), -1);

    private RubyValue RunBytecodeBlock(BytecodeBlock block, ExecutionFrame parent, ReadOnlySpan<RubyValue> arguments, RubyValue[] stack, BlockBoundary boundary)
    {
        if (block.ForTarget is { } target)
        {
            parent.Set(target, arguments.IsEmpty ? nil : arguments[0]);
            var previousBoundary = parent.BlockBoundary;
            parent.BlockBoundary = boundary;
            try { return ExecuteBytecode(block.Body, parent, stack); }
            finally { parent.BlockBoundary = previousBoundary; }
        }

        var frame = new ExecutionFrame(parent.Self, block.Body.LocalCount, parent, blockBoundary: boundary);
        var slots = block.Parameters;
        if (slots.Length > 1 && arguments.Length == 1)
        {
            // Normal fixed-formal block binding uses rb_check_array_type:
            // an actual Array bypasses hooks; optional to_ary may decline by
            // returning nil, while a non-Array response is a type error.
            var value = arguments[0];
            var converted = value.Reference is RubyArray ? value : CheckNativeProtocol(value, "to_ary", []);
            if (converted.Reference is RubyArray array)
                arguments = array.Elements;
            else if (!converted.IsUnset && !converted.HasSameIdentity(nil))
            {
                var name = value.GetClass(integerClass).Name;
                throw ClassTypeError(-1, $"can't convert {name} to Array ({name}#to_ary gives {converted.GetClass(integerClass).Name})");
            }
        }
        for (var i = 0; i < slots.Length && i < arguments.Length; i++)
            frame.Set(slots[i], arguments[i]);

        return ExecuteBytecode(block.Body, frame, stack);
    }

    private RubyValue InvokeProc(RubyProc proc, ReadOnlySpan<RubyValue> arguments) =>
        proc.Block is { } block ? block(arguments) : InvokeLambda(proc, arguments);

    private RubyValue InvokeLambda(RubyProc lambda, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != lambda.Parameters.Length)
            throw ArgumentError(arguments.Length, lambda.Parameters.Length.ToString());

        var boundary = new LambdaBoundary();
        var frame = new ExecutionFrame(lambda.Parent!.Self, lambda.Body!.LocalCount, lambda.Parent,
            lambdaBoundary: boundary);
        for (var i = 0; i < lambda.Parameters.Length; i++)
            frame.Set(lambda.Parameters[i], arguments[i]);
        try
        {
            while (true)
            {
                try
                {
                    return ExecuteBytecode(lambda.Body!, frame);
                }
                catch (LambdaExit exit) when (ReferenceEquals(exit.Target, boundary))
                {
                    if (exit.Action == LambdaExitAction.Redo)
                        continue;
                    return exit.Value;
                }
            }
        }
        finally
        {
            boundary.Active = false;
        }
    }

    private static bool TryConcatenateUtf8Text(string?[] parts, ReadOnlySpan<RubyValue> values, out string text)
    {
        foreach (var value in values)
            if (value.Reference is not RubyString { HasCachedUtf8CompatibleText: true })
            {
                text = string.Empty;
                return false;
            }

        var textValueIndex = 0;
        text = parts.Length switch
        {
            0 => "",
            1 => TextInterpolationPart(parts[0], values, ref textValueIndex),
            2 => string.Concat(TextInterpolationPart(parts[0], values, ref textValueIndex),
                TextInterpolationPart(parts[1], values, ref textValueIndex)),
            3 => string.Concat(TextInterpolationPart(parts[0], values, ref textValueIndex),
                TextInterpolationPart(parts[1], values, ref textValueIndex), TextInterpolationPart(parts[2], values, ref textValueIndex)),
            4 => string.Concat(TextInterpolationPart(parts[0], values, ref textValueIndex),
                TextInterpolationPart(parts[1], values, ref textValueIndex), TextInterpolationPart(parts[2], values, ref textValueIndex),
                TextInterpolationPart(parts[3], values, ref textValueIndex)),
            _ => ConcatenateTextInterpolation(parts, values)
        };
        return true;
    }

    private RubyString ConcatenateByteInterpolation(object?[] parts, ReadOnlySpan<RubyValue> values,
        RubyEncodingKind sourceEncoding)
    {
        var partsAsStrings = new RubyString[parts.Length];
        var dynamicIndex = 0;
        for (var i = 0; i < parts.Length; i++)
        {
            partsAsStrings[i] = parts[i] switch
            {
                // A StringLiteral is the plan's proven valid UTF-8 variant;
                // sourceEncoding only tags the empty interpolation prefix.
                string text => CreateInterpolationTextLiteral(text),
                ByteStringLiteral literal => CreateInterpolationLiteral(literal),
                _ => (RubyString)values[dynamicIndex++].Reference!
            };
        }

        // The compiler explicitly retains or removes the lexical prefix.
        // The first surviving fragment therefore supplies the initial encoding.
        var encoding = partsAsStrings.Length == 0 ? sourceEncoding : partsAsStrings[0].Encoding.Kind;
        // Native concatenation carries coderange from an initial empty prefix,
        // then updates compatibility and cached state after every fragment.
        // A repaired String can still carry BROKEN, so byte-only ASCII tests
        // and a cumulative flag cannot represent these transitions.
        var result = stringClass.CreateBytes([], EncodingFor(encoding));
        foreach (var part in partsAsStrings)
        {
            AppendStringBytes(result, part);
            if (part.Encoding.Kind != RubyEncodingKind.UsAscii && result.Encoding.Kind == RubyEncodingKind.UsAscii)
                result.ChangeEncoding(part.Encoding);
        }
        return result;
    }

    private RubyString CreateInterpolationTextLiteral(string value)
    {
        var text = new RubyString(stringClass, utf8Encoding, value);
        text.CacheLiteralCodeRange();
        return text;
    }

    private RubyString CreateInterpolationLiteral(ByteStringLiteral literal)
    {
        var text = stringClass.CreateBytes(literal.Bytes, EncodingFor(literal.Encoding));
        text.CacheLiteralCodeRange();
        return text;
    }

    private static string TextInterpolationPart(string? part, ReadOnlySpan<RubyValue> values, ref int index) =>
        part ?? ((RubyString)values[index++].Reference!).Value;

    private static string ConcatenateTextInterpolation(string?[] parts, ReadOnlySpan<RubyValue> values)
    {
        var texts = new string[parts.Length];
        var index = 0;
        for (var i = 0; i < parts.Length; i++)
            texts[i] = TextInterpolationPart(parts[i], values, ref index);
        return string.Concat(texts);
    }

    private RubyEncoding EncodingFor(RubyEncodingKind encoding) => encoding switch
    {
        RubyEncodingKind.Utf8 => utf8Encoding,
        RubyEncodingKind.UsAscii => usAsciiEncoding,
        RubyEncodingKind.Ascii8Bit => binaryEncoding,
        _ => throw new InvalidOperationException("Unknown Ruby encoding.")
    };

    private RubyObject MaterializeFrozenNumeric(Expression literal) => literal switch
    {
        RationalLiteral rational => MaterializeRational(rational),
        ImaginaryLiteral imaginary => new RubyComplex(complexClass, RubyValue.FromInteger(0, integerClass),
            MaterializeImaginaryComponent(imaginary.Numeric)),
        _ => throw new InvalidOperationException("Invalid frozen numeric literal.")
    };

    private RubyValue MaterializeImaginaryComponent(Expression numeric) => numeric switch
    {
        SmallIntegerLiteral small => RubyValue.FromInteger(small.Value, integerClass),
        IntegerLiteral integer => new RubyInteger(integerClass, integer.Value),
        FloatLiteral floating => new RubyFloat(floatClass, floating.Value),
        RationalLiteral rational => MaterializeRational(rational),
        _ => throw new InvalidOperationException("Invalid imaginary literal component.")
    };

    private RubyRational MaterializeRational(RationalLiteral literal) =>
        CreateRational(RubyValue.FromInteger(literal.Numerator, integerClass),
            RubyValue.FromInteger(literal.Denominator, integerClass), block: null);

    private enum Opcode
    {
        SmallInteger, Integer, Float, FrozenNumeric, String, ByteString, Lambda, Intrinsic, ReadLocal, WriteLocal, WriteMultipleLocals, Pop, Jump,
        JumpIfFalse, JumpIfTrue, JumpIfNil, CheckMethodName, Send, OptPlus, Raise, Return,
        OptLessThan, OptLessThanOrEqual, OptGreaterThan, OptGreaterThanOrEqual, OptEqual,
        Transfer, BlockBreak, Array, ToString, Interpolate, ResolveNamespace, ReadConstant, WriteConstant, OpenClass,
        ReadInstanceVariable, WriteInstanceVariable, DefineMethod, OpenModule, OpenSingletonClass, Super,
        Symbol, ProtectedBody, MethodReturn, ProtectedLambdaReturn, LambdaExit, Retry, CrossLoop, CurrentError, KeepIfFalse, KeepIfTrue, CopyCaseSubject, CaseSplat, Defined, PatternMatch, NoMatch, PatternCache, Hash, HashSet, HashMerge, Yield, Range, ToSplat, ExpandedArray, GlobalRead, GlobalWrite, ReadOnlyGlobalWrite
    }

    private readonly record struct Instruction(Opcode Code, int Operand = 0, long Integer = 0);
    private readonly record struct BytecodeCallSite(int Offset, string? Name, int ArgumentCount,
        bool AllowsPrivate = false, bool VariableCall = false, BytecodeBlock? Block = null, bool Expanded = false,
        string[]? KeywordNames = null, bool AttributeWrite = false, bool LiteralArrayExtremum = false,
        bool LiteralStringFreeze = false, int DiagnosticOffset = -1);
    private readonly record struct ConstantSite(int Offset, string Name, bool Qualified);
    private readonly record struct ControlTransfer(int Depth, int Target, bool KeepValue);
    private sealed record BytecodeClass(ConstantSite Target, BytecodeProgram Body, bool HasSuperclass);
    private sealed record BytecodeMethod(string Name, BytecodeProgram Body, MethodParameters Parameters);
    private sealed record BytecodeSingletonClass(int Offset, BytecodeProgram Body);
    private sealed record MethodParameters(LocalSlot[] Required, BytecodeDefault[] Optional, bool HasRest,
        LocalSlot? Rest, LocalSlot[] Post, BytecodeKeyword[] Keywords,
        bool HasKeywordRest, LocalSlot? KeywordRest, bool RejectKeywords)
    {
        public int Minimum => Required.Length + Post.Length;
        public int Maximum => Minimum + Optional.Length;
    }
    private sealed record BytecodeKeyword(string Name, LocalSlot Slot, BytecodeProgram? Default);
    private sealed record BytecodeDefault(LocalSlot Slot, BytecodeProgram Value);
    private sealed record BytecodeBlock(BytecodeProgram Body, LocalSlot[] Parameters, LocalSlot? ForTarget = null);
    private sealed record BytecodeLambda(BytecodeProgram Body, LocalSlot[] Parameters);
    private sealed class RubyProc : RubyObject
    {
        public RubyProc(RubyClass type, BytecodeProgram body, LocalSlot[] parameters, ExecutionFrame parent) : base(type)
        {
            Body = body;
            Parameters = parameters;
            Parent = parent;
        }

        public RubyProc(RubyClass type, RubyBlock block) : base(type) => Block = block;
        public BytecodeProgram? Body { get; }
        public LocalSlot[] Parameters { get; } = [];
        public ExecutionFrame? Parent { get; }
        public RubyBlock? Block { get; }
        public bool IsLambda => Block is null;
    }

    private sealed record ByteStringLiteral(byte[] Bytes, RubyEncodingKind Encoding);
    // A frozen literal belongs to its instruction, even when an optimizer
    // shares an equal plan node across multiple occurrences.
    private sealed record FrozenNumericSite(Expression Literal)
    {
        public RubyObject? Value { get; set; }
    }
    private sealed record Interpolation(object?[] Parts, int DynamicCount, bool Symbol, RubyEncodingKind SourceEncoding);
    private sealed record BytecodeRescue(BytecodeProgram[] Types, LocalSlot? Target, BytecodeProgram Body);
    private sealed record BytecodeHandler(BytecodeProgram Body, BytecodeRescue[] Rescues,
        BytecodeProgram? Else, BytecodeProgram? Ensure, object RetryTarget);
    private readonly record struct CrossLoopSite(object Target, LoopAction Action);
    private readonly record struct LoopDestination(int Depth, int Body, int Check, int End);
    private sealed record MultiWriteSite(int Offset, LocalSlot[] Targets);
    private sealed record BytecodeProgram(Instruction[] Instructions, BigInteger[] Integers, double[] Floats,
        FrozenNumericSite[] FrozenNumbers, string[] Strings, InstanceVariableKey[] InstanceVariableNames,
        ByteStringLiteral[] StringLiterals,
        BytecodeCallSite[] Calls, Unsupported[] Errors, ControlTransfer[] Transfers, ConstantSite[] Constants,
        BytecodeClass[] Classes, BytecodeMethod[] Methods, Interpolation[] Interpolations, int LocalCount, int StackSize,
        BytecodeHandler[] Handlers, CrossLoopSite[] CrossLoops, Dictionary<object, LoopDestination> Loops,
        object? RetryTarget, object? BlockTarget, DefinedCheck[] Definitions, BytecodePattern[] Patterns, bool[][] ArrayShapes,
        MultiWriteSite[] MultiWrites, BytecodeLambda[] Lambdas, BytecodeSingletonClass[] SingletonClasses,
        SourceContext SourceContext);

    private static Opcode GetBinaryOperator(string? name) => name switch
    {
        "+" => Opcode.OptPlus,
        "<" => Opcode.OptLessThan,
        "<=" => Opcode.OptLessThanOrEqual,
        ">" => Opcode.OptGreaterThan,
        ">=" => Opcode.OptGreaterThanOrEqual,
        "==" => Opcode.OptEqual,
        _ => Opcode.Send
    };

    private sealed partial class BytecodeCompiler(bool block = false, bool lambda = false,
        bool optimizeRootLambdaExits = false, BytecodeCompiler? regionParent = null, object? retryTarget = null,
        SourceContext? sourceContext = null, bool propagateLambdaReturn = false)
    {
        private readonly List<Instruction> instructions = [];
        private readonly List<BigInteger> integers = [];
        private readonly List<double> floats = [];
        private readonly List<FrozenNumericSite> frozenNumbers = [];
        private readonly List<string> strings = [];
        private readonly List<InstanceVariableKey> instanceVariableNames = [];
        private readonly List<ByteStringLiteral> stringLiterals = [];
        private readonly List<BytecodeCallSite> calls = [];
        private readonly List<Unsupported> errors = [];
        private readonly List<ControlTransfer> transfers = [];
        private readonly List<ConstantSite> constants = [];
        private readonly List<BytecodeClass> classes = [];
        private readonly List<BytecodeMethod> methods = [];
        private readonly List<BytecodeSingletonClass> singletonClasses = [];
        private readonly List<Interpolation> interpolations = [];
        private readonly List<bool[]> arrayShapes = [];
        private readonly List<MultiWriteSite> multiWrites = [];
        private readonly List<BytecodePattern> patterns = [];
        private readonly List<DefinedCheck> definitions = [];
        private readonly List<BytecodeHandler> handlers = [];
        private readonly List<CrossLoopSite> crossLoops = [];
        private readonly Dictionary<object, LoopDestination> loops = [];
        private readonly List<BytecodeLambda> lambdas = [];
        private LoopTargets? currentLoop;

        private readonly object blockToken = new();
        private object? EnclosingBlock => block ? blockToken : regionParent?.EnclosingBlock;
        private bool EnclosingLambda => lambda || regionParent?.EnclosingLambda == true;
        private bool CanDirectlyExitLambda => lambda && optimizeRootLambdaExits && !block && regionParent is null;

        private LoopTargets? EnclosingLoop => currentLoop ?? regionParent?.EnclosingLoop;
        private int depth;
        private int maxDepth;

        public BytecodeProgram Compile(Expression body, int localCount)
        {
            CompileExpression(body);
            Emit(new Instruction(Opcode.Return));
            return new BytecodeProgram(instructions.ToArray(), integers.ToArray(), floats.ToArray(),
                frozenNumbers.ToArray(), strings.ToArray(), instanceVariableNames.ToArray(), stringLiterals.ToArray(),
                calls.ToArray(), errors.ToArray(), transfers.ToArray(), constants.ToArray(), classes.ToArray(),
                methods.ToArray(), interpolations.ToArray(), localCount, maxDepth, handlers.ToArray(),
                crossLoops.ToArray(), loops, retryTarget, block ? blockToken : null, definitions.ToArray(), patterns.ToArray(), arrayShapes.ToArray(),
                multiWrites.ToArray(), lambdas.ToArray(), singletonClasses.ToArray(),
                sourceContext ?? new SourceContext(null, false));
        }

        // Each expression leaves one value on the operand stack.
        private void CompileExpression(Expression expression)
        {
            switch (expression)
            {
                case SmallIntegerLiteral literal:
                    Emit(new Instruction(Opcode.SmallInteger, Integer: literal.Value), stackChange: 1);
                    break;
                case IntegerLiteral literal:
                    Emit(new Instruction(Opcode.Integer, integers.Count), stackChange: 1);
                    integers.Add(literal.Value);
                    break;
                case FloatLiteral literal:
                    Emit(new Instruction(Opcode.Float, floats.Count), stackChange: 1);
                    floats.Add(literal.Value);
                    break;
                case RationalLiteral or ImaginaryLiteral:
                    Emit(new Instruction(Opcode.FrozenNumeric, frozenNumbers.Count), stackChange: 1);
                    frozenNumbers.Add(new FrozenNumericSite(expression));
                    break;
                case StringLiteral literal:
                    Emit(new Instruction(Opcode.String, strings.Count), stackChange: 1);
                    strings.Add(literal.Value);
                    break;
                case EncodedStringLiteral literal:
                    Emit(new Instruction(Opcode.ByteString, stringLiterals.Count), stackChange: 1);
                    stringLiterals.Add(new ByteStringLiteral(literal.Bytes.ToArray(), literal.Encoding));
                    break;
                case Intrinsic intrinsic:
                    PushIntrinsic(intrinsic.Value);
                    break;
                case LambdaPlan lambda:
                    Emit(new Instruction(Opcode.Lambda, lambdas.Count), stackChange: 1);
                    lambdas.Add(new BytecodeLambda(new BytecodeCompiler(lambda: true,
                        optimizeRootLambdaExits: optimizeRootLambdaExits, sourceContext: sourceContext)
                        .Compile(lambda.Body, lambda.LocalCount), lambda.Parameters));
                    break;
                case LocalRead read:
                    EmitLocal(Opcode.ReadLocal, read.Slot);
                    break;
                case LocalCopy copy:
                    EmitLocal(Opcode.ReadLocal, copy.Source);
                    EmitLocal(Opcode.WriteLocal, copy.Destination);
                    break;
                case LocalWrite write:
                    CompileExpression(write.Value);
                    EmitLocal(Opcode.WriteLocal, write.Slot);
                    break;
                case LocalMultiWrite write:
                    CompileExpression(write.Value);
                    Emit(new Instruction(Opcode.WriteMultipleLocals, multiWrites.Count));
                    multiWrites.Add(new MultiWriteSite(write.Offset, write.Targets));
                    break;
                case LocalOperatorWrite write:
                    EmitLocal(Opcode.ReadLocal, write.Slot);
                    CompileExpression(write.Value);
                    EmitSend(new BytecodeCallSite(write.Offset, write.Name, 1));
                    EmitLocal(Opcode.WriteLocal, write.Slot);
                    break;
                case SymbolLiteral symbol:
                    Emit(new Instruction(Opcode.Symbol, strings.Count), stackChange: 1);
                    strings.Add(symbol.Name);
                    break;
                case Yield yield:
                    var yieldExpanded = CompileCallArguments(yield.Arguments);
                    Emit(new Instruction(Opcode.Yield, yield.Offset, yieldExpanded ? -1 : yield.Arguments.Length),
                        stackChange: yieldExpanded ? 0 : 1 - yield.Arguments.Length);
                    break;
                case MethodReturn result:
                    CompileControlValue(result.Arguments);
                    EmitLambdaOrMethodReturn();
                    break;
                case Retry:
                    if (retryTarget is null)
                        CompileExpression(new Unsupported(0, "retry outside rescue"));
                    else
                        Emit(new Instruction(Opcode.Retry), stackChange: 1);
                    break;
                case GlobalRead read:
                    Emit(new Instruction(Opcode.GlobalRead, strings.Count), stackChange: 1);
                    strings.Add(read.Name);
                    break;
                case GlobalWrite write:
                    CompileExpression(write.Value);
                    Emit(new Instruction(IsReadOnlyLoaderGlobal(write.Name) ? Opcode.ReadOnlyGlobalWrite : Opcode.GlobalWrite,
                        strings.Count, write.Offset));
                    strings.Add(write.Name);
                    break;
                case CurrentError:
                    Emit(new Instruction(Opcode.CurrentError), stackChange: 1);
                    break;
                case ProtectedBody guarded:
                    CompileProtectedBody(guarded);
                    break;
                case Statements statements:
                    CompileStatements(statements.Body);
                    break;
                case Logical logical:
                    CompileExpression(logical.Left);
                    var done = Emit(new Instruction(logical.Or ? Opcode.KeepIfTrue : Opcode.KeepIfFalse));
                    Emit(new Instruction(Opcode.Pop), stackChange: -1);
                    CompileExpression(logical.Right);
                    Patch(done);
                    break;
                case Case choice:
                    CompileCase(choice);
                    break;
                case RangeLiteral range:
                    CompileExpression(range.Start);
                    CompileExpression(range.End);
                    Emit(new Instruction(Opcode.Range, range.Offset, range.ExcludesEnd ? 1 : 0), stackChange: -1);
                    break;
                case HashLiteral literal:
                    Emit(new Instruction(Opcode.Hash, literal.Keywords ? 1 : 0), stackChange: 1);
                    var shadowedKeywords = ShadowedKeywordEntries(literal);
                    for (var i = 0; i < literal.Entries.Length; i++)
                    {
                        var entry = literal.Entries[i];
                        if (shadowedKeywords?[i] == true)
                        {
                            CompileExpression(entry.Value);
                            Emit(new Instruction(Opcode.Pop), stackChange: -1);
                            continue;
                        }
                        if (entry.Key is { } key)
                            CompileExpression(key);
                        CompileExpression(entry.Value);
                        if (entry.Key is null)
                            // Sole keyword ** retains Hash state; literal and
                            // combined merges construct a new nil-default Hash.
                            Emit(new Instruction(Opcode.HashMerge, entry.Offset,
                                literal.Keywords && literal.Entries.Length == 1 ? 1 : 0), stackChange: -1);
                        else
                            Emit(new Instruction(Opcode.HashSet), stackChange: -2);
                    }
                    break;
                case PatternCase choice:
                    CompilePatternCase(choice);
                    break;
                case Defined defined:
                    Emit(new Instruction(Opcode.Defined, definitions.Count), stackChange: 1);
                    definitions.Add(CompileDefined(defined.Value));
                    break;
                case Conditional conditional:
                    CompileConditional(conditional);
                    break;
                case ConditionalLoop loop:
                    CompileLoop(loop);
                    break;
                case Call call:
                    CompileCall(call);
                    break;
                case LoopControl control:
                    CompileLoopControl(control);
                    break;
                case ArrayExpression array:
                    CompileArray(array.Elements);
                    break;
                case InterpolatedString interpolation:
                    CompileInterpolation(interpolation.Parts, interpolation.Symbol, interpolation.Encoding);
                    break;
                case ConstantRead read:
                    Emit(new Instruction(Opcode.ReadConstant, CompileNamespace(read)));
                    break;
                case ConstantWrite write:
                    CompileExpression(write.Value);
                    Emit(new Instruction(Opcode.WriteConstant, strings.Count));
                    strings.Add(write.Name);
                    break;
                case ClassDeclaration declaration:
                    CompileNamespaceBody(declaration.Target, declaration.Superclass, declaration.Body,
                        declaration.LocalCount, Opcode.OpenClass);
                    break;
                case ModuleDeclaration declaration:
                    CompileNamespaceBody(declaration.Target, null, declaration.Body, declaration.LocalCount,
                        Opcode.OpenModule);
                    break;
                case SingletonClassDeclaration declaration:
                    CompileExpression(declaration.Target);
                    Emit(new Instruction(Opcode.OpenSingletonClass, singletonClasses.Count));
                    singletonClasses.Add(new BytecodeSingletonClass(declaration.Offset,
                        new BytecodeCompiler(optimizeRootLambdaExits: optimizeRootLambdaExits, sourceContext: sourceContext)
                            .Compile(declaration.Body, declaration.LocalCount)));
                    break;
                case SuperCall call:
                    var arguments = call.Arguments ?? [];
                    var superExpanded = CompileCallArguments(arguments);
                    Emit(new Instruction(Opcode.Super, call.Offset,
                        call.Arguments is null ? -1 : superExpanded ? -2 : arguments.Length),
                        stackChange: superExpanded ? 0 : 1 - arguments.Length);
                    break;
                case MethodDefinition definition:
                    Emit(new Instruction(Opcode.DefineMethod, methods.Count), stackChange: 1);
                    methods.Add(new BytecodeMethod(definition.Name,
                        new BytecodeCompiler(optimizeRootLambdaExits: optimizeRootLambdaExits, sourceContext: sourceContext)
                            .Compile(definition.Body, definition.LocalCount),
                        CompileMethodParameters(definition.Parameters)));
                    break;
                case InstanceVariableRead read:
                    Emit(new Instruction(Opcode.ReadInstanceVariable, instanceVariableNames.Count), stackChange: 1);
                    instanceVariableNames.Add(LexicalInstanceVariableName(read.Name));
                    break;
                case InstanceVariableWrite write:
                    CompileExpression(write.Value);
                    Emit(new Instruction(Opcode.WriteInstanceVariable, instanceVariableNames.Count, write.Offset));
                    instanceVariableNames.Add(LexicalInstanceVariableName(write.Name));
                    break;
                case ForLoop loop:
                    CompileExpression(loop.Collection);
                    var body = new BytecodeCompiler(block: true, lambda: EnclosingLambda,
                        optimizeRootLambdaExits: optimizeRootLambdaExits, sourceContext: sourceContext).Compile(loop.Body, localCount: 0);
                    EmitSend(new BytecodeCallSite(loop.Offset, "each", 0,
                        Block: new BytecodeBlock(body, [], loop.Target)));
                    break;
                case Unsupported error:
                    Emit(new Instruction(Opcode.Raise, errors.Count), stackChange: 1);
                    errors.Add(error);
                    break;
                default:
                    throw new RubyExecutionException($"Bytecode executor does not support {expression.GetType().Name}.");
            }
        }

        private void CompileStatements(Expression[] body)
        {
            if (body.Length == 0)
            {
                PushIntrinsic(IntrinsicValue.Nil);
                return;
            }

            for (var i = 0; i < body.Length; i++)
            {
                CompileExpression(body[i]);
                if (i + 1 < body.Length)
                    Emit(new Instruction(Opcode.Pop), stackChange: -1);
            }
        }

        private MethodParameters CompileMethodParameters(PositionalParameters parameters) => new(
            parameters.Required,
            parameters.Optional.Select(parameter => new BytecodeDefault(parameter.Slot,
                new BytecodeCompiler(optimizeRootLambdaExits: optimizeRootLambdaExits, sourceContext: sourceContext).Compile(parameter.Value, 0))).ToArray(),
            parameters.HasRest, parameters.Rest, parameters.Post,
            parameters.Keywords.Select(parameter => new BytecodeKeyword(parameter.Name, parameter.Slot,
                parameter.Default is { } value ? new BytecodeCompiler(optimizeRootLambdaExits: optimizeRootLambdaExits, sourceContext: sourceContext)
                    .Compile(value, 0) : null)).ToArray(),
            parameters.HasKeywordRest, parameters.KeywordRest, parameters.RejectKeywords);

        private void CompileProtectedBody(ProtectedBody guarded)
        {
            var token = new object();
            BytecodeProgram CompileRegion(Expression expression, object? retry, bool propagateReturn = false) =>
                new BytecodeCompiler(optimizeRootLambdaExits: optimizeRootLambdaExits, regionParent: this,
                    retryTarget: retry, sourceContext: sourceContext, propagateLambdaReturn: propagateReturn)
                    .Compile(expression, localCount: 0);

            // Only the body of an ensure-only region can relay a return to its caller.
            // Every caller up to the lambda root must participate in the relay.
            var relayBodyReturn = (CanDirectlyExitLambda || propagateLambdaReturn) &&
                guarded.Ensure is not null && guarded.Rescues.Length == 0 && guarded.Else is null;

            Emit(new Instruction(Opcode.ProtectedBody, handlers.Count), stackChange: 1);
            handlers.Add(new BytecodeHandler(CompileRegion(guarded.Body, retryTarget, relayBodyReturn),
                guarded.Rescues.Select(clause => new BytecodeRescue(
                    clause.Types.Select(type => CompileRegion(type, retryTarget)).ToArray(), clause.Target,
                    CompileRegion(clause.Body, token))).ToArray(),
                guarded.Else is null ? null : CompileRegion(guarded.Else, retryTarget),
                guarded.Ensure is null ? null : CompileRegion(guarded.Ensure, retryTarget), token));
        }

        private void EmitLambdaOrMethodReturn()
        {
            if (CanDirectlyExitLambda)
                Emit(new Instruction(Opcode.Return));
            else if (propagateLambdaReturn)
                Emit(new Instruction(Opcode.ProtectedLambdaReturn));
            else if (EnclosingLambda)
                Emit(new Instruction(Opcode.LambdaExit, (int)LambdaExitAction.Return));
            else
                Emit(new Instruction(Opcode.MethodReturn));
        }

        private void CompileCase(Case choice)
        {
            var initialDepth = depth;
            var hasSubject = choice.Subject is not null;
            if (choice.Subject is { } subject)
                CompileExpression(subject);

            var completed = new List<int>();
            foreach (var clause in choice.Clauses)
            {
                var matches = new List<int>();
                foreach (var condition in clause.Conditions)
                {
                    CompileExpression(condition.Value);
                    if (condition.Splat)
                        Emit(new Instruction(Opcode.CaseSplat, choice.Offset, hasSubject ? 1 : 0));
                    else if (hasSubject)
                    {
                        Emit(new Instruction(Opcode.CopyCaseSubject), stackChange: 1);
                        EmitSend(new BytecodeCallSite(choice.Offset, "===", 1, AllowsPrivate: true));
                    }

                    matches.Add(Emit(new Instruction(Opcode.JumpIfTrue), stackChange: -1));
                }

                var next = Emit(new Instruction(Opcode.Jump));
                foreach (var match in matches)
                    Patch(match);
                if (hasSubject)
                    Emit(new Instruction(Opcode.Pop), stackChange: -1);
                CompileExpression(clause.Body);
                completed.Add(Emit(new Instruction(Opcode.Jump)));
                Patch(next);
                depth = initialDepth + (hasSubject ? 1 : 0);
            }

            if (hasSubject)
                Emit(new Instruction(Opcode.Pop), stackChange: -1);
            CompileExpression(choice.Else);
            foreach (var exit in completed)
                Patch(exit);
        }

        private void CompileConditional(Conditional conditional)
        {
            CompileExpression(conditional.Predicate);
            var alternative = Emit(new Instruction(conditional.Negated ? Opcode.JumpIfTrue : Opcode.JumpIfFalse),
                stackChange: -1);
            var branchDepth = depth;
            CompileExpression(conditional.Body);
            var done = Emit(new Instruction(Opcode.Jump));

            Patch(alternative);
            depth = branchDepth;
            CompileExpression(conditional.Alternative);
            Patch(done);
        }

        private sealed class LoopTargets(int depth, int body)
        {
            public object Token { get; } = new();
            public bool HasCrossExit { get; set; }
            public int Depth { get; } = depth;
            public int Body { get; } = body;
            public List<int> Next { get; } = [];
            public List<int> Break { get; } = [];
        }

        private void CompileLoop(ConditionalLoop loop)
        {
            var initialCheck = loop.BodyFirst ? -1 : Emit(new Instruction(Opcode.Jump));
            var outer = currentLoop;
            var targets = new LoopTargets(depth, instructions.Count);
            currentLoop = targets;
            CompileExpression(loop.Body);
            Emit(new Instruction(Opcode.Pop), stackChange: -1);

            if (initialCheck >= 0)
                Patch(initialCheck);

            var check = instructions.Count;
            CompileExpression(loop.Predicate);
            Emit(new Instruction(loop.Until ? Opcode.JumpIfFalse : Opcode.JumpIfTrue, targets.Body), stackChange: -1);
            PushIntrinsic(IntrinsicValue.Nil);

            if (targets.HasCrossExit)
                loops.Add(targets.Token, new LoopDestination(targets.Depth, targets.Body, check, instructions.Count));

            foreach (var next in targets.Next)
                transfers[next] = transfers[next] with { Target = check };
            foreach (var exit in targets.Break)
                transfers[exit] = transfers[exit] with { Target = instructions.Count };
            currentLoop = outer;
        }

        private void CompileLoopControl(LoopControl control)
        {
            var initialDepth = depth;
            if (control.Action != LoopAction.Redo)
                CompileControlValue(control.Arguments);

            if (currentLoop is { } loop)
            {
                if (control.Action == LoopAction.Break)
                    loop.Break.Add(transfers.Count);
                else if (control.Action == LoopAction.Next)
                    loop.Next.Add(transfers.Count);

                EmitTransfer(loop.Depth, loop.Body, keepValue: control.Action == LoopAction.Break);
            }
            else if (regionParent?.EnclosingLoop is { } enclosing)
            {
                enclosing.HasCrossExit = true;
                Emit(new Instruction(Opcode.CrossLoop, crossLoops.Count));
                crossLoops.Add(new CrossLoopSite(enclosing.Token, control.Action));
            }
            else if (regionParent?.EnclosingBlock is { } blockTarget)
            {
                Emit(new Instruction(Opcode.CrossLoop, crossLoops.Count));
                crossLoops.Add(new CrossLoopSite(blockTarget, control.Action));
            }
            else if (!block && CanDirectlyExitLambda)
            {
                if (control.Action == LoopAction.Redo)
                    EmitTransfer(0, 0, keepValue: false);
                else
                    Emit(new Instruction(Opcode.Return));
            }
            else if (!block && EnclosingLambda)
            {
                if (control.Action == LoopAction.Redo)
                    PushIntrinsic(IntrinsicValue.Nil);
                Emit(new Instruction(Opcode.LambdaExit, (int)ToLambdaExitAction(control.Action)));
            }
            else if (!block)
            {
                throw new RubyExecutionException("Invalid bytecode loop control outside a loop or block.");
            }
            else if (control.Action == LoopAction.Redo)
            {
                EmitTransfer(0, 0, keepValue: false);
            }
            else
            {
                Emit(new Instruction(control.Action == LoopAction.Break ? Opcode.BlockBreak : Opcode.Return));
            }

            // The expression has no fall-through. Keep the compiler's stack
            // contract for any code emitted after it.
            depth = initialDepth + 1;
        }

        private void EmitTransfer(int targetDepth, int target, bool keepValue)
        {
            Emit(new Instruction(Opcode.Transfer, transfers.Count));
            transfers.Add(new ControlTransfer(targetDepth, target, keepValue));
        }

        private static LambdaExitAction ToLambdaExitAction(LoopAction action) => action switch
        {
            LoopAction.Break => LambdaExitAction.Break,
            LoopAction.Next => LambdaExitAction.Next,
            LoopAction.Redo => LambdaExitAction.Redo,
            _ => throw new InvalidOperationException("Invalid lambda control-flow action.")
        };

        private void CompileControlValue(Expression[] arguments)
        {
            switch (arguments.Length)
            {
                case 0: PushIntrinsic(IntrinsicValue.Nil); break;
                case 1 when arguments[0] is not ArraySplat: CompileExpression(arguments[0]); break;
                default: CompileArray(arguments); break;
            }
        }

        private void CompileArray(Expression[] elements, bool callArguments = false)
        {
            foreach (var element in elements)
            {
                if (element is ArraySplat expansion)
                {
                    CompileExpression(expansion.Value);
                    var operand = expansion.Value;
                    while (operand is Statements { Body.Length: > 0 } body) operand = body.Body[^1];
                    Emit(new Instruction(Opcode.ToSplat, expansion.Offset,
                        operand is ArrayExpression { Elements: not [ArraySplat] } ? 1 : 0));
                }
                else
                {
                    CompileExpression(element);
                }
            }

            if (elements.Any(element => element is ArraySplat))
            {
                var allocation = (uint)(int)NativeExpandedArrayCapacity(elements);
                var argumentSplat = callArguments ? NativeArgumentSplatBoundary(elements) : -1;
                var metadata = ((long)(argumentSplat + 1) << 32) | allocation;
                Emit(new Instruction(Opcode.ExpandedArray, arrayShapes.Count, metadata), stackChange: 1 - elements.Length);
                arrayShapes.Add(elements.Select(element => element is ArraySplat).ToArray());
            }
            else
            {
                Emit(new Instruction(Opcode.Array, elements.Length, NativeArrayCapacity(elements)), stackChange: 1 - elements.Length);
            }
        }

        private static bool NativeStaticArrayElement(Expression value) =>
            value is SmallIntegerLiteral or IntegerLiteral or FloatLiteral or RationalLiteral or ImaginaryLiteral or SymbolLiteral ||
            value is Intrinsic { Value: IntrinsicValue.Nil or IntrinsicValue.True or IntrinsicValue.False };

        private static int NativeArgumentSplatBoundary(Expression[] elements)
        {
            // Leading splats retain ARGS_SPLAT, including direct literals.
            // After an explicit prefix the parser expands direct literal lists.
            if (elements[0] is ArraySplat) return 0;
            bool Literal(Expression expression) => expression is ArrayExpression array &&
                array.Elements is not [ArraySplat] && array.Elements.All(e => e is not ArraySplat s || Literal(s.Value));
            for (var i = 0; i < elements.Length; i++)
                if (elements[i] is ArraySplat splat && !Literal(splat.Value)) return i;
            return -1;
        }

        private static long NativeExpandedArrayCapacity(Expression[] elements)
        {
            var flattened = new List<Expression>();
            bool Flatten(Expression[] values)
            {
                foreach (var value in values)
                {
                    if (value is ArraySplat splat)
                    {
                        var operand = splat.Value;
                        if (operand is not ArrayExpression { Elements.Length: > 0 } nested ||
                            nested.Elements is [ArraySplat] || !Flatten(nested.Elements)) return false;
                    }
                    else flattened.Add(value);
                }
                return true;
            }
            if (Flatten(elements)) return NativeArrayCapacity(flattened.ToArray()) + 1;
            if (elements is [ArraySplat]) return 0; // retain literal/splat allocation after peephole removal
            var lastSplat = 0;
            for (var i = 0; i < elements.Length; i++)
            {
                if (elements[i] is not ArraySplat) continue;
                flattened.Clear();
                if (!Flatten([elements[i]])) lastSplat = i;
            }
            var boundary = lastSplat < elements.Length - 1 ? lastSplat + 1 : lastSplat;
            return -(boundary + 1L); // dup first operand immediately before final concatarray
        }

        private static int NativeArrayCapacity(Expression[] elements)
        {
            // compile.c compile_array: duparray for all-static input or static
            // runs >=64, newarray chunks <=256, concatarray duplicates its left
            // operand. Only the last allocation's hint determines the GC slot.
            var first = true;
            var stack = 0;
            var count = 0;
            var hint = 0;
            void Flush()
            {
                if (stack == 0) return;
                hint = first ? stack : count;
                count += stack;
                stack = 0;
                first = false;
            }
            for (var i = 0; i < elements.Length;)
            {
                var run = 1;
                if (NativeStaticArrayElement(elements[i]))
                {
                    while (i + run < elements.Length && NativeStaticArrayElement(elements[i + run])) run++;
                    if ((first && stack == 0 && i + run == elements.Length) || run >= 64)
                    {
                        Flush();
                        hint = first ? 0 : count;
                        count += run;
                        first = false;
                        i += run;
                        continue;
                    }
                }
                for (var end = i + run; i < end; i++)
                {
                    stack++;
                    if (stack >= 256) Flush();
                }
            }
            Flush();
            return hint;
        }

        private void CompileInterpolation(Expression[] expressions, bool symbol, RubyEncodingKind sourceEncoding)
        {
            expressions = InterpolationFragments(expressions, sourceEncoding).ToArray();
            if (!symbol && expressions is [var only])
            {
                CompileExpression(only);
                if (!IsStaticString(only))
                    Emit(new Instruction(Opcode.ToString));
                return;
            }
            var utf8TextOnly = sourceEncoding == RubyEncodingKind.Utf8 &&
                !expressions.Any(expression => expression is EncodedStringLiteral);
            object?[] parts = utf8TextOnly ? new string?[expressions.Length] : new object?[expressions.Length];
            var dynamicCount = 0;
            for (var i = 0; i < expressions.Length; i++)
            {
                if (expressions[i] is StringLiteral literal)
                {
                    parts[i] = literal.Value;
                }
                else if (expressions[i] is EncodedStringLiteral encoded)
                {
                    parts[i] = new ByteStringLiteral(encoded.Bytes.ToArray(), encoded.Encoding);
                }
                else
                {
                    CompileExpression(expressions[i]);
                    Emit(new Instruction(Opcode.ToString));
                    dynamicCount++;
                }
            }
            Emit(new Instruction(Opcode.Interpolate, interpolations.Count), stackChange: 1 - dynamicCount);
            interpolations.Add(new Interpolation(parts, dynamicCount, symbol, sourceEncoding));
        }

        private static bool IsStaticString(Expression expression) =>
            expression is StringLiteral or EncodedStringLiteral;

        private static bool IsEmptyString(Expression expression) => expression switch
        {
            StringLiteral literal => literal.Value.Length == 0,
            EncodedStringLiteral literal => literal.Bytes.Length == 0,
            _ => false
        };

        private static List<Expression> InterpolationFragments(Expression[] expressions, RubyEncodingKind encoding)
        {
            var fragments = new List<Expression>();
            if (expressions.Length == 0 || !IsStaticString(expressions[0]))
                fragments.Add(encoding == RubyEncodingKind.Utf8 ? new StringLiteral("") :
                    new EncodedStringLiteral(ReadOnlyMemory<byte>.Empty, encoding));
            foreach (var expression in expressions)
            {
                // Consecutive empty lexical fragments are one parser literal.
                if (IsEmptyString(expression) && fragments.Count != 0 && IsEmptyString(fragments[^1]))
                    continue;
                fragments.Add(expression);
            }

            // compile_dstr_fragments removes its empty initial literal only
            // when a later lexical literal exists, before nested DSTR code is
            // flattened. Runtime empty strings never establish that proof.
            if (fragments.Count > 1 && IsEmptyString(fragments[0]) && fragments.Skip(1).Any(IsStaticString))
                fragments.RemoveAt(0);

            var expanded = new List<Expression>();
            foreach (var fragment in fragments)
            {
                if (fragment is InterpolatedString { Symbol: false } nested)
                    expanded.AddRange(InterpolationFragments(nested.Parts, nested.Encoding));
                else
                    expanded.Add(fragment);
            }
            // The native putstring/putobject-empty + concatstrings peephole
            // removes only trailing proven literals, never arbitrary dynamic
            // expressions or their evaluation/to_s calls.
            while (expanded.Count > 1 && IsEmptyString(expanded[^1]))
                expanded.RemoveAt(expanded.Count - 1);
            return expanded;
        }

        private int CompileNamespace(ConstantRead constant)
        {
            if (constant.Namespace is { } parent)
                CompileExpression(parent);

            var index = constants.Count;
            constants.Add(new ConstantSite(constant.Offset, constant.Name, constant.Qualified));
            Emit(new Instruction(Opcode.ResolveNamespace, index, constant.Namespace is null ? 0 : 1),
                stackChange: constant.Namespace is null ? 1 : 0);
            return index;
        }

        private void CompileNamespaceBody(ConstantRead name, Expression? superclass, Expression body, int localCount,
            Opcode opcode)
        {
            var target = CompileNamespace(name);
            if (superclass is not null)
                CompileExpression(superclass);
            Emit(new Instruction(opcode, classes.Count), stackChange: superclass is null ? 0 : -1);
            classes.Add(new BytecodeClass(constants[target],
                new BytecodeCompiler(optimizeRootLambdaExits: optimizeRootLambdaExits, sourceContext: sourceContext).Compile(body, localCount), superclass is not null));
        }

        // CRuby removes earlier duplicate keys from an all-Symbol keyword list,
        // but still evaluates their values at the original positions. Ordinary
        // Hash literals and lists with splats/dynamic keys have separate rules.
        private static bool[]? ShadowedKeywordEntries(HashLiteral literal)
        {
            if (!literal.Keywords || !literal.Entries.All(entry => StaticKeywordName(entry.Key) is not null))
                return null;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            bool[]? shadowed = null;
            for (var i = literal.Entries.Length - 1; i >= 0; i--)
                if (!seen.Add(StaticKeywordName(literal.Entries[i].Key)!))
                    (shadowed ??= new bool[literal.Entries.Length])[i] = true;
            return shadowed;
        }

        private static string? StaticKeywordName(Expression? key) => key switch
        {
            SymbolLiteral symbol => symbol.Name,
            // Optimizer v2 may wrap a constant to force generic dispatch. A
            // single-expression sequence has exactly the same key semantics.
            Statements { Body: [var only] } => StaticKeywordName(only),
            _ => null
        };

        private void CompileCall(Call call)
        {
            if (call.Receiver is { } receiver)
                CompileExpression(receiver);
            else
                PushIntrinsic(IntrinsicValue.Self);

            var done = call.SafeNavigation ? Emit(new Instruction(Opcode.JumpIfNil)) : -1;
            // Ordinary calls validate the name before evaluating any argument.
            if (call.Name is null)
                Emit(new Instruction(Opcode.CheckMethodName, sourceContext?.CallOrigin(call.Offset) ?? call.Offset));

            string[]? keywordNames = null;
            var expanded = false;
            var argumentCount = call.Arguments.Length;
            if (!call.AttributeWrite && call.Block is null && call.Arguments.Length > 0 &&
                !call.Arguments.Any(argument => argument is ArraySplat) &&
                call.Arguments[^1] is HashLiteral { Keywords: true } keywords &&
                keywords.Entries.Length > 0 && keywords.Entries.All(entry => entry.Key is SymbolLiteral))
            {
                var shadowed = ShadowedKeywordEntries(keywords);
                keywordNames = keywords.Entries.Where((_, index) => shadowed?[index] != true)
                    .Select(entry => ((SymbolLiteral)entry.Key!).Name).ToArray();
                foreach (var argument in call.Arguments[..^1])
                    CompileExpression(argument);
                for (var i = 0; i < keywords.Entries.Length; i++)
                {
                    CompileExpression(keywords.Entries[i].Value);
                    if (shadowed?[i] == true)
                        Emit(new Instruction(Opcode.Pop), stackChange: -1);
                }
                argumentCount = call.Arguments.Length - 1 + keywordNames.Length;
            }
            else
                expanded = CompileCallArguments(call.Arguments);

            var compiledBlock = call.Block is { } plan
                ? new BytecodeBlock(new BytecodeCompiler(block: true, lambda: EnclosingLambda,
                    optimizeRootLambdaExits: optimizeRootLambdaExits, sourceContext: sourceContext).Compile(plan.Body, plan.LocalCount), plan.Parameters)
                : null;
            var simple = call is { SafeNavigation: false, Arguments.Length: 0, Block: null, AttributeWrite: false };
            EmitSend(new BytecodeCallSite(call.Offset, call.Name, expanded ? 1 : argumentCount,
                call.AllowsPrivate, call.VariableCall, compiledBlock, expanded, keywordNames, call.AttributeWrite,
                LiteralArrayExtremum: simple && call.Name is "min" or "max" && IsNativeNewArrayReceiver(call.Receiver),
                LiteralStringFreeze: simple && call.Name == "freeze" && call.Receiver is StringLiteral or EncodedStringLiteral));

            if (done >= 0)
                Patch(done);
        }

        private bool CompileCallArguments(Expression[] arguments)
        {
            if (arguments.Any(argument => argument is ArraySplat))
            {
                CompileArray(arguments, callArguments: true);
                return true;
            }

            foreach (var argument in arguments)
                CompileExpression(argument);
            return false;
        }

        // CRuby compile.c combines only a final newarray/simple-send pair.
        // duparray, concatarray, runtime splats and safe navigation do not match.
        private static bool IsNativeNewArrayReceiver(Expression? expression)
        {
            while (expression is Statements { Body.Length: > 0 } statements) expression = statements.Body[^1];
            if (expression is not ArrayExpression array) return false;
            if (array.Elements is [ArraySplat onlySplat])
            {
                var operand = onlySplat.Value;
                while (operand is Statements { Body.Length: > 0 } body) operand = body.Body[^1];
                // One splatarray after a literal LIST/ZLIST can disappear.
                // A nested sole SPLAT is not a LIST: it leaves a residual
                // splatarray even when its own child compiles to newarray.
                return operand is ArrayExpression inner && inner.Elements is not [ArraySplat] &&
                    IsNativeNewArrayReceiver(inner);
            }
            var elements = new List<Expression>();
            bool Flatten(ArrayExpression current)
            {
                foreach (var entry in current.Elements)
                    if (entry is ArraySplat splat)
                    {
                        if (splat.Value is not ArrayExpression { Elements.Length: > 0 } nested ||
                            nested.Elements is [ArraySplat] || !Flatten(nested)) return false;
                    }
                    else elements.Add(entry);
                return true;
            }
            if (!Flatten(array) || elements.Count > 256) return false;
            if (elements.Count == 0) return true;
            if (elements[^1] is HashLiteral { Keywords: true }) return false;
            var allStatic = true;
            var run = 0;
            foreach (var element in elements)
                if (NativeStaticArrayElement(element))
                {
                    if (++run >= 64) return false;
                }
                else { allStatic = false; run = 0; }
            return !allStatic;
        }

        private void EmitSend(BytecodeCallSite site)
        {
            var opcode = site is { ArgumentCount: 1, Block: null, Expanded: false, KeywordNames: null, AttributeWrite: false }
                ? GetBinaryOperator(site.Name) : Opcode.Send;
            Emit(new Instruction(opcode, calls.Count), stackChange: -site.ArgumentCount);
            calls.Add(site with { DiagnosticOffset = sourceContext?.CallOrigin(site.Offset) ?? site.Offset });
        }

        private void EmitLocal(Opcode code, LocalSlot slot)
        {
            Emit(new Instruction(code, slot.Index, slot.Depth), stackChange: code == Opcode.ReadLocal ? 1 : 0);
        }

        private void PushIntrinsic(IntrinsicValue value) =>
            Emit(new Instruction(Opcode.Intrinsic, (int)value), stackChange: 1);

        private int Emit(Instruction instruction, int stackChange = 0)
        {
            var index = instructions.Count;
            instructions.Add(instruction);
            depth += stackChange;
            maxDepth = Math.Max(maxDepth, depth);
            return index;
        }

        private void Patch(int jump) => instructions[jump] = instructions[jump] with { Operand = instructions.Count };
    }
}
