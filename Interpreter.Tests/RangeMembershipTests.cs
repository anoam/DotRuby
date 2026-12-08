using System.Collections;
using System.Reflection;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeMembershipTests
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
    public void BorrowedLongBoundsRetainLiveViewsAndIsolateFrozenSnapshots(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source)
        {
            using var code = runtime.PrepareBytecode(source, useJson: json);
            code.Execute();
        }
        Run("$seed = 'x'");
        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", Internal)!.GetValue(runtime)!;
        var wrapped = globals["$seed"]!;
        var valueType = wrapped.GetType();
        var seed = (RubyObject)valueType.GetProperty("Reference")!.GetValue(wrapped)!;
        var type = seed.GetType();
        var tag = type.GetProperty("Encoding")!.GetValue(seed)!;
        var constructor = type.GetConstructor(Internal, null, [typeof(RubyClass), tag.GetType(), typeof(byte[])], null)!;
        var external = new byte[1000];
        Array.Fill(external, (byte)'x');
        external[^1] = (byte)'b';
        var source = constructor.Invoke([seed.Class, tag, external]);
        globals["$s"] = valueType.GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
        Run("""
            $view = $s.b
            $copy = ''.replace($s)
            $lo = 'a'
            $r = ($lo..$s)
            module ObserveEnd
              def succ
                $observed = self if bytesize == 1000
                super
              end
            end
            String.prepend(ObserveEnd)
            puts $r.include?($lo)
            $first = $observed
            """);
        external[10] = (byte)'y';
        Run("""
            puts $s.getbyte(10), $view.getbyte(10), $copy.getbyte(10), $first.getbyte(10)
            puts $r.member?($lo), $first.equal?($observed), $observed.getbyte(10)
            """);
        Assert.Equal("true\n121\n121\n120\n120\ntrue\nfalse\n121\n", output.ToString());
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("linear", """
            class Meter < Numeric
              def <=>(other); puts :compare_meter; -1; end
              def to_int; raise 'unexpected to_int'; end
            end
            meter = (Meter.new..)
            class Range
              def each; raise 'unexpected each'; end
              def cover?(*args); raise 'unexpected cover?'; end
              def begin; raise 'unexpected begin'; end
              def end; raise 'unexpected end'; end
              def exclude_end?; raise 'unexpected exclude_end?'; end
            end
            puts((1..3).include?(1.5), (1...3).member?(3.0))
            puts((..2.0).member?(1), (2..).include?(1.5))
            puts((nil...nil).member?(4611686018427387904), (nil..nil).include?(Meter.new))
            puts(meter.include?(:q) { raise 'unexpected block' })
            class Integer
              def <=>(other); puts :integer_cmp, other.class; nil; end
              private :<=>
            end
            puts((1..).member?(2))
            """, """
            true
            false
            true
            false
            true
            true
            compare_meter
            true
            integer_cmp
            Integer
            false
            """ + "\n"),
        ("edges", """
            class Edge
              def initialize(mark, result); @mark = mark; @result = result; end
              def to_int
                puts :probe, @mark
                raise 'edge failed' if @mark == :error
                @result
              end
              def <=>(other); puts :compare, @mark; -1; end
              private :to_int
            end
            class Needle
              def <=>(other); puts :query_compare; 0; end
              private :<=>
            end
            module MembershipParent
              def member?(value); puts :parent; :discrete; end
              private :member?
            end
            class Range
              include MembershipParent
            end
            q = Needle.new
            a = Edge.new(:first, 'bad')
            b = Edge.new(:second, 12)
            c = Edge.new(:error, nil)
            puts((a..b).include?(q))
            puts((b..c).member?(q))
            puts((a..Edge.new(:last, false)).member?(q))
            puts((a..2).include?(q))
            begin
              (a..c).member?(q)
            rescue RuntimeError => e
              puts e.message
            end
            """, """
            compare
            first
            probe
            first
            probe
            second
            compare
            first
            query_compare
            true
            compare
            second
            probe
            second
            compare
            second
            query_compare
            true
            compare
            first
            probe
            first
            probe
            last
            parent
            discrete
            compare
            first
            compare
            first
            query_compare
            true
            compare
            first
            probe
            first
            probe
            error
            edge failed
            """ + "\n"),
        ("open", """
            class IntLike
              def to_int; raise 'query conversion'; end
            end
            def result
              puts yield
            rescue TypeError => e
              puts e.class, e.message
            end
            result { ('a'..).member?('z') }
            result { (..:z).include?(:a) }
            result { (nil..nil).member?(IntLike.new) }
            result { (nil...nil).include?(nil) }
            result { (nil..nil).include?(3.5) }
            class NilClass
              def to_int; puts :nil_to_int; 0; end
              private :to_int
            end
            result { (nil...nil).member?(IntLike.new) }
            """, """
            TypeError
            cannot determine inclusion in beginless/endless ranges
            TypeError
            cannot determine inclusion in beginless/endless ranges
            TypeError
            cannot determine inclusion in beginless/endless ranges
            TypeError
            cannot determine inclusion in beginless/endless ranges
            true
            nil_to_int
            true
            """ + "\n"),
        ("strings", """
            class String
              def ==(other); raise 'unexpected equality'; end
              def succ; raise 'unexpected succ'; end
            end
            class TextQuery
              def initialize(value); @value = value; end
              def to_str; puts :to_str; @value; end
              private :to_str
            end
            class NilClass
              def to_str; raise 'nil conversion'; end
            end
            a = 'a'
            z = 'z'.b
            puts((a..z).member?(TextQuery.new('b')), (a...z).include?(z))
            puts((z..a).member?(a), (z...a).include?(a), (z..a).include?(z))
            puts((a..a).include?(a), (a...a).member?(a))
            puts((a..z).include?(nil), (a..z).member?(false), (a..z).include?(TextQuery.new(nil)))
            puts((a..z).include?(''), (a..z).include?('long'))
            begin
              (a..z).member?(TextQuery.new(7))
            rescue TypeError => e
              puts e.message
            end
            """, """
            to_str
            true
            false
            true
            false
            false
            true
            false
            to_str
            false
            false
            false
            false
            false
            to_str
            can't convert TextQuery to String (TextQuery#to_str gives Integer)
            """ + "\n"),
        ("walk", """
            $left = 'aa'
            $right = 'ac'
            range = ($left..$right)
            class Query
              def to_str
                $left.replace('zz')
                $right.replace('xx')
                'ab'
              end
            end
            class String
              def succ
                puts :succ, self, equal?($left), equal?($right)
                if bytes[1] == 99
                  begin
                    self << '!'
                  rescue FrozenError
                    puts :frozen
                  end
                  'ad'
                elsif bytes[1] == 97
                  'ab'
                else
                  Object.new
                end
              end
              def ==(other)
                puts :compare, self, other
                bytes[1] == other.bytes[1] ? 0 : false
              end
              private :succ
              private :==
            end
            puts(range.member?(Query.new) { raise 'unexpected block' })
            puts $left, $right
            """, """
            succ
            ac
            false
            false
            frozen
            succ
            aa
            false
            false
            compare
            aa
            ab
            succ
            ab
            false
            false
            compare
            ab
            ab
            true
            zz
            xx
            """ + "\n"),
        ("bytes", """
            def walk(a, b, q)
              puts((a..b).member?(q))
            rescue Encoding::CompatibilityError => e
              puts e.class
            end
            walk('009'.b, '12', '010')
            walk('009'.b, '12', '10')
            walk('4611686018427387903', '4611686018427387905', '4611686018427387904')
            walk('é', 'ë', 'ê')
            walk("\x80".b, "\x82".b, "\x81".b)
            walk("\x80".b, "\x82".b, 'long')
            walk('é', "\xFF".b, 'a')
            """, """
            true
            false
            true
            true
            true
            false
            Encoding::CompatibilityError
            """ + "\n"),
        ("discrete", """
            module Dispatch
              def include?(*args, **kw)
                puts :include_parent, args.size, args[0].class, kw.size
                yield :from_include
              end
              def member?(*args, **kw)
                puts :member_parent, args.size, args[0].class, kw.size
                yield :from_member
              end
              private :include?
              private :member?
            end
            r = (:a..:c)
            puts r.include?(:b), r.member?(:d)
            class Range
              include Dispatch
            end
            puts(r.member?(k: 1) { |mark| puts mark; :member_result })
            puts(r.include?(:q, **{}) { |mark| puts mark; break :stop })
            begin
              r.include?(**{})
            rescue ArgumentError => e
              puts e.message
            end
            begin
              r.member?(1, 2)
            rescue ArgumentError => e
              puts e.message
            end
            """, """
            true
            false
            member_parent
            1
            Hash
            0
            from_member
            member_result
            include_parent
            1
            Symbol
            0
            from_include
            stop
            wrong number of arguments (given 0, expected 1)
            wrong number of arguments (given 2, expected 1)
            """ + "\n"),
        ("frozen-roots", """
            module RootRecorder
              def succ
                if self.bytes[-1] == 98
                  puts $saved.equal?(self)
                  $saved = self
                end
                super
              end
            end
            String.prepend(RootRecorder)
            def verify(size)
              puts size
              left = 'x' * (size - 1) + 'a'
              right = 'x' * (size - 1) + 'b'
              r = (left..right)
              $saved = nil
              puts r.member?(left), r.include?(left)
              right << ''
              puts r.member?(left)
              right.force_encoding('ASCII-8BIT')
              puts r.member?(left), r.include?(left)
            end
            verify(615)
            verify(616)
            """, """
            615
            false
            false
            true
            true
            false
            true
            false
            false
            true
            true
            616
            false
            true
            true
            true
            false
            true
            false
            false
            true
            true
            """ + "\n"),
    ];
}
