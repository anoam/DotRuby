namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyHash? pendingEnumeratorKeywords;

    private RubyValue HashEach(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, string methodName, int projection = 2)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, methodName, []);
        Exception InsertionError() => new RubyRaisedException(new RubyException(runtimeErrorClass,
            "can't add a new key into hash during iteration"), -1);
        foreach (var (key, value) in ((RubyHash)receiver.Reference!).CheckedEntries(InsertionError))
            block([projection switch
            {
                0 => key,
                1 => value,
                _ => new RubyArray(arrayClass, [key, value])
            }]);
        return receiver;
    }

    private RubyValue MethodEnumeratorEach(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var enumerator = (RubyMethodEnumerator)receiver.Reference!;
        if (!arguments.IsEmpty)
            receiver = enumerator = enumerator.WithArguments(arguments);
        if (block is null)
            return receiver;
        // Native Enumerator dispatches the captured name at execution time and
        // can invoke a method made private after the enumerator was created.
        var keywords = enumerator.OriginalKeywords ? (RubyHash)enumerator.Arguments[^1].Reference! : null;
        var oldKeywordFlag = keywords?.IsKeywordArguments ?? false;
        var previousKeywords = pendingEnumeratorKeywords;
        try
        {
            pendingEnumeratorKeywords = keywords;
            keywords?.RestoreKeywordFlag(true);
            return enumerator.Receiver.SendMessage(this, enumerator.MethodName, enumerator.Arguments,
                new RubyCallContext(enumerator.Receiver, -1, AllowsPrivate: true), block);
        }
        finally
        {
            pendingEnumeratorKeywords = previousKeywords;
            keywords?.RestoreKeywordFlag(oldKeywordFlag);
        }
    }
}
