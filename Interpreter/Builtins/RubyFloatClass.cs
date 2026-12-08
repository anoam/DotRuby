using System.Globalization;

namespace DotRuby.Interpreter;

internal sealed class RubyFloatClass : RubyClass
{
    internal RubyFloatClass(RubyClass rubyClass, RubyClass numericClass, RubyStringClass stringClass,
        RubyObject rubyTrue, RubyObject rubyFalse) : base("Float", rubyClass, numericClass) { }

    internal void InitializeArithmeticMethods(RubyStringClass stringClass,
        RubyObject rubyTrue, RubyObject rubyFalse, Func<int, string, RubyRaisedException> argumentError,
        Func<RubyValue, RubyValue, RubyValue> coerceDivision)
    {
        var display = new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? stringClass.CreateAsciiString([], Format(((RubyFloat)receiver.Reference!).Value)) :
            throw argumentError(arguments.Length, "0")) { Arity = 0 };
        DefineMethod("to_s", display);
        DefineMethod("inspect", display);
        DefineMethod("-@", new RubyMethod(false, (receiver, arguments) => arguments.IsEmpty
            ? new RubyFloat(this, -((RubyFloat)receiver.Reference!).Value) : throw argumentError(arguments.Length, "0")));
        DefineMethod("/", new RubyMethod(false, (receiver, arguments) =>
        {
            if (arguments.Length != 1)
                throw argumentError(arguments.Length, "1");
            var floating = arguments[0].Reference as RubyFloat;
            if (floating is null && !arguments[0].IsInteger)
                return coerceDivision(receiver, arguments[0]);
            var divisor = floating?.Value ?? RubyFloat.FromInteger(arguments[0].Integer);
            return new RubyFloat(this, ((RubyFloat)receiver.Reference!).Value / divisor);
        }));
    }

    internal static string Format(double value)
    {
        if (double.IsNaN(value)) return "NaN";
        if (double.IsPositiveInfinity(value)) return "Infinity";
        if (double.IsNegativeInfinity(value)) return "-Infinity";
        if (value == 0.0) return BitConverter.DoubleToInt64Bits(value) < 0 ? "-0.0" : "0.0";

        var text = value.ToString("R", CultureInfo.InvariantCulture);
        var exponent = text.IndexOfAny(['E', 'e']);
        if (exponent < 0 && Math.Abs(value) >= 1.0e15 && !text.Contains('.'))
            return ScientificFromFixed(text);
        if (exponent >= 0)
        {
            var mantissa = text[..exponent];
            if (!mantissa.Contains('.')) mantissa += ".0";
            var power = text[(exponent + 1)..];
            if (power[0] != '+' && power[0] != '-') power = "+" + power;
            return mantissa + "e" + power;
        }
        return text.Contains('.') ? text : text + ".0";
    }

    private static string ScientificFromFixed(string text)
    {
        var negative = text[0] == '-';
        var unsigned = negative ? text[1..] : text;
        var point = unsigned.IndexOf('.');
        var whole = point < 0 ? unsigned : unsigned[..point];
        var fraction = point < 0 ? "" : unsigned[(point + 1)..];
        var digits = (whole + fraction).TrimEnd('0');
        var first = digits.IndexOfAny("123456789".ToCharArray());
        var power = whole.Length - first - 1;
        var mantissa = digits[first].ToString() + (digits.Length == first + 1 ? ".0" : "." + digits[(first + 1)..]);
        return (negative ? "-" : "") + mantissa + "e+" + power;
    }
}
