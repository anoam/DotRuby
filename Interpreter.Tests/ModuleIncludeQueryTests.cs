using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ModuleIncludeQueryTests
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
        ("chain", """
            module Base
            end
            module Wrapper
            end
            module Layer
              include Base
            end
            class Parent
              include Layer
            end
            class Child < Parent
            end
            puts Child.include?(Base), Child.include?(Wrapper)
            Layer.prepend(Wrapper)
            puts Layer.include?(Layer), Layer.include?(Wrapper)
            puts Child.include?(Wrapper), Child.include?(Layer), Child.include?(Kernel)
            puts Rational.include?(Comparable), Comparable.include?(Comparable)
            """, """
            true
            false
            false
            true
            true
            true
            true
            true
            false
            """ + "\n"),
        ("dispatch", """
            module Item
              class << self
                def ==(other)
                  raise
                end
              end
            end
            class Host
              prepend Item
              class << self
                def ancestors
                  raise
                end
                def include?(target)
                  puts :wrapper
                  super(target)
                end
              end
            end
            puts Host.include?(Item) { raise }
            puts Host.include?(Enumerable)
            begin
              Item.include?
            rescue ArgumentError => error
              puts error.message, error.message.encoding.name
            end
            begin
              Item.include?(nil, Item)
            rescue ArgumentError => error
              puts error.message, error.message.encoding.name
            end
            """, """
            wrapper
            true
            wrapper
            false
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            """ + "\n"),
        ("invalid", """
            class É
              def class
                raise
              end
              def to_s
                raise
              end
            end
            class Tag
              class << self
                def to_s
                  "renamed"
                end
              end
            end
            [Object, nil, true, false, 1, :id, É.new, Tag.new].each do |target|
              begin
                Object.include?(target)
              rescue TypeError => error
                puts error.message, error.message.encoding.name
              end
            end
            """, """
            wrong argument type Class (expected Module)
            ASCII-8BIT
            wrong argument type nil (expected Module)
            ASCII-8BIT
            wrong argument type true (expected Module)
            ASCII-8BIT
            wrong argument type false (expected Module)
            ASCII-8BIT
            wrong argument type Integer (expected Module)
            ASCII-8BIT
            wrong argument type Symbol (expected Module)
            ASCII-8BIT
            wrong argument type É (expected Module)
            UTF-8
            wrong argument type renamed (expected Module)
            ASCII-8BIT
            """ + "\n")
    ];
}
