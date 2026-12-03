namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashMerge(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, bool copy)
    {
        var destination = (RubyHash)receiver.Reference!;
        if (copy)
            receiver = destination = destination.Copy();
        Exception InsertionError() => new RubyRaisedException(new RubyException(runtimeErrorClass,
            "can't add a new key into hash during iteration"), -1);
        Func<RubyValue, RubyValue, RubyValue, RubyValue>? conflict = block is null ? null :
            (key, oldValue, newValue) => block([key, oldValue, newValue]);
        foreach (var argument in arguments)
        {
            var value = argument;
            if (value.Reference is not RubyHash)
            {
                var name = value.GetClass(integerClass).Name;
                if (GetLookupClass(value).FindMethod("to_hash") is null)
                {
                    var display = value.Reference == nil ? "nil" : value.Reference == rubyTrue ? "true" :
                        value.Reference == rubyFalse ? "false" : name;
                    throw ClassTypeError(-1, $"no implicit conversion of {display} into Hash");
                }
                value = InvokeCoercionMessage(value, "to_hash", []);
                if (value.Reference is not RubyHash)
                    throw ClassTypeError(-1,
                        $"can't convert {name} to Hash ({name}#to_hash gives {value.GetClass(integerClass).Name})");
            }
            foreach (var (key, entryValue) in ((RubyHash)value.Reference!).CheckedEntries(InsertionError))
                destination.MergeEntry(key, entryValue, conflict, InsertionError);
        }
        return receiver;
    }
}
