using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace DotRuby.Interpreter;

internal sealed class PrismBinaryReader(byte[] data, byte[] source)
{
    private int position;
    private int poolOffset;
    private string?[] constants = [];
    public RubyEncodingKind SourceEncoding { get; private set; } = RubyEncodingKind.Utf8;

    public PrismAstNode Read()
    {
        if (!BitConverter.IsLittleEndian || !Take(9).SequenceEqual("PRISM\x01\x06\0\0"u8))
            throw new InvalidDataException("Expected full Prism binary AST version 1.6.0 on a little-endian host.");

        SkipMetadata();
        poolOffset = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(Take(4)));
        var count = Count();
        if (poolOffset < position || poolOffset > data.Length || count > (data.Length - poolOffset) / 8)
            throw new InvalidDataException("Invalid Prism constant pool.");

        constants = new string?[count];
        var root = Node(capture: true, depth: 0);
        if (position != poolOffset || root?.Kind != "ProgramNode")
            throw new InvalidDataException("Invalid Prism program tree.");

        return root;
    }

    private void SkipMetadata()
    {
        SourceEncoding = ParseEncoding(Encoding.ASCII.GetString(Take(Count())));
        VarUInt(); // Zig-zag encoded start line.
        for (int i = 0, count = Count(); i < count; i++)
            VarUInt();
        for (int i = 0, count = Count(); i < count; i++)
        {
            Byte();
            SkipLocation();
        }
        for (int i = 0, count = Count(); i < count; i++)
        {
            SkipLocation();
            SkipLocation();
        }
        if (Byte() != 0)
            SkipLocation();
        SkipDiagnostics();
        SkipDiagnostics();
    }

    private void SkipDiagnostics()
    {
        for (int i = 0, count = Count(); i < count; i++)
        {
            VarUInt();
            Take(Count());
            SkipLocation();
            Byte();
        }
    }

    private static RubyEncodingKind ParseEncoding(string name) => name.ToUpperInvariant() switch
    {
        "UTF-8" or "UTF8" => RubyEncodingKind.Utf8,
        "US-ASCII" or "US_ASCII" => RubyEncodingKind.UsAscii,
        "ASCII-8BIT" or "ASCII_8BIT" or "BINARY" => RubyEncodingKind.Ascii8Bit,
        _ => throw new RubyExecutionException("Only UTF-8, US-ASCII, and ASCII-8BIT source encodings are supported.")
    };

    private PrismAstNode? Node(bool capture, int depth)
    {
        if (depth > 512)
            throw new InvalidDataException("Prism AST nesting exceeds the supported depth.");

        var kind = Byte();
        if (kind >= PrismLayouts.Nodes.Length || PrismLayouts.Nodes[kind] is not { } layout)
            throw new InvalidDataException($"Unknown Prism node ID {kind}.");

        VarUInt(); // Node ID.
        var offset = Count();
        VarUInt(); // Source length.
        if (layout.Kind == "DefNode")
            Take(4); // Serialized subtree length, before the flags.

        var flags = VarUInt();
        var fields = capture && layout.Supported ? new object?[layout.Fields.Length] : [];
        for (var i = 0; i < layout.Fields.Length; i++)
        {
            var field = layout.Fields[i];
            var keep = fields.Length != 0 && field.Length > 1;
            var value = Field(field[0], keep, depth + 1);
            if (keep)
                fields[i] = value;
        }
        return capture ? new PrismAstNode(layout, offset, flags, fields) : null;
    }

    private object? Field(char kind, bool keep, int depth)
    {
        switch (kind)
        {
            case 'n': return Node(keep, depth);
            case 'O': return Peek() == 0 ? SkipByte() : Node(keep, depth);
            case 'A':
            {
                var count = Count();
                var nodes = keep ? new PrismAstNode[count] : null;
                for (var i = 0; i < count; i++)
                {
                    var node = Node(keep, depth);
                    if (nodes is not null)
                        nodes[i] = node!;
                }
                return nodes;
            }
            case 'C':
            {
                var count = Count();
                var names = keep ? new string[count] : null;
                for (var i = 0; i < count; i++)
                {
                    var id = Count();
                    if (names is not null)
                        names[i] = Constant(id);
                }
                return names;
            }
            case 'c':
            {
                var id = Count();
                return keep && id != 0 ? Constant(id) : null;
            }
            case 'v':
            case 'b':
            {
                var number = kind == 'v' ? Count() : Byte();
                return keep ? number : null;
            }
            case 's':
            {
                var storage = Byte();
                var bytes = storage switch
                {
                    1 => Slice(source, Count(), Count()),
                    2 => Take(Count()),
                    _ => throw new InvalidDataException($"Unknown Prism string storage {storage}.")
                };
                return keep ? Encoding.Latin1.GetString(bytes) : null;
            }
            case 'i':
            {
                var negative = Byte() != 0;
                var limbs = Count();
                if (!keep)
                {
                    for (var i = 0; i < limbs; i++)
                        VarUInt();
                    return null;
                }
                if (limbs == 1)
                {
                    var value = new BigInteger(VarUInt());
                    return negative ? -value : value;
                }
                var bytes = new byte[checked(limbs * 4)];
                for (var i = 0; i < limbs; i++)
                    BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4, 4), VarUInt());
                var integer = new BigInteger(bytes, isUnsigned: true);
                return negative ? -integer : integer;
            }
            case 'L':
                if (Byte() == 0)
                    return null;
                goto case 'l';
            case 'l':
                if (keep)
                {
                    var offset = Count();
                    VarUInt(); // Source length.
                    return offset;
                }
                SkipLocation();
                break;
            case 'f':
            {
                var value = BitConverter.ToDouble(Take(sizeof(double)));
                return keep ? value : null;
            }
            case 'd':
                break;
            default:
                throw new InvalidDataException($"Unknown Prism field kind '{kind}'.");
        }
        return null;
    }

    private object? SkipByte()
    {
        Byte();
        return null;
    }

    private string Constant(int id)
    {
        if (id <= 0 || id > constants.Length)
            throw new InvalidDataException($"Invalid Prism constant ID {id}.");

        ref var value = ref constants[id - 1];
        if (value is not null)
            return value;
        var entry = data.AsSpan(poolOffset + (id - 1) * 8, 8);
        var offset = BinaryPrimitives.ReadUInt32LittleEndian(entry);
        var length = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(entry[4..]));
        var buffer = (offset & 0x80000000u) == 0 ? source : data;
        return value = Encoding.Latin1.GetString(Slice(buffer, (int)(offset & 0x7fffffffu), length));
    }

    private void SkipLocation()
    {
        VarUInt();
        VarUInt();
    }

    private int Count() => checked((int)VarUInt());

    private uint VarUInt()
    {
        uint value = 0;
        for (var shift = 0; shift <= 28; shift += 7)
        {
            var next = Byte();
            if (shift == 28 && next > 15)
                break;
            value |= (uint)(next & 127) << shift;
            if (next < 128)
                return value;
        }
        throw new InvalidDataException("Invalid Prism variable-length integer.");
    }

    private byte Peek() => Slice(data, position, 1)[0];
    private byte Byte() => Take(1)[0];

    private ReadOnlySpan<byte> Take(int length)
    {
        var bytes = Slice(data, position, length);
        position += length;
        return bytes;
    }

    private static ReadOnlySpan<byte> Slice(byte[] buffer, int offset, int length)
    {
        if (offset < 0 || length < 0 || offset > buffer.Length || length > buffer.Length - offset)
            throw new InvalidDataException("Truncated Prism binary AST.");
        return buffer.AsSpan(offset, length);
    }
}
