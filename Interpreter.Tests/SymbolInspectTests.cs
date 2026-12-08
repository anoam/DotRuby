using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class SymbolInspectTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void InspectReturnsFreshMutableStringsWithRubyEncoding(bool json, bool optimize)
    {
        // Display tokens reuse the accepted CRuby 3.3.5/3.4.11 Symbol oracle;
        // public-contract.rb additionally establishes encoding and freshness.
        (string Literal, string Display, string Encoding)[] cases =
        [
            ("\"alpha\"", ":alpha", "US-ASCII"),
            ("\"@x\"", ":@x", "US-ASCII"),
            ("\"$1\"", ":$1", "US-ASCII"),
            ("\"[]=\"", ":[]=", "US-ASCII"),
            ("\"x?\"", ":x?", "US-ASCII"),
            ("\"\"", ":\"\"", "UTF-8"),
            ("\"a b\"", ":\"a b\"", "UTF-8"),
            ("\"a\\\"b\"", ":\"a\\\"b\"", "UTF-8"),
            ("\"a\\\\b\"", ":\"a\\\\b\"", "UTF-8"),
            ("\"a\\nb\"", ":\"a\\nb\"", "UTF-8"),
            ("\"a\\x00b\"", ":\"a\\x00b\"", "UTF-8"),
            ("\"a\\x7Fb\"", ":\"a\\x7Fb\"", "UTF-8"),
            ("\"a\\#{b}\"", ":\"a\\#{b}\"", "UTF-8"),
            ("\"a\\#@b\"", ":\"a\\#@b\"", "UTF-8"),
            ("\"a\\#$b\"", ":\"a\\#$b\"", "UTF-8"),
            ("\"a\\u0085b\"", ":a\u0085b", "UTF-8"),
            ("\"a b\\u0085\"", ":\"a b\\u0085\"", "UTF-8"),
            ("\"a\\u0378b\"", ":\"a\\u0378b\"", "UTF-8"),
            ("\"\\u2028\"", ":\"\\u2028\"", "UTF-8"),
            ("\"я\"", ":я", "UTF-8"),
            ("\"😀\"", ":😀", "UTF-8"),
        ];
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        foreach (var (literal, display, encoding) in cases)
        {
            var source = $$"""
                symbol = :{{literal}}
                first = symbol.inspect
                second = symbol.inspect { raise "block called" }
                puts first, first.class, first.encoding.name, first.valid_encoding?
                first.tr!(":", "!")
                puts first == second, second, symbol.inspect, symbol.to_s == {{literal}}
                """;
            using var script = runtime.PrepareBytecode(source, useJson: json);
            for (var run = 0; run < 2; run++)
            {
                output.GetStringBuilder().Clear();
                script.Execute();
                Assert.Equal($"{display}\nString\n{encoding}\ntrue\nfalse\n{display}\n{display}\ntrue\n", output.ToString());
            }
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void InspectChecksRubyArityAndDoesNotCallToS(bool json, bool optimize)
    {
        const string source = """
            class Symbol
              def to_s; raise "Symbol to_s callback"; end
            end
            puts :alpha.inspect
            begin
              :alpha.inspect(1)
            rescue ArgumentError => error
              puts error.class, error.message
            end
            begin
              :alpha.inspect(1, 2)
            rescue ArgumentError => error
              puts error.class, error.message
            end
            begin
              :alpha.inspect(foo: 1)
            rescue ArgumentError => error
              puts error.class, error.message
            end
            class Symbol
              def inspect; "overridden"; end
            end
            puts :alpha.inspect
            puts({:alpha => :"a b"})
            """;
        const string expected = ":alpha\nArgumentError\nwrong number of arguments (given 1, expected 0)\n" +
            "ArgumentError\nwrong number of arguments (given 2, expected 0)\n" +
            "ArgumentError\nwrong number of arguments (given 1, expected 0)\noverridden\n{overridden=>overridden}\n";
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected, output.ToString());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
