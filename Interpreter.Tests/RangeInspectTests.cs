using System.Collections;
using System.Reflection;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeInspectTests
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
    public void DuplicatesTheInspectedStringSubclassBeforeAppending(bool json, bool optimize)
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
              def inspect; self; end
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
        var external = Enumerable.Repeat((byte)65, 700).ToArray();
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
        var result = Run("$r = ($s..).inspect");
        Assert.Same(subclass, result.Class);
        Assert.NotSame(source, result);
        Assert.False((bool)frozen.GetValue(result)!);
        external[0] = 128;
        Run("""
            puts $s.tag, $r.tag.nil?, $s.getbyte(0), $r.getbyte(0), $r.encoding.name
            $r.setbyte(1, 120)
            puts $s.getbyte(1), $r.bytesize, $r.getbyte(701)
            """);
        Assert.Equal("singleton\ntrue\n128\n65\nASCII-8BIT\n65\n702\n46\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidMessagePreservesTheRubyExceptionAndStrictHostString(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        using var code = runtime.PrepareBytecode("""
            class RawEnd
              def inspect; "\xFF".force_encoding("UTF-8"); end
            end
            {}.fetch((RawEnd.new..))
            """, useJson: json);
        var raised = Assert.Throws<RubyRaisedException>(() => { code.Execute(); });
        Assert.Equal("KeyError", raised.Error.Class.Name);
        Assert.Equal("key not found: \\xFF..", raised.Message);
        Assert.Throws<RubyExecutionException>(() => raised.Error.Message);
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("diagnostic-bytes", """
            class Index
              def to_int; -99; end
              def inspect; $bytes; end
            end
            r = (Index.new...)
            def probe
              yield
            rescue RangeError, KeyError => e
              s = e.message
              puts e.class, s.bytes.join(","), s.encoding.name, s.valid_encoding?
            end
            $bytes = "\xFF".force_encoding("UTF-8")
            probe { {}.fetch(r) }
            probe { [0][r] = [] }
            probe { "x"[r] = "y" }
            $bytes = "a" * 59 + "\xC3\xA9\x80\x80\x80\x80".force_encoding("UTF-8") + "b" * 10
            probe { {}.fetch(r) }
            """, """
            KeyError
            107,101,121,32,110,111,116,32,102,111,117,110,100,58,32,255,46,46,46
            UTF-8
            false
            RangeError
            255,46,46,46,32,111,117,116,32,111,102,32,114,97,110,103,101
            UTF-8
            false
            RangeError
            255,46,46,46,32,111,117,116,32,111,102,32,114,97,110,103,101
            UTF-8
            false
            KeyError
            107,101,121,32,110,111,116,32,102,111,117,110,100,58,32,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,97,46,46,46
            ASCII-8BIT
            true
            """ + "\n"),
        ("diagnostics", """
            class Index
              def to_int; -20; end
              def inspect; 47; end
              private :inspect
            end
            r = (Index.new...)
            def probe
              yield
            rescue RangeError, KeyError => e
              puts e.message
            end
            probe { [0][r] = [] }
            probe { "x"[r] = "" }
            probe { {}.fetch(r) }
            class Range
              def inspect; 5; end
              private :inspect
            end
            probe { [0].values_at(r) }
            probe { [0].fill(1,r) }
            probe { {}.fetch(r) }
            """, """
            47... out of range
            47... out of range
            key not found: 47...
            5 out of range
            5 out of range
            key not found: 5
            """ + "\n"),
        ("encodings", """
            class Edge
              def initialize(text); @text = text; end
              def <=>(other); 0; end
              def inspect; @text; end
            end
            def state(range)
              s = range.inspect
              puts s.bytes.join(","), s.encoding.name, s.valid_encoding?
            end
            def pair(left, right)
              state(Edge.new(left)...Edge.new(right))
            end
            pair("\0\a\b\t\n\v\f\r\e\x1F\x7F\\\"\xFF".b, "é")
            pair("\x80".force_encoding("US-ASCII"), "\x83".b)
            pair("A".b, "B".force_encoding("US-ASCII"))
            pair("\xFF".force_encoding("UTF-8"), "")
            state(...Edge.new("x"))
            state(...Edge.new("Ж"))
            state("\x80\xFF".b.."é")
            """, """
            92,48,92,97,92,98,92,116,92,110,92,118,92,102,92,114,92,101,92,120,49,70,92,99,63,92,34,92,120,70,70,46,46,46,195,169
            UTF-8
            true
            92,120,56,48,46,46,46,92,120,56,51
            US-ASCII
            true
            65,46,46,46,66
            ASCII-8BIT
            true
            255,46,46,46
            UTF-8
            false
            46,46,46,120
            ASCII-8BIT
            true
            46,46,46,208,150
            UTF-8
            true
            34,92,120,56,48,92,120,70,70,34,46,46,34,195,169,34
            UTF-8
            true
            """ + "\n"),
        ("literals", """
            def show(range)
              s = range.inspect
              puts s, s.encoding.name
            end
            show("A"..."Z")
            show("\t\"#\n"..'#{x}')
            show(0.5..2.4)
            show(-465...0)
            show(123456789012345678901234567890..)
            show(...1)
            show((1...2)..)
            show(nil..nil)
            show(true..)
            show(...false)
            show(:abc..)
            class NilClass
              def inspect
                $count += 1
                "n" + $count.to_s
              end
              private :inspect
              def to_s; "open"; end
            end
            $count = 0
            show(..5)
            show(5...)
            show(nil...nil)
            puts (5...).to_s, $count
            """, """
            "A"..."Z"
            UTF-8
            "\t\"#\n".."\#{x}"
            UTF-8
            0.5..2.4
            US-ASCII
            -465...0
            US-ASCII
            123456789012345678901234567890..
            US-ASCII
            ...1
            ASCII-8BIT
            1...2..
            US-ASCII
            nil..nil
            US-ASCII
            true..
            US-ASCII
            ...false
            ASCII-8BIT
            :abc..
            US-ASCII
            ..5
            ASCII-8BIT
            5...
            US-ASCII
            n1...n2
            UTF-8
            5...open
            2
            """ + "\n"),
        ("objects", """
            class Child
              def inspect
                $parent.change
                "child"
              end
            end
            class Parent
              def initialize
                @child = Child.new
                @number = 1
                @owner = self
              end
              def change
                @number = 9
                @extra = 6
              end
              def to_s; raise "wrong protocol"; end
            end
            $parent = Parent.new
            r = ($parent..)
            2.times do
              s = r.inspect
              puts s.include?("@child=child, @number=9"), s.include?(" ...>"), s.include?("@extra=6")
            end
            h = {}
            a = [2, h]
            h[:ary] = a
            puts (a..).inspect, (h...).inspect
            """, """
            true
            true
            false
            true
            true
            true
            [2, {:ary=>[...]}]..
            {:ary=>[2, {...}]}...
            """ + "\n"),
        ("order", """
            class First
              def <=>(other); 0; end
              def inspect
                puts "left"
                begin
                  yield
                rescue LocalJumpError
                  puts "no block"
                end
                class << $last
                  def inspect
                    puts "right"
                    begin
                      yield
                    rescue LocalJumpError
                      puts "no block"
                    end
                    $source.replace("changed".b)
                    "end"
                  end
                  private :inspect
                end
                $source
              end
              private :inspect
            end
            class Last
              def inspect; raise "stale method"; end
            end
            class Range
              def begin; raise "begin getter"; end
              def end; raise "end getter"; end
              def exclude_end?; raise "flag getter"; end
            end
            $source = "start"
            $last = Last.new
            r = First.new...$last
            begin
              r.inspect(1)
            rescue ArgumentError => error
              puts error.message
            end
            begin
              r.inspect(k: 1)
            rescue ArgumentError => error
              puts error.message
            end
            a = r.inspect(**{}) { raise "block was forwarded" }
            puts a, a.encoding.name, $source
            a << "!"
            puts a, r.inspect
            """, """
            wrong number of arguments (given 1, expected 0)
            wrong number of arguments (given 1, expected 0)
            left
            no block
            right
            no block
            start...end
            UTF-8
            changed
            left
            no block
            right
            no block
            start...end!
            changed...end
            """ + "\n"),
        ("recursion", """
            class Part
              def initialize(name); @name = name; end
              def <=>(other); 0; end
              def inspect
                puts @name
                if @name == "L"
                  return $inner.inspect
                elsif @name == "R"
                  text = $outer.inspect
                  puts text, text.encoding.name
                  raise "interrupted" if $bad
                  return text
                end
                @name
              end
            end
            $outer = Part.new("L")...Part.new("tail")
            $inner = (...Part.new("R"))
            $bad = true
            begin
              puts $outer.inspect
            rescue RuntimeError => e
              puts e.message
            end
            $bad = false
            puts $outer.inspect
            a = []
            r = (a..)
            a << r
            puts r.inspect, a.inspect
            """, """
            L
            R
            (... ... ...)
            ASCII-8BIT
            interrupted
            L
            R
            (... ... ...)
            ASCII-8BIT
            tail
            ...(... ... ...)...tail
            [(... .. ...)]..
            [[...]..]
            """ + "\n"),
        ("results", """
            class Recorder
              def seen(name); puts name; end
            end
            $recorder = Recorder.new
            class Result < BasicObject
              def method_missing(name, *args)
                $recorder.seen(name)
                "converted"
              end
            end
            class Edge < BasicObject
              def method_missing(name, *args)
                $recorder.seen(name)
                ::Result.new
              end
            end
            puts (..Edge.new).inspect
            class Part
              def inspect; $object; end
            end
            $object = 9
            puts (Part.new..).inspect
            class Integer
              def to_s; nil; end
            end
            puts (Part.new..).inspect
            class String
              def inspect; "custom".b; end
              private :inspect
              def to_s; raise "String#to_s"; end
            end
            $object = "s"
            puts (Part.new..).inspect, ("s"..).inspect
            """, """
            inspect
            to_s
            ..converted
            9..
            #<Integer:0x0000000000000013>..
            s..
            custom..
            """ + "\n"),
        ("scalars", """
            def check
              yield
            rescue ArgumentError, RangeError, TypeError => e
              puts e.class, e.message
            end
            class Base
              def to_int; 36; end
              private :to_int
            end
            puts 255.inspect(16), (-123456789012345678901234567890).inspect(Base.new), 0.inspect(2)
            check { 1.inspect(1) }
            check { 1.inspect(1, 2) }
            check { 1.inspect(2147483648) }
            check { false.inspect(0) }
            check { nil.inspect(5) }
            check { Integer.inspect(k: 1) }
            check { 1.5.inspect(1) }
            puts true.inspect.equal?(true.inspect), false.inspect.equal?(false.inspect)
            class Integer
              def to_s; "integer"; end
            end
            class Float
              def to_s; "float"; end
            end
            puts (1..2.5).inspect
            """, """
            ff
            -byw97um9s91dlz68tsi
            0
            ArgumentError
            invalid radix 1
            ArgumentError
            wrong number of arguments (given 2, expected 0..1)
            RangeError
            integer 2147483648 too big to convert to `int'
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            true
            true
            1..2.5
            """ + "\n")
    ];
}
