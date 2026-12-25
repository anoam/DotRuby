using System.Text;

namespace DotRuby.Interpreter;

internal readonly record struct InstanceVariableKey(string Name, bool IsBinary = false)
{
    // UTF-8 keys store decoded text. Binary keys store a lossless Latin-1
    // spelling and remain distinct unless their bytes are entirely ASCII.
    internal static InstanceVariableKey FromBytes(ReadOnlySpan<byte> bytes, RubyEncodingKind encoding) =>
        encoding == RubyEncodingKind.Ascii8Bit && !RubyString.IsAscii(bytes)
            ? new(Encoding.Latin1.GetString(bytes), IsBinary: true)
            : new(Encoding.UTF8.GetString(bytes));

    internal static InstanceVariableKey FromSourceName(string name, RubyEncodingKind encoding) =>
        encoding == RubyEncodingKind.Ascii8Bit && !Ascii.IsValid(name)
            ? FromBytes(Encoding.UTF8.GetBytes(name), encoding)
            : new(name);
}
