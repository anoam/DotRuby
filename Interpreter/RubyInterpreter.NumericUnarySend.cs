using System.Runtime.CompilerServices;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    // MRI num_funcall0 keys rb_exec_recursive by the current native method
    // and receiver, even when two methods send the same message (abs/magnitude).
    private readonly List<(string MethodName, RubyValue Receiver)> numericUnarySends = [];

    private RubyValue InvokeNumericUnaryMethod(RubyValue receiver, string methodName, string callback, RubyBlock? block)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();
        foreach (var active in numericUnarySends)
        {
            if (active.MethodName != methodName || !NativeValueIdentity(active.Receiver, receiver))
                continue;

            var description = NumericRecursionOperand(receiver, block);
            var message = callback == "-@" ? InspectDiagnostic("-", description) :
                InspectDiagnostic("", description, "." + callback);
            throw NumericRecursionError(message, callback, block);
        }

        numericUnarySends.Add((methodName, receiver));
        try { return InvokeRangeMethod(receiver, callback, [], null, null, null, null, initializeArityError: true); }
        catch (RubyRaisedException raised) when (raised.Error is RubyNameError { RetainedMessage: null } error &&
            error.Class == noMethodErrorClass && error.Name == callback &&
            (ReferenceEquals(error.Receiver, receiver.Reference) ||
             (receiver.IsSmallInteger && error.Receiver is RubyInteger integer && integer.Value == receiver.SmallInteger)))
        {
            var encoding = System.Text.Ascii.IsValid(error.Message) ? usAsciiEncoding : utf8Encoding;
            error.RetainedMessage = new RubyString(stringClass, encoding, error.Message);
            throw;
        }
        finally { numericUnarySends.RemoveAt(numericUnarySends.Count - 1); }
    }

    private RubyString NumericRecursionOperand(RubyValue value, RubyBlock? block)
    {
        // MRI's PRIsVALUE reads a Symbol's name without sending to_s.
        var description = value.Reference is RubySymbol symbol
            ? SymbolNameString(symbol) : ObjectAsString(value, initializeArityError: true);
        if (description.Bytes.Contains((byte)0))
            throw CreateBinaryMessageError(argumentErrorClass, "string contains null byte", block);
        return description;
    }

    private RubyValue NumericNonzero(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        var result = InvokeNumericUnaryMethod(receiver, "nonzero?", "zero?", block);
        return IsTruthy(result) ? nil : receiver;
    }
}
