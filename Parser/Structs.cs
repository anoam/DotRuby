using System.Runtime.InteropServices;

namespace Parser;

[StructLayout(LayoutKind.Sequential)]
internal struct PmBufferStruct
{
    public nuint Length;
    public nuint Capacity;
    public IntPtr Value;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PmStringStruct
{
    public IntPtr Source;
    public nuint Length;
    public int Type;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PmListStruct
{
    public nuint Size;
    public IntPtr Head;
    public IntPtr Tail;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PmIntegerStruct
{
    public nuint Length;
    public IntPtr Values;
    public uint Value;
    public byte Negative;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PmOptionsScopeStruct
{
    public nuint LocalsCount;
    public IntPtr Locals;
    public byte Forwarding;
}
