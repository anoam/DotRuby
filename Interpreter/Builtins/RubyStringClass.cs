namespace DotRuby.Interpreter;

public sealed class RubyStringClass : RubyClass
{
    private readonly RubyEncoding utf8;
    private readonly RubyEncoding usAscii;
    private readonly RubyEncoding binary;
    private readonly RubyHashStringKeyPool hashKeys = new();

    internal RubyStringClass(RubyClass rubyClass, RubyClass objectClass, RubyEncoding utf8, RubyEncoding usAscii,
        RubyEncoding binary) : base("String", rubyClass, objectClass)
    {
        this.utf8 = utf8;
        this.usAscii = usAscii;
        this.binary = binary;
    }

    internal RubyString CreateString(ReadOnlySpan<RubyValue> arguments, string value) => CreateText(arguments, value, utf8);

    internal RubyString CreateAsciiString(ReadOnlySpan<RubyValue> arguments, string value) =>
        CreateText(arguments, value, usAscii);

    private RubyString CreateText(ReadOnlySpan<RubyValue> arguments, string value, RubyEncoding encoding)
    {
        if (!arguments.IsEmpty)
            throw new RubyExecutionException("to_s expects no arguments.");

        return new RubyString(this, encoding, value);
    }

    internal RubyString CreateBytes(byte[] bytes, RubyEncoding encoding) => new(this, encoding, bytes);
    internal RubyString Retag(RubyString value) => value.Retag(this, binary, binary: true);
    internal RubyEncoding Utf8Encoding => utf8;

    internal RubyString SnapshotHashKey(RubyString value, ulong? hash = null) =>
        value.SingletonClass is null && !value.HasInstanceVariables
            ? hashKeys.GetOrCreate(value, hash ?? value.HashKey())
            : value.FrozenSnapshot();
}
