namespace DotRuby.Interpreter;

public class RubyException : RubyObject
{
    internal RubyException(RubyClass rubyClass, string message)
        : base(rubyClass)
    {
        Message = message;
    }

    private string message = "";
    public string Message { get => RetainedMessage?.Value ?? message; internal set => message = value; }
    // Fetch diagnostics retain their native String encoding without changing the
    // public host string contract or the existing generic Exception formatter.
    internal RubyString? RetainedMessage { get; set; }
}

public sealed class RubyNameError : RubyException
{
    internal RubyNameError(RubyClass rubyClass, string message, string name, RubyObject receiver)
        : base(rubyClass, message)
    {
        Name = name;
        Receiver = receiver;
    }

    public string Name { get; }
    public RubyObject Receiver { get; }
}

public sealed class RubyRaisedException : Exception
{
    internal RubyRaisedException(RubyException error, int byteOffset) : base(error.Message)
    {
        Error = error;
        ByteOffset = byteOffset;
    }

    public RubyException Error { get; }
    public int ByteOffset { get; }
}
