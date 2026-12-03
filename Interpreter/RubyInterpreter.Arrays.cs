namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly HashSet<(RubyArray, RubyArray)> comparingArrays = [];
    private readonly HashSet<RubyObject> inspectingFrozenArrays = new(ReferenceEqualityComparer.Instance);

    private RubyValue ArraySlice(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length is not (1 or 2))
            throw ArgumentError(arguments.Length, "1..2");

        var array = (RubyArray)receiver.Reference!;
        var rangeCount = array.Count;
        long start, length;
        if (arguments.Length == 2)
        {
            // StringByteIndex implements the same signed NUM2LONG protocol.
            // array.c converts both arguments before reading the live count.
            start = StringByteIndex(arguments[0]);
            length = StringByteIndex(arguments[1]);
            if (start < 0)
                start += array.Count;
        }
        else if (!arguments[0].IsSmallInteger && TryArraySliceRange(arguments[0], out var begin, out var finish, out var excludesEnd))
        {
            // range.c captures length before endpoint callbacks. The resulting
            // subsequence is then checked against the live array below.
            var count = rangeCount;
            start = begin.Reference == nil ? 0 : StringByteIndex(begin);
            var end = finish.Reference == nil ? -1 : StringByteIndex(finish);
            if (start < 0)
                start += count;
            if (start < 0 || start > count)
                return nil;
            if (end < 0)
                end += count;
            if ((!excludesEnd || finish.Reference == nil) && end < long.MaxValue)
                end++;
            end = Math.Min(end, count);
            length = end > start ? end - start : 0;
        }
        else
        {
            start = StringByteIndex(arguments[0]);
            if (start < 0)
                start += array.Count;
            return start < 0 || start >= array.Count ? nil : array[(int)start];
        }

        if (start < 0 || start > array.Count || length < 0)
            return nil;
        length = Math.Min(length, array.Count - start);
        // New mutable base Array, preserving element identity but no metadata.
        return array.Subsequence(arrayClass, (int)start, (int)length);
    }

    private bool TryArraySliceRange(RubyValue selector, out RubyValue begin, out RubyValue end, out bool excludesEnd)
    {
        if (selector.Reference is RubyRange range)
        {
            begin = range.Start;
            end = range.End;
            excludesEnd = range.ExcludesEnd;
            return true;
        }

        begin = end = nil;
        excludesEnd = false;
        // rb_range_values probes these private methods in sequence and stops
        // at the first missing method, falling back to numeric conversion.
        if (GetLookupClass(selector).FindMethod("begin") is null)
            return false;
        begin = InvokeCoercionMessage(selector, "begin", []);
        if (GetLookupClass(selector).FindMethod("end") is null)
            return false;
        end = InvokeCoercionMessage(selector, "end", []);
        if (GetLookupClass(selector).FindMethod("exclude_end?") is null)
            return false;
        excludesEnd = IsTruthy(InvokeCoercionMessage(selector, "exclude_end?", []));
        return true;
    }

    private RubyValue ArrayFirst(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        ArrayFirstOrLast(receiver, arguments, last: false);

    private RubyValue ArrayLast(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        ArrayFirstOrLast(receiver, arguments, last: true);

    private RubyValue ArrayFirstOrLast(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool last,
        bool checkConversionProtocol = false)
    {
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");

        var array = (RubyArray)receiver.Reference!;
        if (arguments.IsEmpty)
            return array.Count == 0 ? nil : array[last ? array.Count - 1 : 0];

        // NUM2LONG callbacks finish before array.c reads the live length.
        var count = ConvertToNativeLong(arguments[0], checkConversionProtocol);
        if (count < 0)
            throw new RubyRaisedException(new RubyException(argumentErrorClass, "negative array size"), -1);
        var length = (int)Math.Min(count, array.Count);
        var offset = last ? array.Count - length : 0;
        return array.Subsequence(arrayClass, offset, length);
    }

    private RubyValue ArrayTake(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        ArrayTakeOrDrop(receiver, arguments, drop: false);

    private RubyValue ArrayDrop(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        ArrayTakeOrDrop(receiver, arguments, drop: true);

    private RubyValue ArrayTakeOrDrop(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool drop)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var count = StringByteIndex(arguments[0]);
        if (count < 0)
            throw new RubyRaisedException(new RubyException(argumentErrorClass,
                drop ? "attempt to drop negative size" : "attempt to take negative size"), -1);
        var array = (RubyArray)receiver.Reference!;
        // Native NUM2LONG finishes before subsequence reads the live length.
        // Clamp before narrowing: LONG_MAX must work even for empty arrays.
        var selected = (int)Math.Min(count, array.Count);
        var offset = drop ? selected : 0;
        var length = drop ? array.Count - selected : selected;
        return array.Subsequence(arrayClass, offset, length);
    }

    private RubyValue ArrayAppend(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        CheckArrayMutable(receiver);
        ((RubyArray)receiver.Reference!).Append(arguments[0]);
        return receiver;
    }

    private RubyValue ArrayPop(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        ArrayRemoveEndpoint(receiver, arguments, last: true);

    private RubyValue ArrayShift(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        ArrayRemoveEndpoint(receiver, arguments, last: false);

    private RubyValue ArrayRemoveEndpoint(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool last)
    {
        // array.c checks frozen before the optional-argument arity check.
        CheckArrayMutable(receiver);
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");

        var array = (RubyArray)receiver.Reference!;
        if (arguments.IsEmpty)
        {
            if (array.Count == 0)
                return nil;
            var index = last ? array.Count - 1 : 0;
            var result = array[index];
            array.RemoveEndpoint(1, last, nil, scalar: true);
            return result;
        }

        var count = StringByteIndex(arguments[0]);
        if (count < 0)
            throw new RubyRaisedException(new RubyException(argumentErrorClass, "negative array size"), -1);
        var length = (int)Math.Min(count, array.Count);
        var offset = last ? array.Count - length : 0;
        var removed = array.Subsequence(arrayClass, offset, length);
        // pop rechecks even for zero; shift's native behead returns early for
        // zero. Conversions may have frozen or emptied the live receiver.
        if (last || length > 0)
            CheckArrayMutable(receiver);
        array.RemoveEndpoint(length, last, nil);
        return removed;
    }

    private RubyValue ArrayPush(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        CheckArrayMutable(receiver);
        ((RubyArray)receiver.Reference!).AppendMany(arguments);
        return receiver;
    }

    private RubyArray CoerceArray(RubyValue value)
    {
        // Actual Arrays bypass Ruby conversion overrides, including subclasses.
        if (value.Reference is RubyArray array)
            return array;
        var className = value.GetClass(integerClass).Name;
        if (GetLookupClass(value).FindMethod("to_ary") is not null)
        {
            var converted = InvokeCoercionMessage(value, "to_ary", []);
            return converted.Reference as RubyArray ?? throw ClassTypeError(-1,
                $"can't convert {className} to Array ({className}#to_ary gives {converted.GetClass(integerClass).Name})");
        }
        var name = value.Reference == nil ? "nil" : value.Reference == rubyTrue ? "true" :
            value.Reference == rubyFalse ? "false" : className;
        throw ClassTypeError(-1, $"no implicit conversion of {name} into Array");
    }

    private RubyValue ArrayConcat(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        CheckArrayMutable(receiver);
        var array = (RubyArray)receiver.Reference!;
        if (arguments.Length == 1)
            AppendConvertedArray(receiver, array, CoerceArray(arguments[0]));
        else if (arguments.Length > 1)
        {
            // array.c stages each converted source immediately in a hidden
            // Array. Later callbacks may change earlier sources or receiver.
            var staged = new RubyArray(arrayClass, []);
            foreach (var argument in arguments)
                staged.AppendMany(CoerceArray(argument).Elements);
            AppendConvertedArray(receiver, array, staged);
        }
        return receiver;
    }

    private void AppendConvertedArray(RubyValue receiver, RubyArray array, RubyArray source)
    {
        // Native ary_append avoids rb_ary_splice entirely for an empty source.
        if (source.Count == 0)
            return;
        CheckArrayMutable(receiver);
        array.AppendMany(source.Elements);
    }

    private RubyValue ArrayPlus(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var right = CoerceArray(arguments[0]);
        var left = (RubyArray)receiver.Reference!;
        // Both live lengths are read after conversion; frozen receivers are
        // valid sources. The result is always an independent mutable base Array.
        var elements = new RubyValue[checked(left.Count + right.Count)];
        left.Elements.CopyTo(elements);
        right.Elements.CopyTo(elements.AsSpan(left.Count));
        return new RubyArray(arrayClass, elements).WithNativeCapacity(elements.Length);
    }

    private RubyValue ArrayUnshift(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        CheckArrayMutable(receiver);
        ((RubyArray)receiver.Reference!).PrependMany(arguments);
        return receiver;
    }

    private RubyValue ArrayReverse(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        var elements = ((RubyArray)receiver.Reference!).Elements.ToArray();
        elements.AsSpan().Reverse();
        return new RubyArray(arrayClass, elements).WithNativeCapacity(elements.Length);
    }

    private RubyValue ArrayReverseBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        // Fixed-arity native dispatch rejects arguments before rb_ary_modify.
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        CheckArrayMutable(receiver);
        ((RubyArray)receiver.Reference!).Reverse();
        return receiver;
    }

    private RubyValue ArrayIncludes(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var array = (RubyArray)receiver.Reference!;
        // rb_ary_includes rereads RARRAY_LEN after each rb_equal callback.
        // Never retain an Elements span across Ruby code which can reallocate.
        for (var index = 0; index < array.Count; index++)
        {
            var element = array[index];
            if (NativeEqual(element, arguments[0]))
                return rubyTrue;
        }
        return rubyFalse;
    }

    private RubyValue ArrayClear(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        CheckArrayMutable(receiver);
        ((RubyArray)receiver.Reference!).Clear();
        return receiver;
    }

    private RubyValue ArrayReplace(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        CheckArrayMutable(receiver);
        var source = CoerceArray(arguments[0]);
        var array = (RubyArray)receiver.Reference!;
        if (!ReferenceEquals(array, source))
            // rb_ary_replace checks frozen only before to_ary, even if that
            // callback freezes the receiver. Read the source's live elements.
            array.ReplaceFromArray(source);
        return receiver;
    }

    private void CheckArrayMutable(RubyValue receiver)
    {
        if (!((RubyArray)receiver.Reference!).IsFrozen)
            return;
        var className = receiver.Reference.LookupClass.Name;
        string description;
        if (!inspectingFrozenArrays.Add(receiver.Reference))
            description = " ...";
        else
        {
            try { description = InspectFrozenArrayValue(receiver, new(ReferenceEqualityComparer.Instance)); }
            finally { inspectingFrozenArrays.Remove(receiver.Reference); }
        }
        throw new RubyRaisedException(new RubyException(frozenErrorClass,
            $"can't modify frozen {className}: {description}"), -1);
    }

    private string InspectFrozenArrayValue(RubyValue value, HashSet<RubyObject> active)
    {
        // rb_error_frozen_object uses rb_inspect, including private overrides.
        if (GetLookupClass(value).FindMethod("inspect") is not null)
            return ConvertToString(InvokeCoercionMessage(value, "inspect", [])).Value;
        if (value.Reference is RubyHash hash)
        {
            if (!active.Add(hash))
                return "{...}";
            try
            {
                // Generic Hash iteration mutation guards remain a separate
                // contract; snapshot here prevents managed iterator failures.
                return $"{{{string.Join(", ", hash.Entries.ToArray().Select(entry =>
                    $"{InspectFrozenArrayValue(entry.Key, active)}=>{InspectFrozenArrayValue(entry.Value, active)}"))}}}";
            }
            finally { active.Remove(hash); }
        }
        if (value.Reference is not RubyArray array)
            return value.Reference switch
            {
                _ when value.IsInteger => value.Integer.ToString(System.Globalization.CultureInfo.InvariantCulture),
                RubyFloat number => RubyFloatClass.Format(number.Value),
                RubyString text => RubyStringFormatter.Quote(text),
                RubySymbol symbol => DescribeSymbol(symbol),
                RubyModule module => module.Name,
                _ when value.Reference == nil => "nil",
                _ when value.Reference == rubyTrue => "true",
                _ when value.Reference == rubyFalse => "false",
                _ => Describe(value)
            };
        if (!active.Add(array))
            return "[...]";
        try
        {
            var items = new List<string>();
            for (var index = 0; index < array.Count; index++)
                items.Add(InspectFrozenArrayValue(array[index], active));
            return $"[{string.Join(", ", items)}]";
        }
        finally { active.Remove(array); }
    }

    private RubyValue ArrayDeleteAt(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var index = StringByteIndex(arguments[0]);
        var array = (RubyArray)receiver.Reference!;
        // rb_ary_delete_at reads live length after NUM2LONG callbacks and
        // checks frozen only when the normalized index selects an element.
        if (index < 0)
            index += array.Count;
        if (index < 0 || index >= array.Count)
            return nil;
        CheckArrayMutable(receiver);
        var result = array[(int)index];
        array.RemoveAt((int)index);
        return result;
    }

    private RubyValue ArrayDelete(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var array = (RubyArray)receiver.Reference!;
        var deleted = arguments[0];
        var kept = 0;
        // rb_ary_delete compacts in place without removing matches until the
        // final resize. Save e before Ruby code changes the live array.
        for (var index = 0; index < array.Count; index++)
        {
            var element = array[index];
            if (NativeEqual(element, arguments[0]))
            {
                deleted = element;
                continue;
            }
            if (index != kept)
            {
                CheckArrayMutable(receiver);
                // A callback may shrink below the destination; rb_ary_store
                // extends it again, using the saved pre-callback element.
                array.Store(kept, element, nil);
            }
            kept++;
        }
        if (array.Count == kept)
            return block is null ? nil : block(arguments);

        CheckArrayMutable(receiver);
        // Native ary_resize_smaller never grows if callbacks shrank Count.
        if (array.Count > kept)
            array.RemoveRange(kept, array.Count - kept);
        return deleted;
    }

    private RubyValue ArrayEquals(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        if (arguments[0].Reference is not RubyArray right)
        {
            // rb_ary_equal probes public to_ary, but never converts the RHS.
            // As with other optional conversions, general respond_to? hooks
            // are outside the current defined-method protocol.
            var conversion = GetLookupClass(arguments[0]).FindMethod("to_ary");
            return conversion is { IsPrivate: false }
                ? ReverseNativeEqual(arguments[0], receiver) : rubyFalse;
        }

        var left = (RubyArray)receiver.Reference!;
        if (ReferenceEquals(left, right))
            return rubyTrue;
        if (left.Count != right.Count)
            return rubyFalse;

        var pair = (left, right);
        if (!comparingArrays.Add(pair))
            return rubyTrue;

        try
        {
            var length = left.Count;
            for (var i = 0; i < length; i++)
            {
                var element = left[i];
                var other = right[i];
                if (NativeValueIdentity(element, other))
                    continue;
                if (!NativeEqual(element, other))
                    return rubyFalse;
                // recursive_equal checks lengths immediately after every
                // truthy equality callback, before visiting any next pair.
                length = left.Count;
                if (length != right.Count)
                    return rubyFalse;
                if (length < i)
                    return rubyTrue;
            }
            return rubyTrue;
        }
        finally
        {
            comparingArrays.Remove(pair);
        }
    }
}
