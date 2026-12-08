namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    // rb_exec_recursive keys converted arrays by the original object. The
    // outermost array itself is not registered by rb_ary_join.
    private readonly List<RubyValue> joiningArrayObjects = [];

    private RubyValue ArrayJoin(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");
        var array = (RubyArray)receiver.Reference!;
        var separator = arguments.IsEmpty || arguments[0].Reference == nil
            ? globals.GetValueOrDefault("$,", nil) : arguments[0];
        if (array.Count == 0)
            return stringClass.CreateBytes([], usAsciiEncoding);
        var sep = separator.Reference == nil ? null : CoerceString(separator);

        long estimatedSize = 1 + (long)(sep?.ByteSize ?? 0) * (array.Count - 1);
        var slow = false;
        var index = 0;
        for (; index < array.Count; index++)
        {
            var value = array[index];
            var converted = OptionalCaseComparisonString(value);
            if (converted is null || !ReferenceEquals(converted, value.Reference))
            {
                slow = true;
                break;
            }
            estimatedSize += converted.ByteSize;
        }

        // The prepass can shrink/reorder the receiver. Re-read the prefix and
        // stop if a previously checked String has become another kind of value.
        var prefix = Math.Min(index, array.Count);
        if (!slow && estimatedSize < 0)
            throw ArgumentError("negative string size (or size too big)");
        var result = stringClass.CreateBytes([], slow ? usAsciiEncoding : binaryEncoding);
        if (prefix > 0)
        {
            var encoding = array[0].Reference switch
            {
                RubyString text => text.Encoding,
                RubySymbol { EncodedName: { } encoded } => encoded.Encoding,
                RubySymbol symbol => symbol.Name.All(c => c < 128) ? usAsciiEncoding : utf8Encoding,
                RubyEncoding encodingObject => encodingObject,
                _ => throw new RubyRaisedException(new RubyException(encodingErrorClass,
                    "encoding index out of bound: -1"), -1)
            };
            result.ChangeEncoding(encoding);
        }
        var copied = 0;
        for (; copied < prefix; copied++)
        {
            if (array[copied].Reference is not RubyString text)
                break;
            if (copied > 0 && sep is not null)
                AppendBufferString(result, sep);
            AppendBufferString(result, text);
        }
        JoinArrayContents(array, sep, copied, result, copied == 0);
        return result;
    }

    private bool JoinArrayContents(RubyArray array, RubyString? sep, int index, RubyString result, bool first)
    {
        for (; index < array.Count; index++)
        {
            if (index > 0 && sep is not null)
                AppendBufferString(result, sep);
            var value = array[index];
            if (value.Reference is RubyString text)
                AppendFirst(text);
            else if (value.Reference is RubyArray nested)
                AppendArray(value, nested);
            else if (OptionalCaseComparisonString(value) is { } converted)
                AppendFirst(converted);
            else if (OptionalArrayReplacement(value) is { } convertedArray)
                AppendArray(value, convertedArray);
            else
                AppendFirst(ObjectAsString(value));
        }

        return first;

        void AppendFirst(RubyString text)
        {
            AppendBufferString(result, text);
            if (first)
            {
                result.ChangeEncoding(text.Encoding);
                first = false;
            }
        }

        void AppendArray(RubyValue original, RubyArray nested)
        {
            if (ReferenceEquals(nested, array) || joiningArrayObjects.Any(key => NativeValueIdentity(key, original)))
                throw ArgumentError("recursive array join");
            first = false;
            joiningArrayObjects.Add(original);
            try { first = JoinArrayContents(nested, sep, 0, result, first); }
            finally { joiningArrayObjects.RemoveAt(joiningArrayObjects.Count - 1); }
        }
    }
}
