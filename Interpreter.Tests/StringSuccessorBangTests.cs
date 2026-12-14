using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringSuccessorBangTests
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
            def advance(s)
              s.next! { raise "unused" }
            end
            s = "z99"
            puts s.respond_to?(:succ!), s.respond_to?(:next!)
            class String
              def succ; raise "sent succ"; end
              def next; raise "sent next"; end
            end
            puts s.succ!.equal?(s), s, advance(s).equal?(s), s
            module Wrapped
              def next!
                puts :wrapper
                super
              end
            end
            class String
              prepend Wrapped
              def succ!; :replacement; end
            end
            puts s.succ!, advance(s).equal?(s), s
            class << s
              def next!; :local; end
            end
            puts advance(s), advance("9"), s
            """, """
            true
            true
            true
            aa01
            true
            aa01
            wrapper
            replacement
            true
            aa02
            wrapper
            local
            10
            aa02
            """ + "\n"),
        ("bytes", """
            ["", "Z/[]ZZZ9999", "Ρ", "９９", "***", "\xff", "\x7f".force_encoding("US-ASCII"), "\x7f".b, "\x00\xff\xff".b].each do |s|
              r = s.succ
              puts [r.bytes, r.ascii_only?, s.succ!.equal?(s), s.bytes, s.ascii_only?, s.valid_encoding?, s.encoding.name].inspect
              puts [s.next!.equal?(s), s.bytes, s.ascii_only?, s.valid_encoding?].inspect
            end
            """, """
            [[], true, true, [], true, true, "UTF-8"]
            [true, [], true, true]
            [[65, 65, 47, 91, 93, 65, 65, 65, 48, 48, 48, 48], true, true, [65, 65, 47, 91, 93, 65, 65, 65, 48, 48, 48, 48], true, true, "UTF-8"]
            [true, [65, 65, 47, 91, 93, 65, 65, 65, 48, 48, 48, 49], true, true]
            [[206, 163], false, true, [206, 163], false, true, "UTF-8"]
            [true, [206, 164], false, true]
            [[239, 188, 145, 239, 188, 144, 239, 188, 144], false, true, [239, 188, 145, 239, 188, 144, 239, 188, 144], false, true, "UTF-8"]
            [true, [239, 188, 145, 239, 188, 144, 239, 188, 145], false, true]
            [[42, 42, 43], true, true, [42, 42, 43], true, true, "UTF-8"]
            [true, [42, 42, 44], true, true]
            [[1, 255], false, true, [1, 255], false, false, "UTF-8"]
            [true, [2, 255], false, false]
            [[1, 0], true, true, [1, 0], true, true, "US-ASCII"]
            [true, [1, 1], true, true]
            [[128], true, true, [128], false, true, "ASCII-8BIT"]
            [true, [129], false, true]
            [[1, 0, 0], false, true, [1, 0, 0], true, true, "ASCII-8BIT"]
            [true, [1, 0, 1], true, true]
            """ + "\n"),
        ("snapshots", """
            [615, 616, 800].each do |n|
              s = "z" * n
              class << s
                def mark
                  @mark = 42
                end
                def read
                  @mark
                end
              end
              s.mark
              key = {s => 1}.keys[0]
              b = s.b
              copy = "".replace(s)
              tail = s.byteslice(1, n - 1)
              puts [s.next!.equal?(s), s == "a" * (n + 1), s.read, key == "z" * n, copy == key, b == key].inspect
              puts [tail.succ!.equal?(tail), tail == "a" * n, copy == key, b == key, key == "z" * n].inspect
              puts [s.succ!.equal?(s), s.bytesize, s.getbyte(n), s.read, tail == "a" * n].inspect
            end
            """, """
            [true, true, 42, true, true, true]
            [true, true, true, true, true]
            [true, 616, 98, 42, true]
            [true, true, 42, true, true, true]
            [true, true, true, true, true]
            [true, 617, 98, 42, true]
            [true, true, 42, true, true, true]
            [true, true, true, true, true]
            [true, 801, 98, 42, true]
            """ + "\n"),
        ("subclass", """
            class Text
              def next!; super; end
              def succ; raise "sent succ"; end
            end
            puts [$text.succ!.equal?($text), $text.class, $text.bytes, $text.encoding.name].inspect
            puts [$text.next!.equal?($text), $text.class, $text.bytes, $text.encoding.name].inspect
            """, """
            [true, Text, [255, 1], "ASCII-8BIT"]
            [true, Text, [255, 2], "ASCII-8BIT"]
            """ + "\n"),
        ("binding", """
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name, yield
                super("bound")
              end
            end
            def invoke(s)
              s.succ!(1, 2) { :callee }
            rescue ArgumentError => error
              puts error.message
            end
            key = {"" => 1}.keys[0]
            invoke(key) { :outer }
            begin
              key.next!(x: 1) { :keyword }
            rescue ArgumentError => error
              puts error.message
            end
            puts "a".succ!(**{}) { raise "unused" }, "b".next!(**{}) { raise "unused" }
            """, """
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            callee
            bound
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            keyword
            bound
            b
            c
            """ + "\n"),
        ("frozen", """
            ["", "é", "\xff\n".b].each do |s|
              key = {s => 1}.keys[0]
              begin
                key.succ! { raise "unused" }
              rescue FrozenError => e
                puts e.message, e.message.encoding.name
              end
              begin
                key.next!
              rescue FrozenError => e
                puts e.message, e.message.encoding.name, key == s
              end
            end
            """, """
            can't modify frozen String: ""
            ASCII-8BIT
            can't modify frozen String: ""
            ASCII-8BIT
            true
            can't modify frozen String: "é"
            UTF-8
            can't modify frozen String: "é"
            UTF-8
            true
            can't modify frozen String: "\xFF\n"
            ASCII-8BIT
            can't modify frozen String: "\xFF\n"
            ASCII-8BIT
            true
            """ + "\n"),
        ("initializer", """
            class FrozenError
              def initialize(text)
                $prefix = text
                puts text.bytesize, text.encoding.name
                puts yield
                super("bound")
              end
            end
            key = {"z"=>1}.keys[0]
            class String
              def inspect
                puts :inspect
                "é"
              end
            end
            begin
              key.succ! { :first }
            rescue FrozenError => e
              puts e.message, $prefix, $prefix.encoding.name
            end
            begin
              key.next! { :second }
            rescue FrozenError => e
              puts e.message, $prefix, $prefix.encoding.name
            end
            """, """
            28
            ASCII-8BIT
            first
            inspect
            bound
            can't modify frozen String: é
            UTF-8
            28
            ASCII-8BIT
            second
            inspect
            bound
            can't modify frozen String: é
            UTF-8
            """ + "\n"),
        ("reentrant", """
            class String
              def inspect
                puts :nested
                begin
                  next!
                rescue FrozenError => e
                  puts e.message
                end
                "label"
              end
            end
            s = {"x"=>1}.keys[0]
            begin
              s.succ!
            rescue FrozenError => e
              puts e.message
            end
            begin
              s.next!
            rescue FrozenError => e
              puts e.message
            end
            """, """
            nested
            nested
            can't modify frozen String:  ...
            can't modify frozen String: label
            can't modify frozen String: label
            nested
            can't modify frozen String:  ...
            can't modify frozen String: label
            """ + "\n")
    ];
}
