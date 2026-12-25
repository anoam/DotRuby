using System.Runtime.InteropServices;

namespace Parser;

public static class Parsing
{
    public static string Parse(string source) => Parse(source, Bindings.PmPrettyprint);

    public static string ParseJson(string source) => Parse(source, Bindings.PmDumpJson);

    public static string ParseJsonChecked(string source) =>
        ParseChecked(source, ParseJsonNative, static (output, length) => Marshal.PtrToStringUTF8(output, length)!);

    public static byte[] ParseBinaryChecked(string source) =>
        ParseChecked(source, ParseBinaryNative, CopyOutput);

    internal static byte[] ParseEncodedChecked(ReadOnlySpan<byte> source, string encoding,
        bool binary, bool inMethod, out string? sourceEncoding) =>
        ParseEncoded(source, encoding, binary, inMethod, default, out sourceEncoding);

    internal static byte[] ParseScopedEncodedChecked(ReadOnlySpan<byte> source, string encoding,
        bool binary, ReadOnlySpan<byte> scopes, out string? sourceEncoding) =>
        ParseEncoded(source, encoding, binary, inMethod: false, scopes, out sourceEncoding);

    private static unsafe byte[] ParseEncoded(ReadOnlySpan<byte> source, string encoding,
        bool binary, bool inMethod, ReadOnlySpan<byte> scopes, out string? sourceEncoding)
    {
        var output = IntPtr.Zero;
        try
        {
            byte empty = 0;
            fixed (byte* bytes = source)
            fixed (byte* scopeBytes = scopes)
            {
                var input = source.IsEmpty ? &empty : bytes;
                var mode = binary ? 1 : 0;
                var status = scopes.IsEmpty
                    ? ParseEncodedNative((IntPtr)input, (nuint)source.Length, encoding, mode,
                        inMethod ? 1 : 0, out output, out var outputLength, out var errorOffset, out var encodingName)
                    : ParseScopedEncodedNative((IntPtr)input, (nuint)source.Length, encoding, mode,
                        (IntPtr)scopeBytes, (nuint)scopes.Length, out output, out outputLength, out errorOffset, out encodingName);
                sourceEncoding = Marshal.PtrToStringUTF8(encodingName);
                if (status == ParseStatus.UnknownEncoding)
                    throw new UnknownSourceEncodingException(CopyOutput(output, checked((int)outputLength)),
                        checked((int)errorOffset));
                return ReadCheckedOutput(status, output, outputLength, errorOffset, CopyOutput);
            }
        }
        finally
        {
            if (output != IntPtr.Zero)
                FreeOutput(output);
        }
    }

    internal sealed class UnknownSourceEncodingException(byte[] label, int byteOffset) : Exception
    {
        internal byte[] Label { get; } = label;
        internal int ByteOffset { get; } = byteOffset;
    }

    private static byte[] CopyOutput(IntPtr output, int length)
    {
        var bytes = new byte[length];
        Marshal.Copy(output, bytes, 0, length);
        return bytes;
    }

    private static T ParseChecked<T>(string source, NativeParse parse, Func<IntPtr, int, T> read)
    {
        var sourcePointer = Bindings.AllocateUtf8String(source, out var sourceLength);
        var output = IntPtr.Zero;
        try
        {
            var status = parse(sourcePointer, sourceLength, out output, out var outputLength,
                out var errorOffset);
            return ReadCheckedOutput(status, output, outputLength, errorOffset, read);
        }
        finally
        {
            if (output != IntPtr.Zero)
                FreeOutput(output);
            Bindings.FreeUtf8String(sourcePointer);
        }
    }

    private static T ReadCheckedOutput<T>(ParseStatus status, IntPtr output, nuint outputLength,
        nuint errorOffset, Func<IntPtr, int, T> read)
    {
        if (status == ParseStatus.OutOfMemory)
            throw new OutOfMemoryException("Could not allocate a Prism output buffer.");

        var length = checked((int)outputLength);
        return status switch
        {
            ParseStatus.Ok => read(output, length),
            ParseStatus.SyntaxError => throw new PrismSyntaxException(
                Marshal.PtrToStringUTF8(output, length)!, checked((int)errorOffset)),
            _ => throw new InvalidOperationException($"Unexpected Prism parse status: {status}.")
        };
    }

    private enum ParseStatus
    {
        Ok,
        SyntaxError,
        OutOfMemory,
        UnknownEncoding
    }

    [DllImport("dotruby_prism", EntryPoint = "dotruby_prism_parse_json", CallingConvention = CallingConvention.Cdecl)]
    private static extern ParseStatus ParseJsonNative(IntPtr source, nuint sourceLength,
        out IntPtr output, out nuint outputLength, out nuint errorOffset);

    [DllImport("dotruby_prism", EntryPoint = "dotruby_prism_parse_binary", CallingConvention = CallingConvention.Cdecl)]
    private static extern ParseStatus ParseBinaryNative(IntPtr source, nuint sourceLength,
        out IntPtr output, out nuint outputLength, out nuint errorOffset);

    [DllImport("dotruby_prism", EntryPoint = "dotruby_prism_parse_encoded", CallingConvention = CallingConvention.Cdecl)]
    private static extern ParseStatus ParseEncodedNative(IntPtr source, nuint sourceLength,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string encoding, int binary, int inMethod,
        out IntPtr output, out nuint outputLength, out nuint errorOffset, out IntPtr sourceEncoding);

    [DllImport("dotruby_prism", EntryPoint = "dotruby_prism_parse_scoped_encoded", CallingConvention = CallingConvention.Cdecl)]
    private static extern ParseStatus ParseScopedEncodedNative(IntPtr source, nuint sourceLength,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string encoding, int binary, IntPtr scopes, nuint scopesLength,
        out IntPtr output, out nuint outputLength, out nuint errorOffset, out IntPtr sourceEncoding);

    private delegate ParseStatus NativeParse(IntPtr source, nuint sourceLength,
        out IntPtr output, out nuint outputLength, out nuint errorOffset);

    [DllImport("dotruby_prism", EntryPoint = "dotruby_prism_free", CallingConvention = CallingConvention.Cdecl)]
    private static extern void FreeOutput(IntPtr output);

    private static string Parse(string source, Action<IntPtr, IntPtr, IntPtr> dumpTree)
    {
        var sourcePointer = IntPtr.Zero;
        var parser = IntPtr.Zero;
        var buffer = IntPtr.Zero;
        var rootNode = IntPtr.Zero;
        var parserInitialized = false;
        try
        {
            sourcePointer = Bindings.AllocateUtf8String(source, out var sourceLength);
            parser = Bindings.AllocateParser();
            buffer = Bindings.AllocateBuffer();
            Bindings.PmParserInit(parser, sourcePointer, sourceLength, IntPtr.Zero);
            parserInitialized = true;

            rootNode = Bindings.PmParse(parser);
            dumpTree(buffer, parser, rootNode);
            return Bindings.BufferToUtf8String(buffer);
        }
        finally
        {
            if (rootNode != IntPtr.Zero)
                Bindings.PmNodeDestroy(parser, rootNode);
            Bindings.FreeBuffer(buffer);
            if (parserInitialized)
                Bindings.PmParserFree(parser);
            Bindings.FreeNative(parser);
            Bindings.FreeUtf8String(sourcePointer);
        }
    }
}
