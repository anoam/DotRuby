using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class SymbolDisplayTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SymbolsUseSharedRubyDisplayInHashesAndPatternErrors(bool json, bool optimize)
    {
        // Exact Symbol renderings established by the CRuby 3.3.5/3.4.11
        // keyword oracle also apply to these shared display paths.
        (string Literal, string Display)[] cases =
        [
            ("\"\"", ":\"\""),
            ("\"a b\"", ":\"a b\""),
            ("\"a\\\"b\"", ":\"a\\\"b\""),
            ("\"a\\\\b\"", ":\"a\\\\b\""),
            ("\"a\\nb\"", ":\"a\\nb\""),
            ("\"a\\tb\"", ":\"a\\tb\""),
            ("\"a\\x00b\"", ":\"a\\x00b\""),
            ("\"a\\x01b\"", ":\"a\\x01b\""),
            ("\"a\\x7Fb\"", ":\"a\\x7Fb\""),
            ("\"a\\#{b}\"", ":\"a\\#{b}\""),
            ("\"a\\#@b\"", ":\"a\\#@b\""),
            ("\"a\\#$b\"", ":\"a\\#$b\""),
            ("\"a\\u0085b\"", ":a\u0085b"),
            ("\"a b\\u0085\"", ":\"a b\\u0085\""),
            ("\"a\\u009Fb\"", ":\"a\\u009Fb\""),
            ("\"a\\u2028b\"", ":\"a\\u2028b\""),
            ("\"a\\u2029b\"", ":\"a\\u2029b\""),
            ("\"a\\u0378b\"", ":\"a\\u0378b\""),
            ("\"я\"", ":я"),
            ("\"😀\"", ":😀"),
            ("\"abc\"", ":abc"),
            ("\"@x\"", ":@x"),
            ("\"@@x\"", ":@@x"),
            ("\"$1\"", ":$1"),
            ("\"$-я\"", ":$-я"),
            ("\"1x\"", ":\"1x\""),
            ("\"x?\"", ":x?"),
            ("\"x!=\"", ":\"x!=\""),
            ("\"+\"", ":+"),
            ("\"[]=\"", ":[]="),
        ];
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        foreach (var (literal, display) in cases)
        {
            var source = $$"""
                value = :{{literal}}
                puts({value => [value, {inner: value}]}.to_s)
                begin
                  value => nil
                rescue NoMatchingPatternError => error
                  puts error.message
                end
                begin
                  case value
                  in nil
                  in true
                  end
                rescue NoMatchingPatternError => error
                  puts error.message
                end
                hash = {}
                begin
                  hash => { {{literal}}: _ }
                rescue NoMatchingPatternKeyError => error
                  puts error.message, error.key == value, error.matchee == hash
                  error.matchee[:marker] = 7
                  puts hash[:marker]
                end
                """;
            var expected = $"{{{display}=>[{display}, {{:inner=>{display}}}]}}\n" +
                $"{display}: no matching pattern\n{display}\n" +
                $"{{}}: key not found: {display}\ntrue\ntrue\n7\n";
            using var script = runtime.PrepareBytecode(source, useJson: json);
            for (var run = 0; run < 2; run++)
            {
                output.GetStringBuilder().Clear();
                script.Execute();
                Assert.Equal(expected, output.ToString());
            }
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SharedDisplayPreservesOtherValuesCallbacksAndArrayRecursion(bool json, bool optimize)
    {
        const string source = """
            class Symbol
              def inspect; raise "Symbol inspect callback"; end
              def to_s; raise "Symbol to_s callback"; end
            end
            class String
              def inspect; raise "String inspect callback"; end
              def to_s; raise "String to_s callback"; end
            end
            class Display
              def inspect; raise "Object inspect callback"; end
              def to_s; "custom"; end
            end
            begin
              puts({nil => true, false => 1, 2 => 3.5, "a\nb" => Display.new, :"a b" => :"c d"})
            rescue RuntimeError => error
              puts error.message
            end
            array = [:"a b"]
            array << array
            hash = {x: [array, array]}
            begin
              puts hash
            rescue RuntimeError => error
              puts error.message
            end
            begin
              hash => nil
            rescue NoMatchingPatternError => error
              puts error.message
            end
            inner = {present: :"a b"}
            outer = {nested: inner}
            begin
              outer => {nested: {"c d": _}}
            rescue NoMatchingPatternKeyError => error
              puts error.message, error.key == :"c d", error.matchee == inner
              error.matchee[:added] = 9
              puts inner[:added]
            end
            def target(x: 0); end
            begin
              target("a b": 1)
            rescue ArgumentError => error
              puts error.message
            end
            begin
              target(**{[:"a b", {:"c d" => :"e f"}] => 1})
            rescue ArgumentError => error
              puts error.message
            end
            """;
        const string arrayDisplay = "[:\"a b\", [...]]";
        const string hashDisplay = "{:x=>[" + arrayDisplay + ", " + arrayDisplay + "]}";
        const string expected = "String inspect callback\nSymbol inspect callback\n" +
            hashDisplay + ": no matching pattern\n" +
            "{:nested=>{:present=>:\"a b\"}}: key not found: :\"c d\"\ntrue\ntrue\n9\n" +
            "unknown keyword: :\"a b\"\n" +
            "unknown keyword: [:\"a b\", {:\"c d\"=>:\"e f\"}]\n";
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal(expected, output.ToString());
        }
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
