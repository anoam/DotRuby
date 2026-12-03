namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashSelect(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block, string method)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, method, []);
        var result = ((RubyHash)receiver.Reference!).CopyForReject(hashClass);
        result.DeleteIf((key, value) => !IsTruthy(block([key, value])),
            HashRejectInsertionError);
        return result;
    }

    private RubyValue HashSelectBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block, string method)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, method, []);
        var hash = (RubyHash)receiver.Reference!;
        var count = hash.Count;
        hash.DeleteIf((key, value) => !IsTruthy(block([key, value])),
            HashRejectInsertionError);
        return hash.Count == count ? nil : receiver;
    }
}
