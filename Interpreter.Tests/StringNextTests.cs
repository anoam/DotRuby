using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringNextTests
{
    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits,
            name == "subclass" ? StringSubclassFixture.SetUpBinaryText : null);
        Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("dispatch", """
            def step(s)
              s.next { raise "unused" }
            end
            s = "z99"
            puts s.respond_to?(:next), step(s), s
            module Wrapped
              def next
                super + "!"
              end
            end
            class String
              prepend Wrapped
              def succ; :other; end
            end
            puts step(s), s.succ
            class << s
              def next; super + "?"; end
            end
            puts step(s), step("Z")
            """, """
            true
            aa00
            z99
            aa00!
            other
            aa00!?
            AA!
            """ + "\n"),
        ("bytes", """
            ["9Z99z99Z", "Ρ", "９９", "***", "\xff\xff".b, "\x7f".b, "\x7f".force_encoding("US-ASCII"), "\xff"].each do |s|
              r = s.next
              puts [r.bytes, r.encoding.name, r.ascii_only?, r.valid_encoding?, s.bytes].inspect
            end
            """, """
            [[49, 48, 65, 48, 48, 97, 48, 48, 65], "UTF-8", true, true, [57, 90, 57, 57, 122, 57, 57, 90]]
            [[206, 163], "UTF-8", false, true, [206, 161]]
            [[239, 188, 145, 239, 188, 144, 239, 188, 144], "UTF-8", false, true, [239, 188, 153, 239, 188, 153]]
            [[42, 42, 43], "UTF-8", true, true, [42, 42, 42]]
            [[1, 0, 0], "ASCII-8BIT", true, true, [255, 255]]
            [[128], "ASCII-8BIT", true, true, [127]]
            [[1, 0], "US-ASCII", true, true, [127]]
            [[1, 255], "UTF-8", false, false, [255]]
            """ + "\n"),
        ("fresh", """
            ["", "z", "z9"].each do |value|
              key = {value => 1}.keys[0]
              r = key.next
              puts [r.class, r.equal?(key), r.equal?(key.next)].inspect
              r << "!"
              puts [key, r].inspect
            end
            """, """
            [String, false, false]
            ["", "!"]
            [String, false, false]
            ["z", "aa!"]
            [String, false, false]
            ["z9", "aa0!"]
            """ + "\n"),
        ("subclass", """
            class Text
              def succ; raise "sent succ"; end
            end
            result = $text.next
            puts [$text.class, $text.bytes, result.class, result.bytes, result.encoding.name].inspect
            """, """
            [Text, [255, 0], String, [255, 1], "ASCII-8BIT"]
            """ + "\n"),
        ("binding", """
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts :none
                end
                super("bound")
              end
            end
            def invoke(*args)
              puts "A".next(*args) { :callee }
            rescue ArgumentError => error
              puts error.message
            end
            invoke(1) { :outer }
            invoke(1, 2)
            begin
              "a".next(x: 1) { :keyword }
            rescue ArgumentError => error
              puts error.message
            end
            puts "a".next(**{}) { raise "unused" }
            """, """
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            callee
            bound
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            callee
            bound
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            keyword
            bound
            b
            """ + "\n")
    ];
}
