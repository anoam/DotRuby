using System.Runtime.InteropServices;

namespace Parser;

public static class Parsing
{
    public static string Parse(string source) => Parse(source, Bindings.PmPrettyprint);

    public static string ParseJson(string source) => Parse(source, Bindings.PmDumpJson);

    public static string ParseJsonChecked(string source) =>
        ParseChecked(source, ParseJsonNative, static (output, length) => Marshal.PtrToStringUTF8(output, length)!);

    public static byte[] ParseBinaryChecked(string source) =>
        ParseChecked(source, ParseBinaryNative, static (output, length) =>
        {
            var bytes = new byte[length];
            Marshal.Copy(output, bytes, 0, length);
            return bytes;
        });

    private static T ParseChecked<T>(string source, NativeParse parse, Func<IntPtr, int, T> read)
    {
        var sourcePointer = Bindings.AllocateUtf8String(source, out var sourceLength);
        var output = IntPtr.Zero;
        try
        {
            var status = parse(sourcePointer, sourceLength, out output, out var outputLength,
                out var errorOffset);
            if (status == ParseStatus.OutOfMemory)
                throw new OutOfMemoryException("Could not allocate a Prism output buffer.");

            var length = checked((int)outputLength);
            return status switch
            {
                ParseStatus.Ok => read(output, length),
                ParseStatus.SyntaxError => throw new PrismSyntaxException(Marshal.PtrToStringUTF8(output, length)!, checked((int)errorOffset)),
                _ => throw new InvalidOperationException($"Unexpected Prism parse status: {status}.")
            };
        }
        finally
        {
            if (output != IntPtr.Zero)
                FreeOutput(output);
            Bindings.FreeUtf8String(sourcePointer);
        }
    }

    private enum ParseStatus
    {
        Ok,
        SyntaxError,
        OutOfMemory
    }

    [DllImport("dotruby_prism", EntryPoint = "dotruby_prism_parse_json", CallingConvention = CallingConvention.Cdecl)]
    private static extern ParseStatus ParseJsonNative(IntPtr source, nuint sourceLength,
        out IntPtr output, out nuint outputLength, out nuint errorOffset);

    [DllImport("dotruby_prism", EntryPoint = "dotruby_prism_parse_binary", CallingConvention = CallingConvention.Cdecl)]
    private static extern ParseStatus ParseBinaryNative(IntPtr source, nuint sourceLength,
        out IntPtr output, out nuint outputLength, out nuint errorOffset);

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
