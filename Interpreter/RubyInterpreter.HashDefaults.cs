using System.Runtime.CompilerServices;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private int hashDefaultDepth;
    private readonly ConditionalWeakTable<RubyBlock, RubyProc> capturedHashProcs = new();

    private RubyValue InitializeHash(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var hash = (RubyHash)receiver.Reference!;
        CheckHashMutable(hash, block);
        if (arguments.Length > (block is null ? 1 : 0))
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected {(block is null ? "0..1" : "0")})", block);
        if (block is not null)
            hash.SetProcDefault(capturedHashProcs.GetValue(block, value => new RubyProc(procClass, value)));
        else
            // CRuby 3.3.14 retains a stale proc-mode flag here and can crash.
            // Managed storage always resets the complete default mode safely.
            hash.SetScalarDefault(arguments.IsEmpty ? nil : arguments[0]);
        return receiver;
    }

    private RubyValue HashDefault(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var hash = (RubyHash)receiver.Reference!;
        if (hash.DefaultProc.Reference is RubyProc proc)
        {
            if (arguments.IsEmpty)
                return nil;
            if (hashDefaultDepth >= MaximumCoercionDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack())
                throw SystemStackError();
            hashDefaultDepth++;
            try { return InvokeProc(proc, [receiver, arguments[0]]); }
            finally { hashDefaultDepth--; }
        }
        return hash.DefaultValue.IsUnset ? nil : hash.DefaultValue;
    }

    private RubyValue HashDefaultProc(RubyValue receiver)
    {
        var value = ((RubyHash)receiver.Reference!).DefaultProc;
        return value.IsUnset ? nil : value;
    }

    private RubyValue SetHashDefaultProc(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw FixedArgumentError(arguments.Length, 1, block);
        var value = arguments[0];
        var hash = (RubyHash)receiver.Reference!;
        CheckHashMutable(hash, block);
        if (value.Reference == nil)
        {
            hash.SetScalarDefault(nil);
            return nil;
        }
        {
            var name = value.GetClass(integerClass).Name;
            var conversion = GetLookupClass(value).FindMethod("to_proc");
            var converted = conversion is { } method ? method.Invoke(value, []) : nil;
            if (converted.Reference != nil && converted.Reference is not RubyProc)
                throw ClassTypeError(-1, $"can't convert {name} to Proc ({name}#to_proc gives {converted.GetClass(integerClass).Name})");
            if (converted.Reference is not RubyProc)
                throw ClassTypeError(-1, $"wrong default_proc type {name} (expected Proc)");
            value = converted;
        }
        var proc = (RubyProc)value.Reference!;
        if (proc.IsLambda && proc.Parameters.Length != 2)
            throw ClassTypeError(-1, $"default_proc takes two arguments (2 for {proc.Parameters.Length})");
        hash.SetProcDefault(value);
        return value;
    }
}
