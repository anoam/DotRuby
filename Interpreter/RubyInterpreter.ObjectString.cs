using System.Numerics;
using System.Runtime.CompilerServices;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly ConditionalWeakTable<RubyObject, StrongBox<ulong>> displayIdentities = new();
    private ulong nextDisplayIdentity;

    private RubyValue ObjectToString(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        arguments.IsEmpty ? AnyObjectString(receiver) : throw ArgumentError(arguments.Length, "0");

    private RubyString ObjectAsString(RubyValue value, bool initializeArityError = false)
    {
        if (value.Reference is RubyString text)
            return text;
        var converted = InvokeRangeMethod(value, "to_s", [], null, null, null, null, initializeArityError);
        return converted.Reference as RubyString ?? AnyObjectString(value);
    }

    private RubyString AnyObjectString(RubyValue value, string suffix = ">")
    {
        var name = value.GetClass(integerClass).Name;
        var encoding = System.Text.Ascii.IsValid(name) ? binaryEncoding : utf8Encoding;
        return new RubyString(stringClass, encoding, $"#<{name}:0x{DisplayIdentity(value):x16}{suffix}");
    }

    private ulong DisplayIdentity(RubyValue value)
    {
        // MRI prints the tagged VALUE for immediates, including common floats.
        if (value.IsSmallInteger)
            return ((ulong)value.SmallInteger << 1) | 1;
        var obj = value.Reference!;
        if (obj == nil) return 4;
        if (obj == rubyTrue) return 0x14;
        if (obj == rubyFalse) return 0;
        if (obj is RubyFloat number)
        {
            var raw = BitConverter.DoubleToUInt64Bits(number.Value);
            if (IsNativeFlonum(raw))
                return raw == 0 ? 0x8000000000000002UL : (BitOperations.RotateLeft(raw, 3) & ~1UL) | 2;
        }
        // Managed objects can move. A weakly held display ID keeps the
        // spelling stable for the lifetime of the object.
        return displayIdentities.GetValue(obj, key =>
        {
            var id = ++nextDisplayIdentity;
            return new(key is RubySymbol { IsStatic: true } ? (id << 8) | 0x0c : id << 4);
        }).Value;
    }
}
