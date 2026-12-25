namespace DotRuby.Interpreter;

public class RubyException : RubyObject
{
    internal RubyException(RubyClass rubyClass, string message)
        : base(rubyClass)
    {
        Message = message;
    }

    internal RubyException(RubyClass rubyClass, RubyString message) : base(rubyClass)
    {
        RetainedMessage = message;
    }

    private string message = "";
    public string Message { get => RetainedMessage?.Value ?? message; internal set => message = value; }

    internal string ExceptionDisplayMessage => RetainedMessage is { } retained &&
        !retained.Encoding.TryGetText(retained.Bytes, out _) ? RubyStringFormatter.Quote(retained)[1..^1] : Message;

    // Ruby keeps the bytes and tag, including data with no CLR text representation.
    internal RubyString? RetainedMessage { get; set; }
    internal Func<RubyString>? DeferredMessage { get; set; }
}

public sealed class RubyNameError : RubyException
{
    internal RubyNameError(RubyClass rubyClass, string message, string name, RubyObject receiver)
        : base(rubyClass, message)
    {
        this.name = name;
        this.receiver = receiver;
    }

    private string name;
    private RubyObject receiver;
    public string Name => name;
    public RubyObject Receiver => receiver;

    internal RubyValue RubyName { get; set; }
    internal RubyValue RubyReceiver { get; set; }

    internal void SetNameAndReceiver(string? name, RubyObject? receiver)
    {
        this.name = name ?? "";
        if (receiver is not null)
            this.receiver = receiver;
    }
}

public sealed class RubyRaisedException : Exception
{
    internal RubyRaisedException(RubyException error, int byteOffset) : base(error.ExceptionDisplayMessage)
    {
        Error = error;
        ByteOffset = byteOffset;
    }

    public RubyException Error { get; }
    public int ByteOffset { get; }
}
