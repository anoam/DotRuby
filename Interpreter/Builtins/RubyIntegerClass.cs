using System.Globalization;
using System.Numerics;
using DotRuby.Core;

namespace DotRuby.Interpreter;

internal sealed class RubyIntegerClass : RubyClass
{
    internal RubyIntegerClass(RubyClass rubyClass, RubyClass numericClass, RubyStringClass stringClass,
        RubyObject rubyTrue, RubyObject rubyFalse) : base("Integer", rubyClass, numericClass)
    {
        DefineMethod("times", new RubyMethod(false, Times));
        DefineMethod("+", new RubyMethod(false, (receiver, arguments) => RubyInteger.Add(this, receiver, arguments)));
        DefineMethod("-", new RubyMethod(false, (receiver, arguments) => RubyInteger.Subtract(this, receiver, arguments)));
        DefineComparison("<", result => result < 0);
        DefineComparison("<=", result => result <= 0);
        DefineComparison(">", result => result > 0);
        DefineComparison(">=", result => result >= 0);
        DefineMethod("to_s", new RubyMethod(false, (receiver, arguments) =>
            stringClass.CreateAsciiString(arguments, receiver.IsSmallInteger
                ? receiver.SmallInteger.ToString(CultureInfo.InvariantCulture)
                : receiver.Integer.ToString(CultureInfo.InvariantCulture))));

        RubyObject Boolean(bool value) => value ? rubyTrue : rubyFalse;

        void DefineComparison(string name, Func<int, bool> compare) =>
            DefineMethod(name, new RubyMethod(false, (receiver, arguments) =>
                Boolean(compare(RubyInteger.Compare(receiver, RubyInteger.GetOperand(name, arguments))))));
    }

    internal void InitializeArithmeticMethods(RubyFloatClass floatClass, RubyObject rubyTrue, RubyObject rubyFalse,
        Func<int, string, RubyRaisedException> argumentError,
        Func<string, RubyRaisedException> typeError, Func<RubyRaisedException> zeroDivisionError,
        Func<string, RubyRaisedException> rangeError, Func<RubyValue, RubyValue, RubyValue> coerceDivision,
        Func<RubyValue, RubyValue, RubyValue> coerceBitwise)
    {
        DefineMethod("-@", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? RubyValue.FromInteger(-receiver.Integer, this) : throw argumentError(arguments.Length, "0")));
        DefineMethod("~", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? RubyValue.FromInteger(~receiver.Integer, this) : throw argumentError(arguments.Length, "0")));
        DefineMethod("&", new RubyMethod(false, (receiver, arguments) =>
        {
            if (arguments.Length != 1)
                throw argumentError(arguments.Length, "1");
            if (!arguments[0].IsInteger)
                return coerceBitwise(receiver, arguments[0]);

            if (receiver.IsSmallInteger && arguments[0].IsSmallInteger)
                return RubyValue.FromInteger(receiver.SmallInteger & arguments[0].SmallInteger, this);
            return RubyValue.FromInteger(receiver.Integer & arguments[0].Integer, this);
        }));
        DefineParity("even?", even: true);
        DefineParity("odd?", even: false);

        void DefineParity(string name, bool even) =>
            DefineMethod(name, new RubyMethod(false, (receiver, arguments) =>
            {
                if (!arguments.IsEmpty)
                    throw argumentError(arguments.Length, "0");

                var isEven = receiver.IsSmallInteger ? (receiver.SmallInteger & 1) == 0 : receiver.Integer.IsEven;
                return isEven == even ? rubyTrue : rubyFalse;
            }));

        DefineMethod("**", new RubyMethod(false, (receiver, arguments) =>
        {
            if (arguments.Length != 1)
                throw argumentError(arguments.Length, "1");
            if (!arguments[0].IsInteger)
                throw CannotCoerce(arguments[0]);

            var exponent = arguments[0].Integer;
            if (exponent.Sign < 0)
                throw rangeError("negative exponent requires Rational support");
            if (exponent.IsZero)
                return RubyValue.FromInteger(1, this);
            if (exponent.IsOne)
                return receiver;

            var value = receiver.Integer;
            if (value >= -1 && value <= 1)
                return value.Sign < 0 && exponent.IsEven ? RubyValue.FromInteger(1, this) : receiver;
            if (exponent > int.MaxValue)
                throw rangeError("exponent is too large");

            return RubyValue.FromInteger(BigInteger.Pow(value, (int)exponent), this);
        }));

        DefineMethod("pow", new RubyMethod(false, (receiver, arguments) =>
        {
            if (arguments.Length != 2)
                throw argumentError(arguments.Length, "2");
            if (!arguments[0].IsInteger)
                throw typeError("Integer#pow() 2nd argument not allowed unless a 1st argument is integer");

            var exponent = arguments[0].Integer;
            if (exponent.Sign < 0)
                throw rangeError("Integer#pow() 1st argument cannot be negative when 2nd argument specified");
            if (!arguments[1].IsInteger)
                throw typeError("Integer#pow() 2nd argument not allowed unless all arguments are integers");

            var modulus = arguments[1].Integer;
            if (modulus.IsZero)
                throw zeroDivisionError();

            var remainder = BigInteger.ModPow(receiver.Integer, exponent, BigInteger.Abs(modulus));
            if (!remainder.IsZero && remainder.Sign != modulus.Sign)
                remainder += modulus;
            return RubyValue.FromInteger(remainder, this);
        }));

        DefineMethod("/", new RubyMethod(false, (receiver, arguments) => Divide(receiver, arguments, modulo: false)));
        DefineMethod("%", new RubyMethod(false, (receiver, arguments) => Divide(receiver, arguments, modulo: true)));

        RubyRaisedException CannotCoerce(RubyValue operand) =>
            typeError($"{operand.GetClass(this).Name} can't be coerced into Integer");

        RubyValue Divide(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool modulo)
        {
            if (arguments.Length != 1)
                throw argumentError(arguments.Length, "1");
            if (arguments[0].Reference is RubyFloat floating && !modulo)
                return new RubyFloat(floatClass, RubyFloat.FromInteger(receiver.Integer) / floating.Value);
            if (!arguments[0].IsInteger)
                return modulo ? throw CannotCoerce(arguments[0]) : coerceDivision(receiver, arguments[0]);

            var divisor = arguments[0].Integer;
            if (divisor.IsZero)
                throw zeroDivisionError();

            var (quotient, remainder) = IntegerMath.DivMod(receiver.Integer, divisor);
            return RubyValue.FromInteger(modulo ? remainder : quotient, this);
        }
    }

    private RubyValue Times(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var yield = RubyMethod.RequireBlock("times", arguments, block);
        if (receiver.IsSmallInteger)
        {
            var count = receiver.SmallInteger;
            for (var index = 0L; index < count; index++)
                yield([RubyValue.FromInteger(index, this)]);
        }
        else
        {
            var count = receiver.Integer;
            for (var index = BigInteger.Zero; index < count; index++)
                yield([RubyValue.FromInteger(index, this)]);
        }

        return receiver;
    }
}
