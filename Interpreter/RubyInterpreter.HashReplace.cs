namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashReplace(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw FixedArgumentError(arguments.Length, 1, block);
        var hash = (RubyHash)receiver.Reference!;
        CheckHashMutable(hash, block);
        var value = arguments[0];
        if (ReferenceEquals(hash, value.Reference))
            return receiver;
        if (hash.IsCheckedIterationActive)
            throw new RubyRaisedException(new RubyException(runtimeErrorClass,
                "can't replace hash during iteration"), -1);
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
        hash.ReplaceEntriesAndDefaultsFrom((RubyHash)value.Reference!);
        return receiver;
    }
}
