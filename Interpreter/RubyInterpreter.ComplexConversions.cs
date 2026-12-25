using System.Runtime.CompilerServices;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyMethod ComplexConversion(string method, string target) =>
        new(false, (receiver, arguments, block) =>
        {
            if (!arguments.IsEmpty)
                throw ZeroArgumentError(arguments.Length, block);
            var value = (RubyComplex)receiver.Reference!;
            if (!IsComplexExactZero(value.Imaginary))
            {
                var text = ObjectAsString(receiver, initializeArityError: true);
                // PRIsVALUE needs a C string even when the remaining bytes are binary.
                if (text.Bytes.Contains((byte)0))
                    throw CreateBinaryMessageError(argumentErrorClass, "string contains null byte", block);
                var message = InspectDiagnostic("can't convert ", text, $" into {target}");
                throw new RubyRaisedException(CreateException(rangeErrorClass, [message], block), -1);
            }
            if (value.Real.Reference is RubyString)
            {
                if (method == "to_i") return StringToInteger(value.Real, []);
                if (method == "to_f") return StringToFloat(value.Real, []);
            }
            return InvokeRangeMethod(value.Real, method, [], null, null, null, null, initializeArityError: true);
        }) { Arity = 0 };

    private RubyValue ComplexToString(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();

        var value = (RubyComplex)receiver.Reference!;
        var negative = ComplexComponentSignBit(value.Imaginary);
        // f_format appends directly to the String returned for the real component.
        var body = ComplexComponentString(value.Real, block);
        if (body.IsFrozen)
            throw FrozenWriteError(body, block, -1);
        AppendBytes(body, negative ? "-"u8 : "+"u8, body.Encoding);

        var imaginary = ComplexComponentString(ComplexAbsoluteComponent(value.Imaginary), block);
        if (body.IsFrozen)
            throw FrozenWriteError(body, block, -1);
        AppendBufferString(body, imaginary);
        var bytes = body.Bytes;
        var endsInDigit = !bytes.IsEmpty && bytes[^1] is >= (byte)'0' and <= (byte)'9';
        AppendBytes(body, endsInDigit ? "i"u8 : "*i"u8, body.Encoding);
        return body;
    }

    private bool ComplexComponentSignBit(RubyValue value) => value switch
    {
        { IsInteger: true } => value.Integer.Sign < 0,
        { Reference: RubyFloat number } => !double.IsNaN(number.Value) && double.IsNegative(number.Value),
        { Reference: RubyRational ratio } => ratio.Sign < 0,
        _ => NumericIsNegative(value)
    };

    private RubyValue ComplexAbsoluteComponent(RubyValue value) => value switch
    {
        { IsInteger: true } => RubyInteger.AbsoluteValue(integerClass, value),
        { Reference: RubyFloat } => FloatAbsoluteValue(value),
        { Reference: RubyRational ratio } => AbsoluteRational(ratio),
        _ => InvokeRangeMethod(value, "abs", [], null, null, null, null, initializeArityError: true)
    };

    // rb_String tries a checked to_str before the explicit to_s conversion.
    private RubyString ComplexComponentString(RubyValue value, RubyBlock? block)
    {
        var converted = CheckConversion(value, stringClass, "to_str", static result => result.Reference is RubyString, block);
        if (converted.Reference is RubyString text) return text;
        converted = RequiredConversion(value, "String", "to_s", block, implicitConversion: false);
        return converted.Reference as RubyString ?? throw ConversionMismatch(value, "String", "to_s", converted, block);
    }
}
