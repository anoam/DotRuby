namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashReject(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "reject", []);
        var result = ((RubyHash)receiver.Reference!).CopyForReject(hashClass);
        result.DeleteIf((key, value) => IsTruthy(block([key, value])),
            HashRejectInsertionError);
        return result;
    }

    private RubyValue HashRejectBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "reject!", []);
        var hash = (RubyHash)receiver.Reference!;
        var count = hash.Count;
        hash.DeleteIf((key, value) => IsTruthy(block([key, value])),
            HashRejectInsertionError);
        return hash.Count == count ? nil : receiver;
    }

    private RubyRaisedException HashInsertionError(RubyBlock? block) =>
        CreateBinaryMessageError(runtimeErrorClass, "can't add a new key into hash during iteration", block);

    private Exception HashRejectInsertionError() => new RubyRaisedException(
        new RubyException(runtimeErrorClass, "can't add a new key into hash during iteration"), -1);
}
