using System.Numerics;

namespace DotRuby.Interpreter;

public sealed class RubyInteger : RubyObject
{
    internal RubyInteger(RubyClass rubyClass, BigInteger value) : base(rubyClass)
    {
        Value = value;
    }

    public BigInteger Value { get; }

    internal static int ValueHash(RubyValue value)
    {
        // Integer.sqrt can leave a heap Integer inside the tagged range.
        if (value.IsSmallInteger)
        {
            var number = value.SmallInteger;
            return HashCode.Combine(true, unchecked((uint)number), (int)(number >> 32));
        }

        return HashCode.Combine(false, value.Integer);
    }

    internal static RubyValue AbsoluteValue(RubyClass integerClass, RubyValue receiver)
    {
        if (receiver.IsSmallInteger)
            return RubyValue.FromInteger(Math.Abs(receiver.SmallInteger), integerClass);
        var value = receiver.Integer;
        return value.Sign < 0 ? RubyValue.FromInteger(-value, integerClass) : receiver;
    }

    internal static RubyValue Add(RubyClass integerClass, RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var right = GetOperand("+", arguments);
        // Two signed 63-bit operands can be added exactly in a signed 64-bit word.
        return receiver.IsSmallInteger && right.IsSmallInteger
            ? RubyValue.FromInteger(receiver.SmallInteger + right.SmallInteger, integerClass)
            : RubyValue.FromInteger(receiver.Integer + right.Integer, integerClass);
    }

    internal static RubyValue Subtract(RubyClass integerClass, RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var right = GetOperand("-", arguments);
        return receiver.IsSmallInteger && right.IsSmallInteger
            ? RubyValue.FromInteger(receiver.SmallInteger - right.SmallInteger, integerClass)
            : RubyValue.FromInteger(receiver.Integer - right.Integer, integerClass);
    }

    internal static int Compare(RubyValue left, RubyValue right) =>
        left.IsSmallInteger && right.IsSmallInteger
            ? left.SmallInteger.CompareTo(right.SmallInteger)
            : left.Integer.CompareTo(right.Integer);

    internal static RubyValue GetOperand(string operation, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1 || !arguments[0].IsInteger)
            throw new RubyExecutionException($"Integer#{operation} expects one Integer argument.");

        return arguments[0];
    }
}
