using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerDigitsTests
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
    public void NormalizesHostSuppliedBoxedSmallValues(bool json, bool optimizeExits)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, new BoxedIntegerOptimizer(),
            new RubyInterpreterOptions { OptimizeRootLambdaExits = optimizeExits });
        using var code = runtime.PrepareBytecode("""
            x = 7
            b = -1
            puts [x.digits, x.digits(2**80)[0].equal?(x), x.digits(2**80)[0].equal?(7)].inspect
            begin
              x.digits(b)
            rescue ArgumentError => error
              puts error.message
            end
            """, useJson: json);
        code.Execute();
        Assert.Equal("[[7], false, true]\ninvalid radix -1\n", output.ToString());
    }

    private sealed class BoxedIntegerOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan)
        {
            var statements = (ExecutionPlan.Statements)plan.Body;
            var x = (ExecutionPlan.LocalWrite)statements.Body[0];
            var b = (ExecutionPlan.LocalWrite)statements.Body[1];
            return plan with { Body = statements with { Body = [
                x with { Value = new ExecutionPlan.IntegerLiteral(7) },
                b with { Value = new ExecutionPlan.IntegerLiteral(-1) },
                .. statements.Body[2..]
            ] } };
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecursiveNumericConversionRetainsErrorName(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        using var code = runtime.PrepareBytecode("""
            module TrackInit
              def initialize(message, name)
                super(message, name)
              end
            end
            NameError.prepend(TrackInit)
            class LoopRadix < Numeric
              def to_i; to_int; end
              def to_s; "loop"; end
            end
            13.digits(LoopRadix.new)
            """, useJson: json);
        var raised = Assert.Throws<RubyRaisedException>(() => code.Execute());
        var error = Assert.IsType<RubyNameError>(raised.Error);
        Assert.Equal("to_i", error.Name);
        Assert.Equal("loop.to_i", error.Message);
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("callback-binding", """
            class ArgumentError
              def initialize(t)
                token = begin; yield; rescue LocalJumpError; :none; end
                puts [t, t.encoding.name, token].inspect
                super("bound")
              end
            end
            class VariableGate
              def respond_to?(a,b,c,*rest); raise "entered"; end
            end
            class OptionalGate
              def respond_to?(a=nil); raise "entered"; end
            end
            class ZeroGate
              def respond_to?; raise "entered"; end
            end
            class KeywordRadix
              def to_int(size:); raise "entered"; end
            end
            class NoRadix
              def respond_to_missing?(a); raise "entered"; end
            end
            class MissingRadix
              def method_missing(a,b); raise "entered"; end
            end
            class ParentRadix < Numeric
              def to_i(arg); raise "entered"; end
            end
            def observe
              puts yield.inspect
            rescue StandardError => e
              puts [e.class, e.message].inspect
            end
            [VariableGate.new, OptionalGate.new, ZeroGate.new, KeywordRadix.new, NoRadix.new, MissingRadix.new, ParentRadix.new].each do |r|
              observe { 7.digits(r) { :digits } }
            end
            observe { ParentRadix.new.to_int { :numeric } }
            class Integer
              def <(one,two,three=nil); raise "entered"; end
            end
            observe { 7.digits { :sign } }
            """, """
            ["wrong number of arguments (given 2, expected 3+)", "ASCII-8BIT", :digits]
            [ArgumentError, "bound"]
            ["wrong number of arguments (given 2, expected 0..1)", "ASCII-8BIT", :digits]
            [ArgumentError, "bound"]
            ["wrong number of arguments (given 2, expected 0)", "ASCII-8BIT", :digits]
            [ArgumentError, "bound"]
            ["missing keyword: :size", "ASCII-8BIT", :digits]
            [ArgumentError, "bound"]
            ["wrong number of arguments (given 2, expected 1)", "ASCII-8BIT", :digits]
            [ArgumentError, "bound"]
            ["wrong number of arguments (given 1, expected 2)", "ASCII-8BIT", :digits]
            [ArgumentError, "bound"]
            ["wrong number of arguments (given 0, expected 1)", "ASCII-8BIT", :none]
            [ArgumentError, "bound"]
            ["wrong number of arguments (given 0, expected 1)", "ASCII-8BIT", :numeric]
            [ArgumentError, "bound"]
            ["wrong number of arguments (given 1, expected 2..3)", "ASCII-8BIT", :sign]
            [ArgumentError, "bound"]
            """ + "\n"),
        ("respond-arity", """
            class Base
              def respond_to?(a,b,c); false; end
              def to_int; 2; end
            end
            class ArgumentError
              def initialize(t)
                begin
                  token = yield
                rescue LocalJumpError
                  token = :missing
                end
                puts [t, t.encoding.name, token].inspect
                super(t)
              end
            end
            def check
              yield
            rescue ArgumentError => error
              puts error.message
            end
            check { 8.digits(Base.new) { :radix_block } }
            check { 8.digits(Base.new) }
            class Integer
              def <(n); false; end
              def respond_to?(a,b,c,d); true; end
            end
            check { 8.digits { :sign_block } }
            """, """
            ["respond_to? must accept 1 or 2 arguments (requires 3)", "ASCII-8BIT", :radix_block]
            respond_to? must accept 1 or 2 arguments (requires 3)
            ["respond_to? must accept 1 or 2 arguments (requires 3)", "ASCII-8BIT", :missing]
            respond_to? must accept 1 or 2 arguments (requires 3)
            ["respond_to? must accept 1 or 2 arguments (requires 4)", "ASCII-8BIT", :sign_block]
            respond_to? must accept 1 or 2 arguments (requires 4)
            """ + "\n"),
        ("conversion-arity", """
            class ArgumentError
              def initialize(t)
                begin
                  puts yield
                rescue LocalJumpError
                  puts :none
                end
                super(t)
              end
            end
            def invoke(which)
              case which
              when 0; 2.4.to_int(1) { :callee }
              when 1; 2.4.to_i(2) { :callee }
              when 2; Numeric.new.to_int(3) { :callee }
              end
            rescue => e
              puts e.message
            end
            [0,1,2].each { |i| invoke(i) { :caller } }
            """, """
            callee
            wrong number of arguments (given 1, expected 0)
            callee
            wrong number of arguments (given 1, expected 0)
            callee
            wrong number of arguments (given 1, expected 0)
            """ + "\n"),
        ("diagnostics", """
            class Wrong
              class << self
                def to_s
                  $count = $count + 1
                  "class#{$count}"
                end
              end
              def to_int; self; end
            end
            class Missing
              class << self
                def to_s; "missing name"; end
              end
            end
            $count = 0
            [Wrong.new, Missing.new, nil, false, "2", 1.99, -0.5, -(2**150), 0.0/0.0, -1.0/0.0].each do |x|
              begin
                puts 8.digits(x).inspect
              rescue => e
                m = e.message
                puts [e.class, m, m.encoding.name, m.equal?(e.message), m.equal?(e.to_s)].inspect
              end
            end
            """, """
            [TypeError, "can't convert class1 to Integer (class2#to_int gives class3)", "ASCII-8BIT", true, true]
            [TypeError, "no implicit conversion of missing name into Integer", "ASCII-8BIT", true, true]
            [TypeError, "no implicit conversion of nil into Integer", "ASCII-8BIT", true, true]
            [TypeError, "no implicit conversion of false into Integer", "ASCII-8BIT", true, true]
            [TypeError, "no implicit conversion of String into Integer", "ASCII-8BIT", true, true]
            [ArgumentError, "invalid radix 1", "ASCII-8BIT", true, true]
            [ArgumentError, "invalid radix 0", "ASCII-8BIT", true, true]
            [ArgumentError, "negative radix", "ASCII-8BIT", true, true]
            [FloatDomainError, "NaN", "ASCII-8BIT", true, true]
            [FloatDomainError, "-Infinity", "ASCII-8BIT", true, true]
            """ + "\n"),
        ("error-blocks", """
            module Report
              def initialize(text)
                puts [self.class, text, text.encoding.name, (begin; yield; rescue LocalJumpError; :none; end)].inspect
                super
              end
            end
            Math::DomainError.prepend(Report)
            ArgumentError.prepend(Report)
            TypeError.prepend(Report)
            FloatDomainError.prepend(Report)
            def check(mode)
              case mode
              when 0; (-2).digits(1,2) { :callee }
              when 1; 0.digits(1,2) { :callee }
              when 2; 0.digits(1) { :callee }
              when 3; 0.digits(Object.new) { :callee }
              when 4; 0.digits(1.0/0.0) { :callee }
              when 5; 0.digits(-2**80) { :callee }
              end
            rescue StandardError => e
              puts e.message.encoding.name
            end
            [0,1,2,3,4,5].each { |i| check(i) { :caller } }
            """, """
            [Math::DomainError, "out of domain", "ASCII-8BIT", :callee]
            ASCII-8BIT
            [ArgumentError, "wrong number of arguments (given 2, expected 0..1)", "ASCII-8BIT", :callee]
            ASCII-8BIT
            [ArgumentError, "invalid radix 1", "ASCII-8BIT", :callee]
            ASCII-8BIT
            [TypeError, "no implicit conversion of Object into Integer", "ASCII-8BIT", :callee]
            ASCII-8BIT
            [FloatDomainError, "Infinity", "ASCII-8BIT", :none]
            ASCII-8BIT
            [ArgumentError, "negative radix", "ASCII-8BIT", :callee]
            ASCII-8BIT
            """ + "\n"),
        ("float-protocol", """
            class DigitCounter
              include Enumerable
              def each; yield 2; yield 4; yield 6; end
            end
            def uses(radix)
              s = "X"
              s.setbyte(0, radix)
              puts ["201".to_i(radix), "abc".getbyte(radix), (1..5).last(radix), DigitCounter.new.take(radix), s.getbyte(0)].inspect
            end
            puts [3.75.to_int, (-3.75).to_i, 1.0e30.to_int, 12.digits(3.75)].inspect
            uses(2.75)
            class Count < Numeric
              def to_i; 2; end
            end
            uses(Count.new)
            class Float
              def to_int; super; end
            end
            puts [3.75.to_int, 12.digits(3.75)].inspect
            class Float
              def to_i; 7; end
            end
            puts [3.75.to_int, 12.digits(3.75)].inspect
            uses(2.75)
            """, """
            [3, -3, 1000000000000000019884624838656, [0, 1, 1]]
            [0, 99, [4, 5], [2, 4], 2]
            [0, 99, [4, 5], [2, 4], 2]
            [3, [0, 1, 1]]
            [7, [5, 1]]
            [0, 99, [4, 5], [2, 4], 7]
            """ + "\n"),
        ("negative-sign", """
            big = 2**80
            number = -(2**150)
            class Integer
              def <(other); false; end
            end
            puts [(-17).digits, (-17).digits(big), (-big).digits(big), (-big).digits(10)].inspect
            a = number.digits(2)
            puts [a, a[0].equal?(number)].inspect
            """, """
            [[], [-17], [0], [4, 2, 8, 3, 9, 2]]
            [[-1427247692705959881058285969449495136382746624], true]
            """ + "\n"),
        ("numeric-protocol", """
            class Radix < Numeric
              def to_i
                puts :to_i
                3
              end
              private :to_i
            end
            puts 17.digits(Radix.new).inspect
            class Cycle < Numeric
              def to_i
                to_int
              end
              def to_s; "cycle"; end
            end
            begin
              17.digits(Cycle.new)
            rescue => e
              puts [e.class, e.message, e.message.encoding.name].inspect
            end
            begin
              17.digits(Numeric.new)
            rescue => e
              puts [e.class, e.message, e.message.encoding.name].inspect
            end
            class Integer
              def to_int; super; end
              def to_i; :native_super; end
            end
            puts 3.to_int.inspect
            puts 17.digits(3).inspect
            """, """
            to_i
            [2, 2, 1]
            [NameError, "cycle.to_i", "ASCII-8BIT"]
            [NoMethodError, "undefined method `to_i' for an instance of Numeric", "US-ASCII"]
            :native_super
            [2, 2, 1]
            """ + "\n"),
        ("order", """
            class Base
              def to_int
                puts :radix
                2
              end
              private :to_int
            end
            class Integer
              def <(value)
                puts [:compare, self, value].inspect
                $answer
              end
              private :<
              def to_int; raise "integer converted"; end
            end
            def observe
              puts yield.inspect
            rescue StandardError => e
              puts [e.class, e.message].inspect
            end
            $answer = :truthy
            observe { 8.digits(Base.new, Base.new) }
            $answer = nil
            observe { 8.digits(Base.new, Base.new) }
            observe { 8.digits(Base.new) { raise "unexpected yield" } }
            observe { 8.digits(2) }
            observe { 8.digits(**{}) }
            """, """
            [:compare, 8, 0]
            [Math::DomainError, "out of domain"]
            [:compare, 8, 0]
            [ArgumentError, "wrong number of arguments (given 2, expected 0..1)"]
            [:compare, 8, 0]
            radix
            [0, 0, 0, 1]
            [:compare, 8, 0]
            [0, 0, 0, 1]
            [:compare, 8, 0]
            [8]
            """ + "\n"),
        ("values", """
            puts [10.digits, 12345.digits(7), 0.digits, 3.digits(2**100), (2**80).digits(2**40)].inspect
            x = 2 ** 80 + 1
            puts [x.digits(x+1)[0].equal?(x), x.digits(x+x)[0].equal?(x), x.digits(2**128)[0].equal?(x)].inspect
            a = x.digits(2**128)
            a << 7
            puts [a, x.digits(2**128), a.equal?(x.digits(2**128))].inspect
            [2, 10, 2**64+3].each do |base|
              [49, 50, 51, 128].each do |width|
                q = base ** width
                number = q + base + 1
                digits = number.digits(base)
                puts [width, digits.length, digits[0], digits[1], digits[2], digits[-1]].inspect
              end
            end
            q = 2 ** 20000
            a = (q + 33).digits(2)
            puts [a.size, a[0], a[5], a[-1]].inspect
            """, """
            [[0, 1], [4, 6, 6, 0, 5], [0], [3], [0, 0, 1]]
            [false, true, true]
            [[1208925819614629174706177, 7], [1208925819614629174706177], false]
            [49, 50, 1, 1, 0, 1]
            [50, 51, 1, 1, 0, 1]
            [51, 52, 1, 1, 0, 1]
            [128, 129, 1, 1, 0, 1]
            [49, 50, 1, 1, 0, 1]
            [50, 51, 1, 1, 0, 1]
            [51, 52, 1, 1, 0, 1]
            [128, 129, 1, 1, 0, 1]
            [49, 50, 1, 1, 0, 1]
            [50, 51, 1, 1, 0, 1]
            [51, 52, 1, 1, 0, 1]
            [128, 129, 1, 1, 0, 1]
            [20001, 1, 1, 1]
            """ + "\n")
    ];
}
