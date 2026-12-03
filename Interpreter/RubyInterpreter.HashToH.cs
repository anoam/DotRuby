namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashToH(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        var source = (RubyHash)receiver.Reference!;
        if (block is null)
        {
            if (source.Class == hashClass)
                return receiver;
            var copy = source.CopyForReject(hashClass);
            copy.CopyDefaultsFrom(source);
            return copy;
        }

        var result = RubyHash.CreateWithSize(hashClass, StringHashKeysEqual, source.Count);
        Exception InsertionError() => new RubyRaisedException(new RubyException(runtimeErrorClass,
            "can't add a new key into hash during iteration"), -1);
        foreach (var (key, value) in source.CheckedEntries(InsertionError))
        {
            var element = block([key, value]);
            var pair = OptionalArrayReplacement(element);
            if (pair is null)
                throw ClassTypeError(-1, $"wrong element type {(
                    element.Reference == nil ? "nil" : element.Reference == rubyFalse ? "false" :
                    element.Reference == rubyTrue ? "true" : element.GetClass(integerClass).Name)} (expected array)");
            if (pair.Count != 2)
                throw ArgumentError($"element has wrong array length (expected 2, was {pair.Count})");
            result.Set(pair[0], pair[1]);
        }
        return result;
    }
}
