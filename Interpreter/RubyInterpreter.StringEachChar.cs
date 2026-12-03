using System.Buffers;
using System.Text;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringEachChar(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "each_char", [],
                RubyMethodEnumeratorSize.LiveStringCharacters);
        return EnumerateStringCharacters(receiver, block, null);
    }

    private RubyValue StringChars(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        // WANTARRAY evaluates strlen only in the no-block branch, before freezing.
        var values = block is null ? new List<RubyValue>(((RubyString)receiver.Reference!).Length) : null;
        return EnumerateStringCharacters(receiver, block, values);
    }

    private RubyValue EnumerateStringCharacters(RubyValue receiver, RubyBlock? block, List<RubyValue>? values)
    {
        var nativeCapacity = values?.Capacity ?? 0;
        var snapshot = ((RubyString)receiver.Reference!).Snapshot(frozen: true, copyBorrowed: true);
        var bytes = snapshot.Bytes;
        var clean = snapshot.CachedCodeRange is RubyString.CodeRange.SevenBit or RubyString.CodeRange.Valid;
        for (var offset = 0; offset < bytes.Length;)
        {
            var remaining = bytes[offset..];
            var width = 1;
            if (snapshot.Encoding.Kind == RubyEncodingKind.Utf8)
            {
                var status = Rune.DecodeFromUtf8(remaining, out _, out var consumed);
                // Native fast_mbclen consumes an incomplete tail when the stored
                // coderange is clean; unknown/broken mbclen consumes one byte.
                width = status == OperationStatus.Done ? consumed :
                    clean && status == OperationStatus.NeedMoreData ? remaining.Length : 1;
            }
            var fragment = stringClass.CreateBytes(remaining[..width].ToArray(), snapshot.Encoding);
            fragment.CopySubstringCodeRangeFrom(snapshot);
            if (values is null) block!([fragment]);
            else values.Add(fragment);
            offset += width;
        }
        return values is null ? receiver : new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(nativeCapacity);
    }
}
