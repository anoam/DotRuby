namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableTally(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block)
    {
        if (arguments.Length > 1) throw ArgumentError(arguments.Length, "0..1");
        var result = arguments.IsEmpty
            ? new RubyHash(hashClass, StringHashKeysEqual)
            : MandatoryTallyHash(arguments[0]);
        if (!arguments.IsEmpty)
            CheckHashMutable(result);
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            RubyValue entry = values.Length switch
            {
                0 => nil,
                1 => values[0],
                _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
            };
            result.UpdateDirectEntry(entry, (existing, count) =>
            {
                if (!existing) return RubyValue.FromInteger(1, integerClass);
                // CRuby 3.3.14's tally_up checks T_BIGNUM at FIXNUM_MAX,
                // Its unsigned VALUE comparison also excludes negative Fixnums.
                if (!count.IsInteger || count.IsSmallInteger &&
                    (count.SmallInteger < 0 || count.SmallInteger == (1L << 62) - 1))
                {
                    var name = count.Reference == nil ? "nil" : count.Reference == rubyTrue ? "true" :
                        count.Reference == rubyFalse ? "false" : count.GetClass(integerClass).Name;
                    throw ClassTypeError(-1,
                        $"wrong argument type {name} (expected Integer)");
                }
                return RubyValue.FromInteger(count.Integer + 1, integerClass);
            }, HashRepresentationChangedDuringIteration);
            return nil;
        });
        return result;
    }

    private const string HashRepresentationChangedMessage = "hash representation was changed during iteration";

    private RubyRaisedException HashRepresentationChangedDuringIteration() =>
        new(new RubyException(runtimeErrorClass, HashRepresentationChangedMessage), -1);

    private RubyHash MandatoryTallyHash(RubyValue value)
    {
        if (value.Reference is RubyHash hash) return hash;
        var converted = CheckNativeProtocol(value, "to_hash", []);
        var name = value.GetClass(integerClass).Name;
        if (converted.IsUnset)
        {
            var display = value.Reference == nil ? "nil" : value.Reference == rubyTrue ? "true" :
                value.Reference == rubyFalse ? "false" : name;
            throw ClassTypeError(-1, $"no implicit conversion of {display} into Hash");
        }
        if (converted.Reference is not RubyHash result)
            throw ClassTypeError(-1,
                $"can't convert {name} to Hash ({name}#to_hash gives {converted.GetClass(integerClass).Name})");
        return result;
    }

    private void CheckHashMutable(RubyHash hash)
    {
        if (!hash.IsFrozen) return;
        var description = InspectValue(hash);
        throw new RubyRaisedException(new RubyException(frozenErrorClass,
            InspectDiagnostic($"can't modify frozen {hash.LookupClass.Name}: ", description)), -1);
    }
}
