using System.Text;
using System.Text.Unicode;

namespace DotRuby.Interpreter;

public enum RubyEncodingKind
{
    Utf8,
    UsAscii,
    Ascii8Bit
}

internal sealed class RubyEncoding(RubyClass rubyClass, RubyEncodingKind kind, string name) : RubyObject(rubyClass)
{
    public RubyEncodingKind Kind { get; } = kind;
    public string Name { get; } = name;

    internal bool IsValid(ReadOnlySpan<byte> bytes) => Kind switch
    {
        RubyEncodingKind.Utf8 => Utf8.IsValid(bytes),
        RubyEncodingKind.UsAscii => bytes.IndexOfAnyInRange((byte)128, byte.MaxValue) < 0,
        RubyEncodingKind.Ascii8Bit => true,
        _ => false
    };

    internal bool TryGetText(ReadOnlySpan<byte> bytes, out string text)
    {
        switch (Kind)
        {
            case RubyEncodingKind.Utf8:
                return TryDecodeUtf8(bytes, out text);
            case RubyEncodingKind.UsAscii when bytes.IndexOfAnyInRange((byte)128, byte.MaxValue) < 0:
                text = Encoding.ASCII.GetString(bytes);
                return true;
            case RubyEncodingKind.Ascii8Bit when bytes.IndexOfAnyInRange((byte)128, byte.MaxValue) < 0:
                text = Encoding.ASCII.GetString(bytes);
                return true;
            default:
                text = string.Empty;
                return false;
        }
    }

    private static bool TryDecodeUtf8(ReadOnlySpan<byte> bytes, out string text)
    {
        try
        {
            text = new UTF8Encoding(false, true).GetString(bytes);
            return true;
        }
        catch (DecoderFallbackException)
        {
            text = string.Empty;
            return false;
        }
    }
}
