using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class KernelHashTests
{
    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits);
        Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("integer representations", """
            upper = (1 << 62) - 1
            lower = -(1 << 62)
            wide = (1 << 700) + 253
            separate = ((1 << 701) + 506) / 2
            puts [upper.hash.class, lower.hash.class, wide.hash.class, (-wide).hash.class].inspect
            puts [upper.hash == (upper - 1 + 1).hash, lower.hash == (lower + 1 - 1).hash].inspect
            puts [wide.equal?(separate), wide.hash == separate.hash, (-wide).hash == (-separate).hash].inspect
            puts [0.hash == (-1).hash, 1.hash == (1 << 32).hash].inspect
            n = (1 << 40) + 1
            h = Integer.sqrt(n*n)
            k = Integer.sqrt(n*n)
            puts [n == h, n.equal?(h), n.hash == h.hash, h.equal?(k), h.hash == k.hash].inspect
            """, """
            [Integer, Integer, Integer, Integer]
            [true, true]
            [false, true, true]
            [false, false]
            [true, false, false, false, true]
            """ + "\n"),
        ("object identity and arity", """
            class RecordForHash
              def set(value)
                @value = value
              end
              def object_id
                raise "called Ruby object_id"
              end
              def eql?(other)
                raise "called Ruby eql?"
              end
            end
            record = RecordForHash.new
            old = record.hash
            record.set(12)
            class << record
              def marker
                :marker
              end
            end
            puts [old.class, old == record.hash, old == record.hash { break :entered_block }].inspect
            puts [record.hash(**{}) == old, 7.hash(**{}) == 7.hash].inspect
            begin
              record.hash(:x, :y)
            rescue ArgumentError => error
              puts [error.class, error.message, error.message.encoding.name].inspect
            end
            begin
              7.hash(unknown: true)
            rescue ArgumentError => error
              puts [error.class, error.message, error.message.encoding.name].inspect
            end
            begin
              BasicObject.new.hash
            rescue NoMethodError => error
              puts error.class
            end
            """, """
            [Integer, true, true]
            [true, true]
            [ArgumentError, "wrong number of arguments (given 2, expected 0)", "ASCII-8BIT"]
            [ArgumentError, "wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            NoMethodError
            """ + "\n"),
        ("lookup and super", """
            object = Object.new
            native = object.hash
            class << object
              def hash
                super
              end
            end
            puts object.hash == native
            module Kernel
              def hash
                :kernel
              end
            end
            large = 1 << 100
            puts [object.hash, Object.new.hash, 7.hash, large.hash].inspect
            class Integer
              def hash
                [:integer, super]
              end
            end
            puts [7.hash, large.hash].inspect
            """, """
            true
            [:kernel, :kernel, :kernel, :kernel]
            [[:integer, :kernel], [:integer, :kernel]]
            """ + "\n"),
        ("arity error block", """
            class ArgumentError
              def initialize(message)
                begin
                  puts [message, yield].inspect
                rescue LocalJumpError
                  puts [message, :no_block].inspect
                end
                super("changed")
              end
            end

            def call_hash(receiver)
              receiver.hash(:extra) { :hash_block }
            rescue ArgumentError => error
              puts error.message
            end

            call_hash(3) { :caller_block }
            call_hash(Object.new)
            begin
              (1 << 99).hash(:extra)
            rescue ArgumentError => error
              puts error.message
            end
            """, """
            ["wrong number of arguments (given 1, expected 0)", :hash_block]
            changed
            ["wrong number of arguments (given 1, expected 0)", :hash_block]
            changed
            ["wrong number of arguments (given 1, expected 0)", :no_block]
            changed
            """ + "\n")
    ];
}
