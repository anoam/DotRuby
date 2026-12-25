namespace DotRuby.Interpreter;

internal sealed class RubyComplex : RubyObject
{
    internal RubyComplex(RubyClass type, RubyValue real, RubyValue imaginary, RubyClass? lookupClass = null)
        : base(type, lookupClass)
    {
        Real = real;
        Imaginary = imaginary;
        IsExplicitlyFrozen = true;
    }

    internal RubyValue Real { get; }
    internal RubyValue Imaginary { get; }
}

public sealed partial class RubyInterpreter
{
    private void InitializeComplex(RubyModule kernel, RubyClass kernelSingleton)
    {
        var factory = new RubyMethod(true, KernelComplex, preserveKeywords: true) { Arity = -1 };
        kernel.DefineMethod("Complex", factory);
        kernelSingleton.DefineMethod("Complex", factory.WithVisibility(RubyMethodVisibility.Public));

        var singleton = GetSingletonClass(complexClass, offset: -1);
        singleton.UndefineMethod("new");
        singleton.UndefineMethod("allocate");
        var rectangularFactory = new RubyMethod(false, ComplexRectangular) { Arity = -1 };
        singleton.DefineMethod("rect", rectangularFactory);
        singleton.DefineMethod("rectangular", rectangularFactory);

        // CRuby undefines Comparable ordering and the real-only Numeric operations.
        foreach (var name in new[] { "<", "<=", ">", ">=", "between?", "clamp", "%", "div", "divmod", "floor",
            "ceil", "modulo", "remainder", "round", "step", "truncate", "i", "positive?", "negative?" })
            complexClass.UndefineMethod(name);

        complexClass.DefineMethod("real?", Reader(_ => rubyFalse));
        complexClass.DefineMethod("real", Reader(z => z.Real));
        var imaginary = Reader(z => z.Imaginary);
        complexClass.DefineMethod("imag", imaginary);
        complexClass.DefineMethod("imaginary", imaginary);
        var rectangular = Reader(z => new RubyArray(arrayClass, [z.Real, z.Imaginary]));
        complexClass.DefineMethod("rect", rectangular);
        complexClass.DefineMethod("rectangular", rectangular);
        complexClass.DefineMethod("==", new RubyMethod(false, ComplexEquals) { Arity = 1 });
        complexClass.DefineMethod("eql?", new RubyMethod(false, ComplexEql) { Arity = 1 });
        complexClass.DefineMethod("+", ComplexArithmetic(subtract: false));
        complexClass.DefineMethod("-", ComplexArithmetic(subtract: true));
        complexClass.DefineMethod("coerce", new RubyMethod(false, ComplexCoerce) { Arity = 1 });
        complexClass.DefineMethod("to_i", ComplexConversion("to_i", "Integer"));
        complexClass.DefineMethod("to_f", ComplexConversion("to_f", "Float"));
        complexClass.DefineMethod("to_r", ComplexConversion("to_r", "Rational"));
        complexClass.DefineMethod("to_c", Reader(z => z));
        complexClass.DefineMethod("to_s", new RubyMethod(false, ComplexToString) { Arity = 0 });

        RubyMethod Reader(Func<RubyComplex, RubyValue> read) =>
            new(false, (receiver, arguments, block) => arguments.IsEmpty
                ? read((RubyComplex)receiver.Reference!)
                : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 };
    }

    private RubyValue KernelComplex(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        RubyHash? keywords = null;
        if (!arguments.IsEmpty && arguments[^1].Reference is RubyHash { IsKeywordArguments: true } options)
        {
            keywords = options;
            arguments = arguments[..^1];
        }
        CheckComplexArity(arguments.Length, block);
        var raise = keywords is null || NumericConversionRaises(keywords, block);
        var real = arguments[0];
        if (real.Reference == nil || (arguments.Length == 2 && arguments[1].Reference == nil))
        {
            if (!raise) return nil;
            throw CreateBinaryMessageError(typeErrorClass, "can't convert nil into Complex", block);
        }
        if (arguments.Length == 1)
        {
            if (real.Reference is RubyComplex existing)
            {
                if (existing.LookupClass == complexClass || !IsComplexExactZero(existing.Imaginary))
                    return existing;
                return new RubyComplex(complexClass, existing.Real, RubyValue.FromInteger(0, integerClass));
            }
            if (!IsBuiltInReal(real))
            {
                if (!raise) return nil;
                throw MissingConversion(real, "Complex", block, implicitConversion: false);
            }
        }
        else if (!raise && !IsBuiltInReal(arguments[1]))
            return nil;

        return BuildRectangularComplex(complexClass, arguments, block);
    }

    private RubyValue ComplexRectangular(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        CheckComplexArity(arguments.Length, block);
        return BuildRectangularComplex((RubyClass)receiver.Reference!, arguments, block);
    }

    private void CheckComplexArity(int count, RubyBlock? block)
    {
        if (count is < 1 or > 2)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {count}, expected 1..2)", block);
    }

    private RubyComplex BuildRectangularComplex(RubyClass type, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var real = arguments[0];
        var imaginary = arguments.Length == 2 ? arguments[1] : RubyValue.FromInteger(0, integerClass);
        if (!IsBuiltInReal(real) || !IsBuiltInReal(imaginary))
            throw CreateBinaryMessageError(typeErrorClass, "not a real", block);
        return new RubyComplex(type, real, imaginary);
    }

    private static bool IsBuiltInReal(RubyValue value) => value.IsInteger || value.Reference is RubyFloat or RubyRational;

    private bool IsComplexExactZero(RubyValue value)
    {
        var integer = value.Reference is RubyRational ratio ? ratio.Numerator : value;
        if (integer.IsInteger)
            return integer.IsSmallInteger && integer.SmallInteger == 0;
        return value.Reference is not RubyFloat && NativeEqual(value, RubyValue.FromInteger(0, integerClass));
    }
}
