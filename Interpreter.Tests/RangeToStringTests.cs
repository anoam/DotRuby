using System.Collections;
using System.Reflection;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeToStringTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var optimizeExits in new[] { false, true })
        foreach (var (name, source, expected) in Fixtures)
            yield return [name, source, expected, json, optimize, optimizeExits];
    }

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = optimizeExits });
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.True(expected == output.ToString(), $"Unexpected output for {name}:\n{output}");
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CopiesFrozenSubclassBytesWithoutItsInstanceVariablesOrSingleton(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        RubyObject Run(string source)
        {
            using var code = runtime.PrepareBytecode(source, useJson: json);
            return code.Execute();
        }
        var subclass = Run("""
            class RangeEndpointText < String
              def tag; @tag; end
              def tag=(x); @tag = x; end
              def to_s; raise "unexpected to_s"; end
              def dup; raise "unexpected dup"; end
              def initialize_copy(x); raise "unexpected copy"; end
              def <<(x); raise "unexpected append"; end
            end
            RangeEndpointText
            """);
        var seed = Run("$seed = ''.b");
        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", Internal)!.GetValue(runtime)!;
        var type = seed.GetType();
        var encoding = type.GetProperty("Encoding")!.GetValue(seed)!;
        var constructor = type.GetConstructor(Internal, null, [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        var external = Enumerable.Repeat((byte)255, 700).ToArray();
        var source = constructor.Invoke([subclass, encoding, external]);
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        globals["$s"] = wrap.Invoke(null, [source]);
        Run("""
            $s.tag = 5
            class << $s
              def tag; :singleton; end
            end
            """);
        var frozen = type.GetProperty("IsFrozen", Internal)!;
        frozen.SetValue(source, true);
        var result = Run("$r = ($s..).to_s");
        Assert.Same(subclass, result.Class);
        Assert.NotSame(source, result);
        Assert.False((bool)frozen.GetValue(result)!);
        external[0] = 128;
        Run("""
            puts $s.tag, $r.tag.nil?, $s.getbyte(0), $r.getbyte(0), $r.encoding.name
            $r.setbyte(1, 120)
            puts $s.getbyte(1), $r.bytesize, $r.getbyte(701)
            """);
        Assert.Equal("singleton\ntrue\n128\n255\nASCII-8BIT\n255\n702\n46\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingConversionIdentifiesTheEndpoint(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        using var setup = runtime.PrepareBytecode("class Silent < BasicObject; end; $endpoint = Silent.new", useJson: json);
        var endpoint = setup.Execute();
        using var call = runtime.PrepareBytecode("($endpoint..).to_s", useJson: json);
        var raised = Assert.Throws<RubyRaisedException>(() => { call.Execute(); });
        var error = Assert.IsType<RubyNameError>(raised.Error);
        Assert.Equal("NoMethodError", error.Class.Name);
        Assert.Equal("to_s", error.Name);
        Assert.Same(endpoint, error.Receiver);
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("bounds", """
            def show(r)
              s = r.to_s { raise "unexpected block" }
              puts s, s.encoding.name
            end
            show(0..21)
            show(-8...0)
            show(0.5..2.4)
            show("A"..."Z")
            show(1..)
            show(...1.0)
            show(nil..nil)
            show(:abc..)
            class PlainName; end
            module Éspace; end
            puts PlainName.to_s.encoding.name, Éspace.to_s.encoding.name
            show(PlainName..)
            show(Éspace..)
            class Range
              def begin; raise "begin getter"; end
              def end; raise "end getter"; end
              def exclude_end?; raise "flag getter"; end
            end
            puts (1...3).to_s(**{})
            class NilClass
              def to_s; "open"; end
              private :to_s
            end
            puts (nil...nil).to_s, (1..).to_s, (..2).to_s
            """, """
            0..21
            US-ASCII
            -8...0
            US-ASCII
            0.5..2.4
            US-ASCII
            A...Z
            UTF-8
            1..
            US-ASCII
            ...1.0
            US-ASCII
            ..
            US-ASCII
            abc..
            US-ASCII
            US-ASCII
            UTF-8
            PlainName..
            US-ASCII
            Éspace..
            UTF-8
            1...3
            open...open
            1..open
            open..2
            """ + "\n"),
        ("callbacks", """
            class Bound
              def <=>(other); 0; end
            end
            class Low < Bound
              def to_s
                puts :left
                begin
                  yield
                rescue LocalJumpError
                  puts :no_block
                end
                class << $high
                  def to_s
                    puts :new_right
                    $text.replace("changed".b)
                    "!"
                  end
                  private :to_s
                end
                $text
              end
              private :to_s
            end
            class High < Bound
              def to_s; raise "stale method"; end
            end
            $text = "before"
            $high = High.new
            r = (Low.new...$high)
            s = r.to_s { raise "block was forwarded" }
            puts s, s.encoding.name, $text, s.equal?($text)
            $text << "later"
            puts s
            s << "mutated"
            puts $text
            """, """
            left
            no_block
            new_right
            changed...!
            ASCII-8BIT
            changed
            false
            changed...!
            changedlater
            """ + "\n"),
        ("encoding", """
            def show(l, r)
              s = (l..r).to_s
              puts s.encoding.name, s.valid_encoding?, s.ascii_only?, s.bytes.join(",")
            rescue Encoding::CompatibilityError => e
              puts e.class, e.message
            end
            show("a".b, "z")
            show("a".b, "é")
            show("é", "x".b)
            show("\xff".b, "é")
            show("\xff", "".b)
            show("".force_encoding("US-ASCII"), "\xff".b)
            show("é", "\x80")
            """, """
            ASCII-8BIT
            true
            true
            97,46,46,122
            UTF-8
            true
            false
            97,46,46,195,169
            UTF-8
            true
            false
            195,169,46,46,120
            Encoding::CompatibilityError
            incompatible character encodings: ASCII-8BIT and UTF-8
            UTF-8
            false
            false
            255,46,46
            ASCII-8BIT
            true
            false
            46,46,255
            UTF-8
            false
            false
            195,169,46,46,128
            """ + "\n"),
        ("errors", """
            class FailBound
              def initialize(side); @side = side; end
              def <=>(other); 0; end
              def to_s
                puts @side
                raise @side if $fail == @side
                @side
              end
            end
            r = (FailBound.new("left")..FailBound.new("right"))
            def report
              yield
            rescue RuntimeError => e
              puts e.message
            rescue ArgumentError => e
              puts e.message
            end
            $fail = "left"
            report { r.to_s }
            $fail = "right"
            report { r.to_s }
            report { r.to_s(1) }
            report { r.to_s(k: 1) }
            $fail = nil
            puts r.to_s(**{})
            """, """
            left
            left
            left
            right
            right
            wrong number of arguments (given 1, expected 0)
            wrong number of arguments (given 1, expected 0)
            left
            right
            left..right
            """ + "\n"),
        ("hook", """
            class Bare < BasicObject
              def method_missing(name, *args)
                $hook = name
                "missing"
              end
            end
            puts (Bare.new..).to_s, $hook
            class Silent < BasicObject
            end
            begin
              (Silent.new..).to_s
            rescue NoMethodError => e
              puts e.class, e.message
            end
            class Array
              def to_s; "from_array"; end
              private :to_s
            end
            puts ([1, 2]..).to_s
            """, """
            missing..
            to_s
            NoMethodError
            undefined method `to_s' for an instance of Silent
            from_array..
            """ + "\n"),
        ("object", """
            class Wrong
              def to_s; false; end
              def to_str; raise "to_str"; end
              def inspect; raise "inspect"; end
            end
            class ViaSuper
              def to_s; super; end
            end
            class Énd < Wrong
            end
            def display(object, prefix)
              s = (object..).to_s
              puts s.start_with?(prefix), s.end_with?(">.."), s.encoding.name, s == (object..).to_s
            end
            display(Wrong.new, "#<Wrong:0x")
            display(ViaSuper.new, "#<ViaSuper:0x")
            display(Énd.new, "#<Énd:0x")
            puts ViaSuper.new.to_s.encoding.name, self.to_s, self.to_s.encoding.name
            class << self
              def to_s; nil; end
            end
            display(self, "#<Object:0x")
            class Oops
              class << self
                def to_s; false; end
              end
            end
            display(Oops, "#<Class:0x")
            class Integer
              def to_s; nil; end
            end
            puts (1..).to_s, (-1..).to_s
            class Float
              def to_s; 1; end
            end
            puts (1.0..).to_s, (0.0..).to_s
            """, """
            true
            true
            ASCII-8BIT
            true
            true
            true
            ASCII-8BIT
            true
            true
            true
            UTF-8
            true
            ASCII-8BIT
            main
            ASCII-8BIT
            true
            true
            ASCII-8BIT
            true
            true
            true
            ASCII-8BIT
            true
            #<Integer:0x0000000000000003>..
            #<Integer:0xffffffffffffffff>..
            #<Float:0xff80000000000002>..
            #<Float:0x8000000000000002>..
            """ + "\n"),
        ("strings", """
            class String
              def tag; @tag; end
              def tag=(x); @tag = x; end
              def dup; raise "dup"; end
              def initialize_copy(x); raise "copy"; end
            end
            text = "left"
            text.tag = 5
            class << text
              def tag; :singleton; end
              def to_s; raise "to_s"; end
              def to_str; raise "to_str"; end
            end
            r = (text..."right")
            s = r.to_s
            puts s.class, s == "left...right", s.tag.nil?, s.equal?(text)
            s.setbyte(0, 88)
            puts text == "left", r.to_s == "left...right", s == "Xeft...right"
            t = ({"frozen" => 1}.keys[0]..).to_s
            t << "!"
            puts t
            """, """
            String
            true
            true
            false
            true
            true
            true
            frozen..!
            """ + "\n")
    ];
}
