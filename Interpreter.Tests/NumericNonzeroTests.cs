using System.Reflection;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericNonzeroTests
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
    [InlineData(false)]
    [InlineData(true)]
    public void MissingZeroUsesMethodMissingAndPreservesNativeErrorName(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        using var setup = runtime.PrepareBytecode("""
            class MissingZero < Numeric; end
            $number = MissingZero.new
            """, useJson: json);
        var number = setup.Execute();
        // Install the same lookup tombstone as Ruby's undef, which the parser
        // does not yet execute. The predicate is always called through Ruby.
        typeof(RubyModule).GetMethod("UndefineMethod", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(number.Class, ["zero?"]);
        using var invoke = runtime.PrepareBytecode("$number.nonzero? { :callee }", useJson: json);
        var missing = Assert.IsType<RubyNameError>(Assert.Throws<RubyRaisedException>(() => invoke.Execute()).Error);
        Assert.Equal("NoMethodError", missing.Class.Name);
        Assert.Equal("zero?", missing.Name);
        Assert.Same(number, missing.Receiver);
        using var hook = runtime.PrepareBytecode("""
            class MissingZero
              def method_missing(name, *args)
                token = begin; yield; rescue LocalJumpError; :absent; end
                puts [name, args, token].inspect
                nil
              end
              private :method_missing
            end
            """, useJson: json);
        hook.Execute();
        Assert.Same(number, invoke.Execute());
        Assert.Equal("[:zero?, [], :absent]\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecursiveErrorRetainsRubyName(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        using var code = runtime.PrepareBytecode("""
            class Reentrant < Numeric
              def zero?; nonzero?; end
              def to_s; "reentrant"; end
            end
            Reentrant.new.nonzero?
            """, useJson: json);
        var error = Assert.IsType<RubyNameError>(Assert.Throws<RubyRaisedException>(() => code.Execute()).Error);
        Assert.Equal("NameError", error.Class.Name);
        Assert.Equal("zero?", error.Name);
        Assert.Equal("reentrant.zero?", error.Message);
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("lookup", """
            class Reading < Numeric
              def initialize(answer); @answer = answer; end
              def zero?
                token = begin; yield; rescue LocalJumpError; :absent; end
                puts [:zero, token].inspect
                @answer
              end
              private :zero?
            end
            [false, nil, true, 0, [], Object.new].each do |answer|
              n = Reading.new(answer)
              result = n.nonzero?(**{}) { raise "forwarded" }
              puts [result.nil?, result.equal?(n)].inspect
            end
            big = 2 ** 80
            nan = 0.0 / 0.0
            inf = 1.0 / 0.0
            puts [0.nonzero?, (-0.0).nonzero?, 0.0.nonzero?, 2.nonzero?, (-0.125).nonzero?, big.nonzero?.equal?(big), nan.nonzero?.equal?(nan), inf.nonzero?.equal?(inf)].inspect
            class Integer
              def zero?; false; end
              private :zero?
            end
            class Float
              def zero?; :any; end
            end
            puts [0.nonzero?, 6.0.nonzero?].inspect
            module AroundNonzero
              def nonzero?; [:around, super]; end
            end
            Numeric.prepend(AroundNonzero)
            puts 5.nonzero?.inspect
            class Numeric
              def nonzero?; :replacement; end
            end
            puts 5.nonzero?.inspect
            """, """
            [:zero, :absent]
            [false, true]
            [:zero, :absent]
            [false, true]
            [:zero, :absent]
            [true, false]
            [:zero, :absent]
            [true, false]
            [:zero, :absent]
            [true, false]
            [:zero, :absent]
            [true, false]
            [nil, nil, nil, 2, -0.125, true, true, true]
            [0, nil]
            [:around, 5]
            [:around, :replacement]
            """ + "\n"),
        ("binding", """
            class ArgumentError
              def initialize(text)
                token = begin; yield; rescue LocalJumpError; :absent; end
                puts [text, text.encoding.name, token].inspect
                super(text)
              end
            end
            class BindingValue < Numeric
              def zero?(arg); raise "entered zero?"; end
            end
            class FormattingValue < Numeric
              def zero?; nonzero? { :format_call }; end
              def to_s(arg); raise "entered to_s"; end
              private :to_s
            end
            def invoke(which, n)
              case which
              when :entry
                n.nonzero?(:x, a: 2) { :callee }
              when :arity
                n.nonzero? { :binding }
              when :absent
                n.nonzero?
              end
            rescue ArgumentError => error
              puts error.class
            end
            invoke(:entry, BindingValue.new) { :caller }
            invoke(:arity, BindingValue.new) { :caller }
            invoke(:absent, BindingValue.new) { :caller }
            invoke(:arity, FormattingValue.new) { :caller }
            """, """
            ["wrong number of arguments (given 2, expected 0)", "ASCII-8BIT", :callee]
            ArgumentError
            ["wrong number of arguments (given 0, expected 1)", "ASCII-8BIT", :binding]
            ArgumentError
            ["wrong number of arguments (given 0, expected 1)", "ASCII-8BIT", :absent]
            ArgumentError
            ["wrong number of arguments (given 0, expected 1)", "ASCII-8BIT", :format_call]
            ArgumentError
            """ + "\n"),
        ("guards", """
            class Chain < Numeric
              def initialize; @mode = :chain; end
              def zero?
                puts :zero
                case @mode
                when :chain
                  abs
                when :throw
                  throw :exit, :thrown
                when :error
                  raise "callback"
                else
                  nil
                end
              ensure
                puts :ensure
              end
              def <(other); true; end
              def -@
                puts :minus
                if @mode == :chain
                  @mode = :magnitude
                  magnitude
                else
                  to_int
                end
              end
              def to_i
                puts :integer
                nonzero? { :inner }
              end
              def to_s; "chain"; end
              def mode=(mode); @mode = mode; end
            end
            module ObserveName
              def initialize(text, name)
                puts [text, text.encoding.name, name, yield].inspect
                super(text, name)
              end
            end
            NameError.prepend(ObserveName)
            n = Chain.new
            begin
              n.nonzero? { :outer }
            rescue NameError => e
              puts e.message
            end
            n.mode = :throw
            puts catch(:exit) { n.nonzero? }
            n.mode = :error
            begin
              n.nonzero?
            rescue RuntimeError => e
              puts e.message
            end
            n.mode = :plain
            puts n.nonzero?.equal?(n)
            """, """
            zero
            minus
            minus
            integer
            ["chain.zero?", "ASCII-8BIT", :zero?, :inner]
            ensure
            chain.zero?
            zero
            ensure
            thrown
            zero
            ensure
            callback
            zero
            ensure
            true
            """ + "\n"),
        ("format", """
            class Display < Numeric
              def initialize(display); @display = display; end
              def zero?; nonzero? { :inner }; end
              def to_s; @display; end
            end
            class ArgumentError
              def initialize(text)
                puts [text, text.encoding.name, yield].inspect
                super(text)
              end
            end
            ["abc", "é", "x\0y", "\xFF".b].each do |s|
              begin
                Display.new(s).nonzero?
              rescue NameError => error
                puts [error.message.bytes, error.message.encoding.name].inspect
              rescue ArgumentError => error
                puts error.class
              end
            end
            """, """
            [[97, 98, 99, 46, 122, 101, 114, 111, 63], "ASCII-8BIT"]
            [[195, 169, 46, 122, 101, 114, 111, 63], "UTF-8"]
            ["string contains null byte", "ASCII-8BIT", :inner]
            ArgumentError
            [[255, 46, 122, 101, 114, 111, 63], "ASCII-8BIT"]
            """ + "\n"),
        ("identity", """
            class Float
              def zero?
                $visits += 1
                return false if $visits > 1
                $next.nonzero?
                nil
              end
            end
            def compare_values(a, b)
              $visits = 0
              $next = b
              begin
                puts a.nonzero?.equal?(a)
              rescue NameError => error
                puts error.class
              end
              puts $visits
            end
            def flonum; 1.0 + 0.5; end
            def heap; 1.0 / 0.0; end
            compare_values(flonum, flonum)
            compare_values(heap, heap)
            x = heap
            compare_values(x, x)
            """, """
            NameError
            1
            true
            2
            NameError
            1
            """ + "\n"),
        ("stack", """
            class Deep < Numeric
              def zero?; Deep.new.nonzero?; end
            end
            begin
              Deep.new.nonzero?
            rescue SystemStackError => error
              puts error.class
            end
            class Deep
              def zero?; nil; end
            end
            n = Deep.new
            puts n.nonzero?.equal?(n)
            """, """
            SystemStackError
            true
            """ + "\n")
    ];
}
