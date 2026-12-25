namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly Dictionary<RubyClass, (RubyMethod Add, RubyMethod Subtract)> basicComplexComponentOperators = [];

    private void RememberComplexComponentOperators()
    {
        foreach (var type in new[] { integerClass, floatClass, rationalClass, complexClass })
            basicComplexComponentOperators[type] = (type.FindOwnMethod("+")!, type.FindOwnMethod("-")!);
    }

    private RubyMethod ComplexArithmetic(bool subtract) =>
        new(false, (receiver, arguments, block) => OffsetComplex((RubyComplex)receiver.Reference!,
            BinaryNumericOperand(arguments, block), subtract, block)) { Arity = 1 };

    private RubyValue OffsetComplex(RubyComplex left, RubyValue other, bool subtract, RubyBlock? block)
    {
        if (other.Reference is RubyComplex right)
        {
            var real = OffsetComplexComponent(left.Real, right.Real, subtract);
            var imaginary = OffsetComplexComponent(left.Imaginary, right.Imaginary, subtract);
            return CanonicalizeComplexResult(left, real, imaginary);
        }
        if (IsRealForComplex(other))
        {
            var real = OffsetComplexComponent(left.Real, other, subtract);
            return CanonicalizeComplexResult(left, real, left.Imaginary);
        }
        return CoerceBinaryArithmetic(left, other, subtract ? "-" : "+", block);
    }

    private RubyValue ComplexCoerce(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        if (other.Reference is RubyComplex)
            return new RubyArray(arrayClass, [other, receiver]);
        var value = (RubyComplex)receiver.Reference!;
        if (IsRealForComplex(other))
        {
            var promoted = new RubyComplex(value.Class, other, RubyValue.FromInteger(0, integerClass), value.LookupClass);
            return new RubyArray(arrayClass, [promoted, receiver]);
        }
        var message = InspectDiagnostic("", ObjectAsString(other.GetClass(integerClass)), " can't be coerced into ");
        AppendBufferString(message, ObjectAsString(value.Class));
        throw new RubyRaisedException(CreateException(typeErrorClass, [message], block), -1);
    }

    private RubyValue OffsetComplexComponent(RubyValue left, RubyValue right, bool subtract)
    {
        var operation = subtract ? "-" : "+";
        var leftIsAdditiveZero = !subtract && left.IsSmallInteger && left.SmallInteger == 0;
        var rightIsZero = right.IsSmallInteger && right.SmallInteger == 0;
        var type = left.Reference is RubyComplex ? complexClass : left.GetClass(integerClass);
        if ((leftIsAdditiveZero || rightIsZero) && (subtract || IsBuiltInReal(left)) &&
            basicComplexComponentOperators.TryGetValue(type, out var basic) &&
            GetLookupClass(left).FindMethod(operation) is { } current &&
            current.Method.HasSameImplementation(subtract ? basic.Subtract : basic.Add))
            return leftIsAdditiveZero ? right : left;

        return InvokeRangeMethod(left, operation, [right], null, null, null, null, initializeArityError: true);
    }

    private RubyComplex CanonicalizeComplexResult(RubyComplex source, RubyValue real, RubyValue imaginary)
    {
        var lookupClass = source.LookupClass;
        // f_complex_new2 first absorbs a Complex-valued real result.
        if (real.Reference is RubyComplex complex)
        {
            real = complex.Real;
            imaginary = OffsetComplexComponent(complex.Imaginary, imaginary, subtract: false);
        }
        if (imaginary.Reference is RubyComplex imaginaryResult)
        {
            var nestedReal = real.Reference as RubyComplex;
            var realImaginary = nestedReal?.Imaginary ?? RubyValue.FromInteger(0, integerClass);
            // The pinned native build computes the new imaginary part first.
            imaginary = OffsetComplexComponent(realImaginary, imaginaryResult.Real, subtract: false);
            real = OffsetComplexComponent(nestedReal?.Real ?? real, imaginaryResult.Imaginary, subtract: true);
        }
        else if (real.Reference is RubyComplex realResult)
        {
            real = realResult.Real;
            imaginary = OffsetComplexComponent(realResult.Imaginary, imaginary, subtract: false);
        }
        return new RubyComplex(source.Class, real, imaginary, lookupClass);
    }
}
