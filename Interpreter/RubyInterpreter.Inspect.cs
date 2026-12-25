using System.Runtime.CompilerServices;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly HashSet<RubyObject> inspectingObjects = new(ReferenceEqualityComparer.Instance);

    // rb_inspect sends inspect even to Strings. rb_obj_as_string applies to the
    // return value. The runtime's default external encoding is UTF-8.
    private RubyString InspectValue(RubyValue value)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();
        var inspected = ObjectAsString(InvokeRangeMethod(value, "inspect", [], null, null, null, null));
        return inspected.Encoding == utf8Encoding || inspected.AsciiOnly
            ? inspected
            : stringClass.CreateAsciiString([], RubyStringFormatter.Escape(inspected));
    }

    private RubyString InspectDiagnostic(string prefix, RubyString description, string suffix = "")
    {
        var tag = System.Text.Ascii.IsValid(prefix) ? binaryEncoding : utf8Encoding;
        var message = new RubyString(stringClass, tag, prefix);
        AppendBufferString(message, description);
        AppendBytes(message, System.Text.Encoding.ASCII.GetBytes(suffix), message.Encoding);
        return message;
    }

    private RubyRaisedException OutOfRange(RubyValue selector) =>
        new(new RubyException(rangeErrorClass, InspectDiagnostic("", InspectValue(selector), " out of range")), -1);

    private RubyValue RangeInspect(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        var range = (RubyRange)receiver.Reference!;
        if (!inspectingObjects.Add(range))
            return new RubyString(stringClass, binaryEncoding, range.ExcludesEnd ? "(... ... ...)" : "(... .. ...)");
        try
        {
            var startNil = range.Start.Reference == nil;
            var endNil = range.End.Reference == nil;
            RubyString result;
            if (!startNil || endNil)
            {
                var start = InspectValue(range.Start);
                result = start.Retag(start.Class, start.Encoding);
            }
            else
                result = stringClass.CreateBytes([], binaryEncoding);
            AppendBytes(result, range.ExcludesEnd ? "..."u8 : ".."u8, result.Encoding);
            if (startNil || !endNil)
                AppendBufferString(result, InspectValue(range.End));
            return result;
        }
        finally { inspectingObjects.Remove(range); }
    }

    private RubyValue ObjectInspect(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (receiver.Reference is not { HasInstanceVariables: true } obj)
            return AnyObjectString(receiver);
        if (!inspectingObjects.Add(obj))
            return AnyObjectString(receiver, " ...>");
        try
        {
            var result = AnyObjectString(receiver, "");
            var first = true;
            // rb_ivar_foreach walks the initial shape and reads each live slot.
            foreach (var name in obj.SnapshotInstanceVariableNames())
            {
                if (!name.Name.StartsWith('@'))
                    continue;
                var value = obj.ReadInstanceVariableSlot(name);
                if (value.IsUnset)
                    continue;
                var label = (first ? " " : ", ") + name.Name + "=";
                var encodedLabel = name.IsBinary
                    ? new RubyString(stringClass, binaryEncoding, System.Text.Encoding.Latin1.GetBytes(label))
                    : new RubyString(stringClass, utf8Encoding, label);
                if (result.AsciiOnly)
                    AppendBufferString(result, encodedLabel);
                else
                    AppendBytes(result, encodedLabel.Bytes, result.Encoding);
                AppendBufferString(result, InspectValue(value));
                first = false;
            }
            AppendBytes(result, ">"u8, result.Encoding);
            return result;
        }
        finally { inspectingObjects.Remove(obj); }
    }

    private RubyValue ArrayInspect(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw CreateBinaryMessageError(argumentErrorClass, $"wrong number of arguments (given {arguments.Length}, expected 0)", block);
        var array = (RubyArray)receiver.Reference!;
        if (array.Count == 0)
            return stringClass.CreateAsciiString([], "[]");
        if (!inspectingObjects.Add(array))
            return stringClass.CreateAsciiString([], "[...]");
        try
        {
            var result = new RubyString(stringClass, binaryEncoding, "[");
            for (var index = 0; index < array.Count; index++)
            {
                var element = InspectValue(array[index]);
                if (index == 0)
                    result.ChangeEncoding(element.Encoding);
                else
                    AppendBytes(result, ", "u8, result.Encoding);
                AppendBufferString(result, element);
            }
            AppendBytes(result, "]"u8, result.Encoding);
            return result;
        }
        finally { inspectingObjects.Remove(array); }
    }

    private RubyValue HashInspect(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw CreateBinaryMessageError(argumentErrorClass, $"wrong number of arguments (given {arguments.Length}, expected 0)", block);
        var hash = (RubyHash)receiver.Reference!;
        if (hash.Count == 0)
            return stringClass.CreateAsciiString([], "{}");
        if (!inspectingObjects.Add(hash))
            return stringClass.CreateAsciiString([], "{...}");
        try
        {
            var result = new RubyString(stringClass, binaryEncoding, "{");
            foreach (var (key, value) in hash.CheckedEntries(() => HashInsertionError(null),
                () => CreateBinaryMessageError(runtimeErrorClass, HashRepresentationChangedMessage, block)))
            {
                var name = InspectValue(key);
                if (result.ByteSize == 1)
                    result.ChangeEncoding(name.Encoding);
                else
                    AppendBytes(result, ", "u8, result.Encoding);
                AppendBufferString(result, name);
                AppendBytes(result, "=>"u8, result.Encoding);
                AppendBufferString(result, InspectValue(value));
            }
            AppendBytes(result, "}"u8, result.Encoding);
            return result;
        }
        finally { inspectingObjects.Remove(hash); }
    }
}
