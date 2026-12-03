namespace Parser;

public sealed class PrismSyntaxException(string message, int byteOffset) : Exception(message)
{
    public int ByteOffset { get; } = byteOffset;
}
