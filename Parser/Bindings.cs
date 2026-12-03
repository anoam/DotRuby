using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace Parser;

public static class Bindings
{
    private const string PrismLibraryName = "prism";
    private const string DefaultPrismLibraryPath = "/home/anoam/proj/c/libprism-src/build/libprism.so";

    // pm_parser_t and pm_options_t are opaque from the FFI perspective.
    // Keep a conservative headroom for forward compatibility.
    public const nuint ParserOpaqueAllocationSize = 4096;
    public const nuint OptionsOpaqueAllocationSize = 512;

    private static readonly Dictionary<nint, PmEncodingChangedCallbackNative> EncodingChangedCallbacks = new();
    private static readonly Dictionary<nint, PmOptionsShebangCallbackNative> ShebangCallbacks = new();

    static Bindings()
    {
        NativeLibrary.SetDllImportResolver(typeof(Bindings).Assembly, ResolvePrismLibrary);
    }

    public enum PmStringInitResult
    {
        Success = 0,
        ErrorGeneric = 1,
        ErrorDirectory = 2
    }

    public enum PmStringQuery
    {
        Error = -1,
        False = 0,
        True = 1
    }

    public enum PmPackVersion
    {
        V3_2_0 = 0
    }

    public enum PmPackVariant
    {
        Pack = 0,
        Unpack = 1
    }

    public enum PmPackType
    {
        Space = 0,
        Comment = 1,
        Integer = 2,
        Utf8 = 3,
        Ber = 4,
        Float = 5,
        StringSpacePadded = 6,
        StringNullPadded = 7,
        StringNullTerminated = 8,
        StringMsb = 9,
        StringLsb = 10,
        StringHexHigh = 11,
        StringHexLow = 12,
        StringUu = 13,
        StringMime = 14,
        StringBase64 = 15,
        StringFixed = 16,
        StringPointer = 17,
        Move = 18,
        Back = 19,
        Null = 20,
        End = 21
    }

    public enum PmPackSigned
    {
        Unsigned = 0,
        Signed = 1,
        SignedNa = 2
    }

    public enum PmPackEndian
    {
        AgnosticEndian = 0,
        LittleEndian = 1,
        BigEndian = 2,
        NativeEndian = 3,
        EndianNa = 4
    }

    public enum PmPackSize
    {
        Short = 0,
        Int = 1,
        Long = 2,
        LongLong = 3,
        Size8 = 4,
        Size16 = 5,
        Size32 = 6,
        Size64 = 7,
        SizeP = 8,
        SizeNa = 9
    }

    public enum PmPackLengthType
    {
        Fixed = 0,
        Max = 1,
        Relative = 2,
        Na = 3
    }

    public enum PmPackEncoding
    {
        Start = 0,
        Ascii8Bit = 1,
        UsAscii = 2,
        Utf8 = 3
    }

    public enum PmPackResult
    {
        Ok = 0,
        ErrorUnsupportedDirective = 1,
        ErrorUnknownDirective = 2,
        ErrorLengthTooBig = 3,
        ErrorBangNotAllowed = 4,
        ErrorDoubleEndian = 5
    }

    public delegate bool PmNodeVisitor(IntPtr node, IntPtr data);
    public delegate IntPtr PmParseStreamFgets(IntPtr destination, int size, IntPtr stream);
    public delegate int PmParseStreamFeof(IntPtr stream);
    public delegate void PmEncodingChangedCallback(IntPtr parser);
    public delegate void PmOptionsShebangCallback(IntPtr options, IntPtr source, nuint length, IntPtr data);
    public delegate void PmRegexpNameCallback(IntPtr name, IntPtr data);
    public delegate void PmRegexpErrorCallback(IntPtr start, IntPtr end, string message, IntPtr data);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate byte PmNodeVisitorNative(IntPtr node, IntPtr data);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr PmParseStreamFgetsNative(IntPtr destination, int size, IntPtr stream);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int PmParseStreamFeofNative(IntPtr stream);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void PmEncodingChangedCallbackNative(IntPtr parser);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void PmOptionsShebangCallbackNative(IntPtr options, IntPtr source, nuint length, IntPtr data);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void PmRegexpNameCallbackNative(IntPtr name, IntPtr data);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void PmRegexpErrorCallbackNative(IntPtr start, IntPtr end, IntPtr message, IntPtr data);

    public static string Version() => PtrToStringUtf8(PmVersionNative());
    public static nuint BufferSize() => PmBufferSizeofNative();
    public static nuint StringSize() => PmStringSizeofNative();

    public static unsafe IntPtr AllocateNative(nuint size) => (IntPtr) NativeMemory.AllocZeroed(size);

    public static unsafe void FreeNative(IntPtr pointer)
    {
        if (pointer == IntPtr.Zero)
        {
            return;
        }

        NativeMemory.Free((void*) pointer);
    }

    public static IntPtr AllocateUtf8String(string value, out nuint byteLength)
    {
        byteLength = (nuint) Encoding.UTF8.GetByteCount(value);
        return Marshal.StringToCoTaskMemUTF8(value);
    }

    public static void FreeUtf8String(IntPtr pointer)
    {
        if (pointer != IntPtr.Zero)
        {
            Marshal.FreeCoTaskMem(pointer);
        }
    }

    public static IntPtr AllocateParser() => AllocateNative(ParserOpaqueAllocationSize);
    public static IntPtr AllocateOptions() => AllocateNative(OptionsOpaqueAllocationSize);

    public static IntPtr AllocateBuffer()
    {
        var buffer = AllocateNative(BufferSize());
        if (!PmBufferInit(buffer))
        {
            FreeNative(buffer);
            throw new InvalidOperationException("pm_buffer_init failed.");
        }

        return buffer;
    }

    public static IntPtr AllocateString() => AllocateNative(StringSize());

    public static void FreeBuffer(IntPtr buffer)
    {
        if (buffer == IntPtr.Zero)
        {
            return;
        }

        PmBufferFree(buffer);
        FreeNative(buffer);
    }

    public static void FreeString(IntPtr str)
    {
        if (str == IntPtr.Zero)
        {
            return;
        }

        PmStringFree(str);
        FreeNative(str);
    }

    public static void FreeOptions(IntPtr options)
    {
        if (options == IntPtr.Zero)
        {
            return;
        }

        lock (ShebangCallbacks)
        {
            ShebangCallbacks.Remove(options);
        }

        PmOptionsFree(options);
        FreeNative(options);
    }

    public static void FreeParser(IntPtr parser)
    {
        if (parser == IntPtr.Zero)
        {
            return;
        }

        PmParserFree(parser);
        FreeNative(parser);
    }

    public static byte[] BufferToByteArray(IntPtr buffer)
    {
        var length = PmBufferLength(buffer);
        if (length == 0)
        {
            return [];
        }

        var source = PmBufferValue(buffer);
        var managedLength = checked((int) length);
        var destination = new byte[managedLength];
        Marshal.Copy(source, destination, 0, managedLength);
        return destination;
    }

    public static string BufferToUtf8String(IntPtr buffer)
    {
        var bytes = BufferToByteArray(buffer);
        return Encoding.UTF8.GetString(bytes);
    }

    public static void PmParserInit(IntPtr parser, IntPtr source, nuint size, IntPtr options)
    {
        PmParserInitNative(parser, source, size, options);
    }

    public static void PmParserRegisterEncodingChangedCallback(IntPtr parser, PmEncodingChangedCallback? callback)
    {
        PmEncodingChangedCallbackNative? nativeCallback = null;

        lock (EncodingChangedCallbacks)
        {
            EncodingChangedCallbacks.Remove(parser);

            if (callback is not null)
            {
                nativeCallback = callback.Invoke;
                EncodingChangedCallbacks[parser] = nativeCallback;
            }
        }

        PmParserRegisterEncodingChangedCallbackNative(parser, nativeCallback);
    }

    public static void PmParserFree(IntPtr parser)
    {
        if (parser == IntPtr.Zero)
        {
            return;
        }

        lock (EncodingChangedCallbacks)
        {
            EncodingChangedCallbacks.Remove(parser);
        }

        PmParserFreeNative(parser);
    }

    public static IntPtr PmParse(IntPtr parser) => PmParseNative(parser);

    public static IntPtr PmParseStream(
        IntPtr parser,
        IntPtr buffer,
        IntPtr stream,
        PmParseStreamFgets streamFgets,
        PmParseStreamFeof streamFeof,
        IntPtr options)
    {
        PmParseStreamFgetsNative getsNative = streamFgets.Invoke;
        PmParseStreamFeofNative feofNative = streamFeof.Invoke;
        var node = PmParseStreamNative(parser, buffer, stream, getsNative, feofNative, options);
        GC.KeepAlive(getsNative);
        GC.KeepAlive(feofNative);
        return node;
    }

    public static void PmSerializeParseStream(
        IntPtr buffer,
        IntPtr stream,
        PmParseStreamFgets streamFgets,
        PmParseStreamFeof streamFeof,
        string? data)
    {
        PmParseStreamFgetsNative getsNative = streamFgets.Invoke;
        PmParseStreamFeofNative feofNative = streamFeof.Invoke;
        PmSerializeParseStreamNative(buffer, stream, getsNative, feofNative, data);
        GC.KeepAlive(getsNative);
        GC.KeepAlive(feofNative);
    }

    public static void PmSerialize(IntPtr parser, IntPtr node, IntPtr buffer)
    {
        PmSerializeNative(parser, node, buffer);
    }

    public static void PmSerializeParse(IntPtr buffer, IntPtr source, nuint size, string? data)
    {
        PmSerializeParseNative(buffer, source, size, data);
    }

    public static void PmSerializeParseComments(IntPtr buffer, IntPtr source, nuint size, string? data)
    {
        PmSerializeParseCommentsNative(buffer, source, size, data);
    }

    public static void PmSerializeLex(IntPtr buffer, IntPtr source, nuint size, string? data)
    {
        PmSerializeLexNative(buffer, source, size, data);
    }

    public static void PmSerializeParseLex(IntPtr buffer, IntPtr source, nuint size, string? data)
    {
        PmSerializeParseLexNative(buffer, source, size, data);
    }

    public static bool PmParseSuccessP(IntPtr source, nuint size, string? data)
    {
        return ByteToBool(PmParseSuccessPNative(source, size, data));
    }

    public static bool ParseSuccess(string source, string? data = null)
    {
        var sourcePtr = AllocateUtf8String(source, out var sourceLength);
        try
        {
            return PmParseSuccessP(sourcePtr, sourceLength, data);
        }
        finally
        {
            FreeUtf8String(sourcePtr);
        }
    }

    public static byte[] SerializeParse(string source, string? data = null)
    {
        var sourcePtr = AllocateUtf8String(source, out var sourceLength);
        var buffer = AllocateBuffer();

        try
        {
            PmSerializeParse(buffer, sourcePtr, sourceLength, data);
            return BufferToByteArray(buffer);
        }
        finally
        {
            FreeBuffer(buffer);
            FreeUtf8String(sourcePtr);
        }
    }

    public static byte[] SerializeParseComments(string source, string? data = null)
    {
        var sourcePtr = AllocateUtf8String(source, out var sourceLength);
        var buffer = AllocateBuffer();

        try
        {
            PmSerializeParseComments(buffer, sourcePtr, sourceLength, data);
            return BufferToByteArray(buffer);
        }
        finally
        {
            FreeBuffer(buffer);
            FreeUtf8String(sourcePtr);
        }
    }

    public static byte[] SerializeLex(string source, string? data = null)
    {
        var sourcePtr = AllocateUtf8String(source, out var sourceLength);
        var buffer = AllocateBuffer();

        try
        {
            PmSerializeLex(buffer, sourcePtr, sourceLength, data);
            return BufferToByteArray(buffer);
        }
        finally
        {
            FreeBuffer(buffer);
            FreeUtf8String(sourcePtr);
        }
    }

    public static byte[] SerializeParseLex(string source, string? data = null)
    {
        var sourcePtr = AllocateUtf8String(source, out var sourceLength);
        var buffer = AllocateBuffer();

        try
        {
            PmSerializeParseLex(buffer, sourcePtr, sourceLength, data);
            return BufferToByteArray(buffer);
        }
        finally
        {
            FreeBuffer(buffer);
            FreeUtf8String(sourcePtr);
        }
    }

    public static string PmTokenTypeName(int tokenType) => PtrToStringUtf8(PmTokenTypeNameNative(tokenType));
    public static string TokenTypeName(int tokenType) => PmTokenTypeName(tokenType);

    public static void PmDumpJson(IntPtr buffer, IntPtr parser, IntPtr node)
    {
        PmDumpJsonNative(buffer, parser, node);
    }

    public static PmStringQuery PmStringQueryLocal(IntPtr source, nuint length, string? encodingName)
    {
        return PmStringQueryLocalNative(source, length, encodingName);
    }

    public static PmStringQuery PmStringQueryConstant(IntPtr source, nuint length, string? encodingName)
    {
        return PmStringQueryConstantNative(source, length, encodingName);
    }

    public static PmStringQuery PmStringQueryMethodName(IntPtr source, nuint length, string? encodingName)
    {
        return PmStringQueryMethodNameNative(source, length, encodingName);
    }

    public static PmStringQuery StringQueryLocal(string source, string? encodingName = "UTF-8")
    {
        var sourcePtr = AllocateUtf8String(source, out var sourceLength);
        try
        {
            return PmStringQueryLocal(sourcePtr, sourceLength, encodingName);
        }
        finally
        {
            FreeUtf8String(sourcePtr);
        }
    }

    public static PmStringQuery StringQueryConstant(string source, string? encodingName = "UTF-8")
    {
        var sourcePtr = AllocateUtf8String(source, out var sourceLength);
        try
        {
            return PmStringQueryConstant(sourcePtr, sourceLength, encodingName);
        }
        finally
        {
            FreeUtf8String(sourcePtr);
        }
    }

    public static PmStringQuery StringQueryMethodName(string source, string? encodingName = "UTF-8")
    {
        var sourcePtr = AllocateUtf8String(source, out var sourceLength);
        try
        {
            return PmStringQueryMethodName(sourcePtr, sourceLength, encodingName);
        }
        finally
        {
            FreeUtf8String(sourcePtr);
        }
    }

    public static void PmNodeDestroy(IntPtr parser, IntPtr node)
    {
        PmNodeDestroyNative(parser, node);
    }

    public static string PmNodeTypeToString(int nodeType) => PtrToStringUtf8(PmNodeTypeToStrNative(nodeType));

    public static void PmVisitNode(IntPtr node, PmNodeVisitor visitor, IntPtr data)
    {
        PmNodeVisitorNative nativeVisitor = (currentNode, userData) => BoolToByte(visitor(currentNode, userData));
        PmVisitNodeNative(node, nativeVisitor, data);
        GC.KeepAlive(nativeVisitor);
    }

    public static void PmVisitChildNodes(IntPtr node, PmNodeVisitor visitor, IntPtr data)
    {
        PmNodeVisitorNative nativeVisitor = (currentNode, userData) => BoolToByte(visitor(currentNode, userData));
        PmVisitChildNodesNative(node, nativeVisitor, data);
        GC.KeepAlive(nativeVisitor);
    }

    public static void PmPrettyprint(IntPtr outputBuffer, IntPtr parser, IntPtr node)
    {
        PmPrettyprintNative(outputBuffer, parser, node);
    }

    public static void PmRegexpParse(
        IntPtr parser,
        IntPtr source,
        nuint size,
        bool extendedMode,
        PmRegexpNameCallback? nameCallback,
        IntPtr nameData,
        PmRegexpErrorCallback? errorCallback,
        IntPtr errorData)
    {
        PmRegexpNameCallbackNative? nameNative = null;
        PmRegexpErrorCallbackNative? errorNative = null;

        if (nameCallback is not null)
        {
            nameNative = nameCallback.Invoke;
        }

        if (errorCallback is not null)
        {
            errorNative = (start, end, message, data) => errorCallback(start, end, PtrToStringUtf8(message), data);
        }

        PmRegexpParseNative(
            parser,
            source,
            size,
            BoolToByte(extendedMode),
            nameNative,
            nameData,
            errorNative,
            errorData);

        GC.KeepAlive(nameNative);
        GC.KeepAlive(errorNative);
    }

    public static void PmIntegerString(IntPtr buffer, IntPtr integer)
    {
        PmIntegerStringNative(buffer, integer);
    }

    public static void PmIntegerFree(IntPtr integer)
    {
        PmIntegerFreeNative(integer);
    }

    public static bool PmListEmptyP(IntPtr list)
    {
        return ByteToBool(PmListEmptyPNative(list));
    }

    public static nuint PmListSize(IntPtr list)
    {
        return PmListSizeNative(list);
    }

    public static void PmListFree(IntPtr list)
    {
        PmListFreeNative(list);
    }

    public static bool PmBufferInit(IntPtr buffer)
    {
        return ByteToBool(PmBufferInitNative(buffer));
    }

    public static IntPtr PmBufferValue(IntPtr buffer) => PmBufferValueNative(buffer);
    public static nuint PmBufferLength(IntPtr buffer) => PmBufferLengthNative(buffer);

    public static void PmBufferFree(IntPtr buffer)
    {
        PmBufferFreeNative(buffer);
    }

    public static PmStringInitResult PmStringMappedInit(IntPtr str, string filepath)
    {
        return PmStringMappedInitNative(str, filepath);
    }

    public static PmStringInitResult PmStringFileInit(IntPtr str, string filepath)
    {
        return PmStringFileInitNative(str, filepath);
    }

    public static nuint PmStringLength(IntPtr str)
    {
        return PmStringLengthNative(str);
    }

    public static IntPtr PmStringSource(IntPtr str)
    {
        return PmStringSourceNative(str);
    }

    public static void PmStringFree(IntPtr str)
    {
        PmStringFreeNative(str);
    }

    public static void PmOptionsShebangCallbackSet(IntPtr options, PmOptionsShebangCallback? callback, IntPtr callbackData)
    {
        PmOptionsShebangCallbackNative? nativeCallback = null;

        lock (ShebangCallbacks)
        {
            ShebangCallbacks.Remove(options);

            if (callback is not null)
            {
                nativeCallback = callback.Invoke;
                ShebangCallbacks[options] = nativeCallback;
            }
        }

        PmOptionsShebangCallbackSetNative(options, nativeCallback, callbackData);
    }

    public static void PmOptionsFilepathSet(IntPtr options, string filepath)
    {
        PmOptionsFilepathSetNative(options, filepath);
    }

    public static void PmOptionsLineSet(IntPtr options, int line)
    {
        PmOptionsLineSetNative(options, line);
    }

    public static void PmOptionsEncodingSet(IntPtr options, string encoding)
    {
        PmOptionsEncodingSetNative(options, encoding);
    }

    public static void PmOptionsEncodingLockedSet(IntPtr options, bool encodingLocked)
    {
        PmOptionsEncodingLockedSetNative(options, BoolToByte(encodingLocked));
    }

    public static void PmOptionsFrozenStringLiteralSet(IntPtr options, bool frozenStringLiteral)
    {
        PmOptionsFrozenStringLiteralSetNative(options, BoolToByte(frozenStringLiteral));
    }

    public static void PmOptionsCommandLineSet(IntPtr options, byte commandLine)
    {
        PmOptionsCommandLineSetNative(options, commandLine);
    }

    public static bool PmOptionsVersionSet(IntPtr options, string? version)
    {
        var length = version is null ? 0u : (nuint) Encoding.UTF8.GetByteCount(version);
        return ByteToBool(PmOptionsVersionSetNative(options, version, length));
    }

    public static void PmOptionsMainScriptSet(IntPtr options, bool mainScript)
    {
        PmOptionsMainScriptSetNative(options, BoolToByte(mainScript));
    }

    public static void PmOptionsPartialScriptSet(IntPtr options, bool partialScript)
    {
        PmOptionsPartialScriptSetNative(options, BoolToByte(partialScript));
    }

    public static void PmOptionsFreezeSet(IntPtr options, bool freeze)
    {
        PmOptionsFreezeSetNative(options, BoolToByte(freeze));
    }

    public static bool PmOptionsScopesInit(IntPtr options, nuint scopesCount)
    {
        return ByteToBool(PmOptionsScopesInitNative(options, scopesCount));
    }

    public static IntPtr PmOptionsScopeGet(IntPtr options, nuint index)
    {
        return PmOptionsScopeGetNative(options, index);
    }

    public static bool PmOptionsScopeInit(IntPtr scope, nuint localsCount)
    {
        return ByteToBool(PmOptionsScopeInitNative(scope, localsCount));
    }

    public static IntPtr PmOptionsScopeLocalGet(IntPtr scope, nuint index)
    {
        return PmOptionsScopeLocalGetNative(scope, index);
    }

    public static void PmOptionsScopeForwardingSet(IntPtr scope, byte forwarding)
    {
        PmOptionsScopeForwardingSetNative(scope, forwarding);
    }

    public static void PmOptionsFree(IntPtr options)
    {
        if (options == IntPtr.Zero)
        {
            return;
        }

        lock (ShebangCallbacks)
        {
            ShebangCallbacks.Remove(options);
        }

        PmOptionsFreeNative(options);
    }

    public static PmPackResult PmPackParse(
        PmPackVariant variant,
        ref IntPtr format,
        IntPtr formatEnd,
        out PmPackType type,
        out PmPackSigned signedType,
        out PmPackEndian endian,
        out PmPackSize size,
        out PmPackLengthType lengthType,
        out ulong length,
        ref PmPackEncoding encoding)
    {
        return PmPackParseNative(
            variant,
            ref format,
            formatEnd,
            out type,
            out signedType,
            out endian,
            out size,
            out lengthType,
            out length,
            ref encoding);
    }

    public static nuint PmSizeToNative(PmPackSize size)
    {
        return PmSizeToNativeNative(size);
    }

    private static bool ByteToBool(byte value) => value != 0;
    private static byte BoolToByte(bool value) => value ? (byte) 1 : (byte) 0;

    private static string PtrToStringUtf8(IntPtr pointer) => Marshal.PtrToStringUTF8(pointer) ?? string.Empty;

    private static IntPtr ResolvePrismLibrary(string libraryName, Assembly _, DllImportSearchPath? __)
    {
        if (!string.Equals(libraryName, PrismLibraryName, StringComparison.Ordinal))
        {
            return IntPtr.Zero;
        }

        var envPath = Environment.GetEnvironmentVariable("PRISM_LIB_PATH");
        if (!string.IsNullOrWhiteSpace(envPath) && NativeLibrary.TryLoad(envPath, out var fromEnv))
        {
            return fromEnv;
        }

        if (NativeLibrary.TryLoad(DefaultPrismLibraryPath, out var fromDefaultPath))
        {
            return fromDefaultPath;
        }

        return IntPtr.Zero;
    }

    [DllImport(PrismLibraryName, EntryPoint = "pm_version", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr PmVersionNative();

    [DllImport(PrismLibraryName, EntryPoint = "pm_buffer_sizeof", CallingConvention = CallingConvention.Cdecl)]
    private static extern nuint PmBufferSizeofNative();

    [DllImport(PrismLibraryName, EntryPoint = "pm_string_sizeof", CallingConvention = CallingConvention.Cdecl)]
    private static extern nuint PmStringSizeofNative();

    [DllImport(PrismLibraryName, EntryPoint = "pm_parser_init", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmParserInitNative(IntPtr parser, IntPtr source, nuint size, IntPtr options);

    [DllImport(PrismLibraryName, EntryPoint = "pm_parser_register_encoding_changed_callback", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmParserRegisterEncodingChangedCallbackNative(IntPtr parser, PmEncodingChangedCallbackNative? callback);

    [DllImport(PrismLibraryName, EntryPoint = "pm_parser_free", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmParserFreeNative(IntPtr parser);

    [DllImport(PrismLibraryName, EntryPoint = "pm_parse", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr PmParseNative(IntPtr parser);

    [DllImport(PrismLibraryName, EntryPoint = "pm_parse_stream", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr PmParseStreamNative(
        IntPtr parser,
        IntPtr buffer,
        IntPtr stream,
        PmParseStreamFgetsNative? streamFgets,
        PmParseStreamFeofNative? streamFeof,
        IntPtr options);

    [DllImport(PrismLibraryName, EntryPoint = "pm_serialize_parse_stream", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmSerializeParseStreamNative(
        IntPtr buffer,
        IntPtr stream,
        PmParseStreamFgetsNative? streamFgets,
        PmParseStreamFeofNative? streamFeof,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? data);

    [DllImport(PrismLibraryName, EntryPoint = "pm_serialize", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmSerializeNative(IntPtr parser, IntPtr node, IntPtr buffer);

    [DllImport(PrismLibraryName, EntryPoint = "pm_serialize_parse", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmSerializeParseNative(
        IntPtr buffer,
        IntPtr source,
        nuint size,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? data);

    [DllImport(PrismLibraryName, EntryPoint = "pm_serialize_parse_comments", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmSerializeParseCommentsNative(
        IntPtr buffer,
        IntPtr source,
        nuint size,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? data);

    [DllImport(PrismLibraryName, EntryPoint = "pm_serialize_lex", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmSerializeLexNative(
        IntPtr buffer,
        IntPtr source,
        nuint size,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? data);

    [DllImport(PrismLibraryName, EntryPoint = "pm_serialize_parse_lex", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmSerializeParseLexNative(
        IntPtr buffer,
        IntPtr source,
        nuint size,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? data);

    [DllImport(PrismLibraryName, EntryPoint = "pm_parse_success_p", CallingConvention = CallingConvention.Cdecl)]
    private static extern byte PmParseSuccessPNative(
        IntPtr source,
        nuint size,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? data);

    [DllImport(PrismLibraryName, EntryPoint = "pm_token_type_name", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr PmTokenTypeNameNative(int tokenType);

    [DllImport(PrismLibraryName, EntryPoint = "pm_dump_json", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmDumpJsonNative(IntPtr buffer, IntPtr parser, IntPtr node);

    [DllImport(PrismLibraryName, EntryPoint = "pm_string_query_local", CallingConvention = CallingConvention.Cdecl)]
    private static extern PmStringQuery PmStringQueryLocalNative(
        IntPtr source,
        nuint length,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? encodingName);

    [DllImport(PrismLibraryName, EntryPoint = "pm_string_query_constant", CallingConvention = CallingConvention.Cdecl)]
    private static extern PmStringQuery PmStringQueryConstantNative(
        IntPtr source,
        nuint length,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? encodingName);

    [DllImport(PrismLibraryName, EntryPoint = "pm_string_query_method_name", CallingConvention = CallingConvention.Cdecl)]
    private static extern PmStringQuery PmStringQueryMethodNameNative(
        IntPtr source,
        nuint length,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? encodingName);

    [DllImport(PrismLibraryName, EntryPoint = "pm_node_destroy", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmNodeDestroyNative(IntPtr parser, IntPtr node);

    [DllImport(PrismLibraryName, EntryPoint = "pm_node_type_to_str", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr PmNodeTypeToStrNative(int nodeType);

    [DllImport(PrismLibraryName, EntryPoint = "pm_visit_node", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmVisitNodeNative(IntPtr node, PmNodeVisitorNative visitor, IntPtr data);

    [DllImport(PrismLibraryName, EntryPoint = "pm_visit_child_nodes", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmVisitChildNodesNative(IntPtr node, PmNodeVisitorNative visitor, IntPtr data);

    [DllImport(PrismLibraryName, EntryPoint = "pm_prettyprint", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmPrettyprintNative(IntPtr outputBuffer, IntPtr parser, IntPtr node);

    [DllImport(PrismLibraryName, EntryPoint = "pm_regexp_parse", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmRegexpParseNative(
        IntPtr parser,
        IntPtr source,
        nuint size,
        byte extendedMode,
        PmRegexpNameCallbackNative? nameCallback,
        IntPtr nameData,
        PmRegexpErrorCallbackNative? errorCallback,
        IntPtr errorData);

    [DllImport(PrismLibraryName, EntryPoint = "pm_integer_string", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmIntegerStringNative(IntPtr buffer, IntPtr integer);

    [DllImport(PrismLibraryName, EntryPoint = "pm_integer_free", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmIntegerFreeNative(IntPtr integer);

    [DllImport(PrismLibraryName, EntryPoint = "pm_list_empty_p", CallingConvention = CallingConvention.Cdecl)]
    private static extern byte PmListEmptyPNative(IntPtr list);

    [DllImport(PrismLibraryName, EntryPoint = "pm_list_size", CallingConvention = CallingConvention.Cdecl)]
    private static extern nuint PmListSizeNative(IntPtr list);

    [DllImport(PrismLibraryName, EntryPoint = "pm_list_free", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmListFreeNative(IntPtr list);

    [DllImport(PrismLibraryName, EntryPoint = "pm_string_mapped_init", CallingConvention = CallingConvention.Cdecl)]
    private static extern PmStringInitResult PmStringMappedInitNative(IntPtr str, [MarshalAs(UnmanagedType.LPUTF8Str)] string filepath);

    [DllImport(PrismLibraryName, EntryPoint = "pm_string_file_init", CallingConvention = CallingConvention.Cdecl)]
    private static extern PmStringInitResult PmStringFileInitNative(IntPtr str, [MarshalAs(UnmanagedType.LPUTF8Str)] string filepath);

    [DllImport(PrismLibraryName, EntryPoint = "pm_string_length", CallingConvention = CallingConvention.Cdecl)]
    private static extern nuint PmStringLengthNative(IntPtr str);

    [DllImport(PrismLibraryName, EntryPoint = "pm_string_source", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr PmStringSourceNative(IntPtr str);

    [DllImport(PrismLibraryName, EntryPoint = "pm_string_free", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmStringFreeNative(IntPtr str);

    [DllImport(PrismLibraryName, EntryPoint = "pm_buffer_init", CallingConvention = CallingConvention.Cdecl)]
    private static extern byte PmBufferInitNative(IntPtr buffer);

    [DllImport(PrismLibraryName, EntryPoint = "pm_buffer_value", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr PmBufferValueNative(IntPtr buffer);

    [DllImport(PrismLibraryName, EntryPoint = "pm_buffer_length", CallingConvention = CallingConvention.Cdecl)]
    private static extern nuint PmBufferLengthNative(IntPtr buffer);

    [DllImport(PrismLibraryName, EntryPoint = "pm_buffer_free", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmBufferFreeNative(IntPtr buffer);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_shebang_callback_set", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmOptionsShebangCallbackSetNative(
        IntPtr options,
        PmOptionsShebangCallbackNative? shebangCallback,
        IntPtr shebangCallbackData);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_filepath_set", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmOptionsFilepathSetNative(IntPtr options, [MarshalAs(UnmanagedType.LPUTF8Str)] string filepath);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_line_set", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmOptionsLineSetNative(IntPtr options, int line);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_encoding_set", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmOptionsEncodingSetNative(IntPtr options, [MarshalAs(UnmanagedType.LPUTF8Str)] string encoding);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_encoding_locked_set", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmOptionsEncodingLockedSetNative(IntPtr options, byte encodingLocked);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_frozen_string_literal_set", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmOptionsFrozenStringLiteralSetNative(IntPtr options, byte frozenStringLiteral);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_command_line_set", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmOptionsCommandLineSetNative(IntPtr options, byte commandLine);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_version_set", CallingConvention = CallingConvention.Cdecl)]
    private static extern byte PmOptionsVersionSetNative(
        IntPtr options,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? version,
        nuint length);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_main_script_set", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmOptionsMainScriptSetNative(IntPtr options, byte mainScript);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_partial_script_set", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmOptionsPartialScriptSetNative(IntPtr options, byte partialScript);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_freeze_set", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmOptionsFreezeSetNative(IntPtr options, byte freeze);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_scopes_init", CallingConvention = CallingConvention.Cdecl)]
    private static extern byte PmOptionsScopesInitNative(IntPtr options, nuint scopesCount);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_scope_get", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr PmOptionsScopeGetNative(IntPtr options, nuint index);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_scope_init", CallingConvention = CallingConvention.Cdecl)]
    private static extern byte PmOptionsScopeInitNative(IntPtr scope, nuint localsCount);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_scope_local_get", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr PmOptionsScopeLocalGetNative(IntPtr scope, nuint index);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_scope_forwarding_set", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmOptionsScopeForwardingSetNative(IntPtr scope, byte forwarding);

    [DllImport(PrismLibraryName, EntryPoint = "pm_options_free", CallingConvention = CallingConvention.Cdecl)]
    private static extern void PmOptionsFreeNative(IntPtr options);

    [DllImport(PrismLibraryName, EntryPoint = "pm_pack_parse", CallingConvention = CallingConvention.Cdecl)]
    private static extern PmPackResult PmPackParseNative(
        PmPackVariant variant,
        ref IntPtr format,
        IntPtr formatEnd,
        out PmPackType type,
        out PmPackSigned signedType,
        out PmPackEndian endian,
        out PmPackSize size,
        out PmPackLengthType lengthType,
        out ulong length,
        ref PmPackEncoding encoding);

    [DllImport(PrismLibraryName, EntryPoint = "pm_size_to_native", CallingConvention = CallingConvention.Cdecl)]
    private static extern nuint PmSizeToNativeNative(PmPackSize size);
}
