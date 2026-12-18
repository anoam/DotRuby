using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringFreezeTests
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

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DetachesBorrowedSubclassBytesAndPreservesMutableViews(bool json, bool optimize)
    {
        var borrowed = Enumerable.Repeat((byte)97, 620).ToArray();
        var output = NumericNativeCases.Run("""
            puts $text.class, $text.frozen?, $alias.equal?($text), $text.equal?($key)
            puts $text.getbyte(0), $view.getbyte(0), $view.frozen?
            $view << '!'
            puts $text.bytesize, $view.bytesize
            """, json, optimize, true, runtime =>
        {
            StringSubclassFixture.SetUpBinaryText(runtime, borrowed);
            using var setup = runtime.PrepareBytecode("""
                $alias = $text.freeze
                $view = $text.b
                $key = {$text => 1}.keys[0]
                """, useJson: json);
            setup.Execute();
            borrowed[0] = 88;
        });
        Assert.Equal("Text\ntrue\ntrue\ntrue\n97\n97\nfalse\n620\n621\n", output);
        Assert.Equal((byte)88, borrowed[0]);
    }

    [Fact]
    public void PreservesFreezeScopeAndInternsStringsWithinOneRuntime()
    {
        var first = new RubyInterpreter(TextWriter.Null);
        var second = new RubyInterpreter(TextWriter.Null);
        var literal = first.Execute("'runtime'.freeze");
        Assert.Same(literal, first.Execute("{'runtime' => true}.keys[0]"));
        Assert.NotSame(literal, second.Execute("'runtime'.freeze"));
        first.Execute("""
            object = Object.new
            raise 'scope' if object.respond_to?(:freeze) || object.respond_to?(:frozen?)
            raise 'integer' unless 1.respond_to?(:freeze) && 1.frozen?
            """);
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("message", """
            class FrozenError
              def initialize(msg)
                if $kept == nil
                  $kept = msg.freeze
                end
                puts yield
                super(msg)
              end
            end
            begin
              'ab'.freeze.succ! { :on_error }
            rescue FrozenError => e
              puts e.message, $kept.bytesize, $kept.frozen?
            end
            """, """
            on_error
            on_error
            can't modify frozen String: "can't modify frozen String: "
            28
            true
            """ + "\n"),
        ("callbacks", """
            class Name
              def initialize(name)
                @name = name
              end
              def to_str
                $s.freeze
                @name
              end
            end
            ['UTF-8', 'BINARY'].each do |name|
              $s = 'abc'
              begin
                puts $s.force_encoding(Name.new(name)).equal?($s)
              rescue FrozenError => e
                puts e.message
              end
              puts $s.frozen?, $s.encoding.name
            end
            class ArgumentError
              def initialize(msg)
                puts yield
                super
              end
            end
            def wrong(s)
              begin
                s.freeze(1) { :inner }
              rescue ArgumentError
              end
              begin
                s.frozen?(1) { :inner }
              rescue ArgumentError
              end
            end
            wrong('') { :outer }
            """, """
            true
            true
            UTF-8
            can't modify frozen String: "abc"
            true
            UTF-8
            inner
            outer
            """ + "\n"),
        ("lexical", """
            x = "xy".freeze
            puts x.equal?("x" "y".freeze), x.equal?("x" "#{'y'}".freeze)
            puts x.equal?("x#{'y'}" "".freeze), x.equal?("" "#{'xy'}".freeze)
            begin
              class << x
                def mark
                  :oops
                end
              end
            rescue TypeError => e
              puts e.message
            end
            """, """
            true
            false
            false
            false
            can't define singleton
            """ + "\n"),
        ("dispatch", """
            x = 's'
            begin
              x.freeze(1) { raise }
            rescue ArgumentError => e
              puts e.message, e.message.encoding.name
            end
            begin
              x.frozen?(1,2) { raise }
            rescue ArgumentError => e
              puts e.message, e.message.encoding.name
            end
            puts x.frozen?
            module Wrap
              def freeze
                self << '!'
                super
              end
              def frozen?
                [:wrapped, super]
              end
            end
            class String
              prepend Wrap
            end
            puts 's'.freeze, x.freeze.equal?(x), x.frozen?.inspect
            module Kernel
              def frozen?
                :kernel
              end
            end
            puts x.frozen?.inspect
            """, """
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            false
            s!
            true
            [:wrapped, true]
            [:wrapped, :kernel]
            """ + "\n"),
        ("literals", """
            def literal
              "x\xFF".freeze
            end
            def blocked
              "x\xFF".freeze { raise }
            end
            v = "x\xFF"
            puts literal.equal?(literal), literal.equal?(("x\xFF").freeze), literal.equal?("x\xFF"&.freeze)
            puts literal.equal?(blocked), blocked.equal?(blocked), literal.equal?({v=>1}.keys[0])
            puts literal.equal?(v.freeze), v.equal?({v=>1}.keys[0])
            long = 'yz' * 400
            slice = long.byteslice(0..-1)
            long.freeze
            puts long.equal?({slice=>1}.keys[0]), long.equal?({long=>1}.keys[0])
            slice << '!'
            puts long.bytesize, slice.bytesize
            class String
              private :freeze
            end
            begin
              literal
            rescue NoMethodError
              puts :hidden
            end
            class String
              def freeze
                self << 'x'
              end
            end
            puts literal.bytes.inspect, literal.equal?(literal), literal.frozen?
            """, """
            true
            false
            false
            false
            false
            true
            false
            true
            false
            true
            800
            801
            hidden
            [120, 255, 120]
            false
            false
            """ + "\n"),
        ("objects", """
            class String
              def tag
                @mark = 3
              end
            end
            s = 'z'
            a = s
            s.tag
            class << s
              def mark
                @mark
              end
            end
            puts s.frozen?, s.freeze { raise }.equal?(s), a.frozen? { raise }, a.freeze.equal?(s), s.mark
            begin
              class << s
                def newer
                  :oops
                end
              end
            rescue FrozenError => e
              puts e.message
            end
            ['', 'é', "a\xFF"].each do |v|
              v.freeze
              begin
                v.tag
              rescue FrozenError => e
                puts e.message
              end
              begin
                v.next!
              rescue FrozenError
                puts v.frozen?
              end
              c = v.byteslice(0..-1)
              c << '!'
              puts c.frozen?, c.bytes.inspect, v.bytes.inspect
            end
            """, """
            false
            true
            true
            true
            3
            can't modify frozen object: z
            can't modify frozen String: ""
            true
            false
            [33]
            []
            can't modify frozen String: "é"
            true
            false
            [195, 169, 33]
            [195, 169]
            can't modify frozen String: "a\xFF"
            true
            false
            [97, 255, 33]
            [97, 255]
            """ + "\n")
    ];
}
