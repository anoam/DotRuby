using System.Buffers;
using System.Text;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringEachCodepoint(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "each_codepoint", [],
                RubyMethodEnumeratorSize.LiveStringCharacters);
        return EnumerateStringCodepoints(receiver, block, null);
    }

    private RubyValue StringCodepoints(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        // Native WANTARRAY observes strlen before choosing the traversal branch.
        var values = block is null ? new List<RubyValue>(((RubyString)receiver.Reference!).Length) : null;
        return EnumerateStringCodepoints(receiver, block, values);
    }

    private RubyValue EnumerateStringCodepoints(RubyValue receiver, RubyBlock? block, List<RubyValue>? values)
    {
        var nativeCapacity = values?.Capacity ?? 0;
        var source = (RubyString)receiver.Reference!;
        // This decision precedes the snapshot and remains fixed across yields.
        // Cached 7bit UTF8 and even broken USASCII therefore traverse live bytes.
        if (source.SingleByteOptimizable)
        {
            if (values is null)
                return EnumerateStringBytes(receiver, block!);
            foreach (var value in source.Bytes)
                values.Add(RubyValue.FromInteger(value, integerClass));
        }
        else
        {
            var snapshot = source.Snapshot(frozen: true, copyBorrowed: true);
            var bytes = snapshot.Bytes;
            for (var offset = 0; offset < bytes.Length;)
            {
                if (Rune.DecodeFromUtf8(bytes[offset..], out var scalar, out var width) != OperationStatus.Done)
                    throw new RubyRaisedException(new RubyException(argumentErrorClass,
                        $"invalid byte sequence in {snapshot.Encoding.Name}"), -1);
                var value = RubyValue.FromInteger(scalar.Value, integerClass);
                if (values is null) block!([value]);
                else values.Add(value);
                offset += width;
            }
        }
        return values is null ? receiver : new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(nativeCapacity);
    }
}
