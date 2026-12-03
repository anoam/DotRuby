namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly RubyMethod hashDigMethod;
    private readonly RubyMethod arrayDigMethod;

    private RubyValue HashDig(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.IsEmpty)
            throw ArgumentError(0, "1+");
        return DigTail(HashAref(receiver, arguments[0]), arguments[1..]);
    }

    private RubyValue ArrayDig(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.IsEmpty)
            throw ArgumentError(0, "1+");
        return DigTail(DigArrayEntry(receiver, arguments[0]), arguments[1..]);
    }

    private RubyValue DigArrayEntry(RubyValue receiver, RubyValue selector)
    {
        // rb_ary_at uses NUM2LONG, not the overloaded [] selector protocol.
        var index = StringByteIndex(selector);
        var array = (RubyArray)receiver.Reference!;
        if (index < 0)
            index += array.Count;
        return index < 0 || index >= array.Count ? nil : array[(int)index];
    }

    private RubyValue DigTail(RubyValue value, ReadOnlySpan<RubyValue> path)
    {
        RubyClass? lastHashClass = null, lastArrayClass = null;
        var hashBasic = false;
        var arrayBasic = false;
        while (!path.IsEmpty)
        {
            // Nil stops before examining even an invalid remaining index.
            if (value.Reference == nil)
                return nil;
            var lookup = GetLookupClass(value);
            switch (value.Reference)
            {
                case RubyHash:
                    if (lookup != lastHashClass)
                    {
                        lastHashClass = lookup;
                        hashBasic = lookup.FindMethod("dig") is { } method &&
                            method.Method.HasSameImplementation(hashDigMethod);
                    }
                    if (hashBasic)
                    {
                        value = HashAref(value, path[0]);
                        path = path[1..];
                        continue;
                    }
                    break;
                case RubyArray:
                    if (lookup != lastArrayClass)
                    {
                        lastArrayClass = lookup;
                        arrayBasic = lookup.FindMethod("dig") is { } method &&
                            method.Method.HasSameImplementation(arrayDigMethod);
                    }
                    if (arrayBasic)
                    {
                        value = DigArrayEntry(value, path[0]);
                        path = path[1..];
                        continue;
                    }
                    break;
            }
            // Unlike an ordinary Ruby send, this optional private-capable
            // protocol reports a missing dig as TypeError. No caller block is
            // forwarded. General respond_to? interception remains bounded as
            // in existing optional conversion protocols.
            if (lookup.FindMethod("dig") is { } dig)
                return dig.Invoke(value, path);
            if (lookup.FindMethod("method_missing") is { } missing &&
                !missing.Method.HasSameImplementation(defaultMethodMissing))
            {
                var arguments = new RubyValue[path.Length + 1];
                arguments[0] = InternSymbol("dig");
                path.CopyTo(arguments.AsSpan(1));
                try { return missing.Invoke(value, arguments); }
                catch (RubyRaisedException error) when (IsAncestor(error.Error.Class, noMethodErrorClass))
                {
                    // check_funcall_failed suppresses NoMethodError with the
                    // default response hooks; other errors propagate intact.
                }
            }
            throw ClassTypeError(-1, $"{value.GetClass(integerClass).Name} does not have #dig method");
        }
        return value;
    }
}
