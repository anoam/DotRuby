using System.Globalization;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayFlatten(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        FlattenArray(receiver, arguments, bang: false);

    private RubyValue ArrayFlattenBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block) =>
        FlattenArray(receiver, arguments, bang: true, block);

    private RubyValue FlattenArray(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool bang, RubyBlock? block = null)
    {
        if (arguments.Length > 1) throw bang ? ArrayMutationArityError(arguments.Length, "0..1", block) : ArgumentError(arguments.Length, "0..1");
        if (bang) CheckArrayMutable(receiver, block);
        var level = -1;
        if (!arguments.IsEmpty && arguments[0].Reference != nil)
        {
            var number = StringByteIndex(arguments[0]);
            if (number < int.MinValue || number > int.MaxValue)
                throw new RubyRaisedException(new RubyException(rangeErrorClass,
                    $"integer {number.ToString(CultureInfo.InvariantCulture)} too {(number < 0 ? "small" : "big")} to convert to `int'"), -1);
            level = (int)number;
        }
        var source = (RubyArray)receiver.Reference!;
        if (level == 0)
            return bang ? nil : source.Subsequence(arrayClass, 0, source.Count);

        // array.c first probes until a convertible array is found. Callbacks
        // can rewrite earlier slots; the copied prefix must come from live storage.
        var index = 0;
        RubyArray? nested = null;
        for (; index < source.Count; index++)
        {
            nested = OptionalArrayReplacement(source[index]);
            if (nested is not null) break;
        }
        if (nested is null || index == source.Count)
            return bang ? nil : source.Subsequence(arrayClass, 0, source.Count);

        var result = new RubyArray(arrayClass, source.Elements[..Math.Min(index, source.Count)].ToArray()).WithNativeCapacity(source.Count);
        var stack = new Stack<(RubyArray Array, int Index)>();
        stack.Push((source, index + 1));
        HashSet<RubyArray>? active = level < 0 ? [source, nested] : null;
        var current = nested;
        index = 0;
        while (true)
        {
            if (index >= current.Count)
            {
                if (stack.Count == 0) break;
                active?.Remove(current);
                (current, index) = stack.Pop();
                continue;
            }
            var element = current[index++];
            if (level >= 0 && stack.Count >= level)
            {
                Append(element);
                continue;
            }
            nested = OptionalArrayReplacement(element);
            if (nested is null) Append(element);
            else
            {
                if (active is not null && !active.Add(nested))
                    throw ArgumentError("tried to flatten recursive array");
                stack.Push((current, index));
                current = nested;
                index = 0;
            }
        }
        if (!bang) return result;
        // No receiver writes occur before full traversal. Callback effects stay
        // visible on errors; successful replacement performs a second frozen check.
        CheckArrayMutable(receiver, block);
        source.ReplaceContents(result.Elements);
        return receiver;

        void Append(RubyValue value)
        {
            if (result.Count == Array.MaxLength) throw ArgumentError("argument too big");
            result.Append(value);
        }
    }
}
