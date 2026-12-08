using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ContainerDisplayTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void HashDisplayStopsSelfMutualAndMixedCycles(bool json, bool optimize)
    {
        const string source = """
            hash = {}
            hash[:self] = hash
            puts hash.to_s
            key = {}
            key[key] = :end
            puts key.to_s
            first = {}
            second = {}
            first[:second] = second
            second[:first] = first
            puts first.to_s
            mixed = {}
            array = [mixed]
            mixed[:array] = array
            puts mixed.to_s
            puts({root: array}.to_s)
            recursive = []
            recursive << recursive
            puts({root: recursive}.to_s)
            """;
        const string expected = "{:self=>{...}}\n{{...}=>:end}\n" +
            "{:second=>{:first=>{...}}}\n{:array=>[{...}]}\n" +
            "{:root=>[{:array=>[...]}]}\n{:root=>[[...]]}\n";
        AssertDisplay(source, expected, json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DisplayExpandsAliasesAfterEachActiveBranch(bool json, bool optimize)
    {
        const string source = """
            leaf = {value: :"a b"}
            array = [leaf, leaf]
            puts({first: array, second: array}.to_s)
            hash = {}
            hash[:self] = hash
            puts({first: hash, second: hash}.to_s)
            puts({hash => hash}.to_s)
            puts({a: {}, b: {}, c: [], d: []}.to_s)
            """;
        const string leaf = "{:value=>:\"a b\"}";
        const string array = "[" + leaf + ", " + leaf + "]";
        const string recursive = "{:self=>{...}}";
        const string expected = "{:first=>" + array + ", :second=>" + array + "}\n" +
            "{:first=>" + recursive + ", :second=>" + recursive + "}\n" +
            "{" + recursive + "=>" + recursive + "}\n{:a=>{}, :b=>{}, :c=>[], :d=>[]}\n";
        AssertDisplay(source, expected, json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PatternErrorsKeepDetailsForCyclicSubjects(bool json, bool optimize)
    {
        const string source = """
            hash = {}
            hash[:self] = hash
            begin
              hash => nil
            rescue NoMatchingPatternError => error
              puts error.message
            end
            begin
              case hash
              in nil
              in true
              end
            rescue NoMatchingPatternError => error
              puts error.message
            end
            begin
              hash => {"a b": _}
            rescue NoMatchingPatternKeyError => error
              puts error.message, error.key == :"a b", error.matchee == hash
              error.matchee[:added] = 7
              puts hash[:added]
            end
            """;
        const string expected = "{:self=>{...}}: no matching pattern\n{:self=>{...}}\n" +
            "{:self=>{...}}: key not found: :\"a b\"\ntrue\ntrue\n7\n";
        AssertDisplay(source, expected, json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void KeywordFallbackAndNestedDisplayKeepCallbackBehavior(bool json, bool optimize)
    {
        const string source = """
            class Hash
              def inspect; raise "Hash inspect callback"; end
            end
            class Array
              def inspect; raise "Array inspect callback"; end
              def to_s; raise "Array to_s callback"; end
            end
            class String
              def inspect; raise "String inspect callback"; end
              def to_s; raise "String to_s callback"; end
            end
            class Symbol
              def inspect; raise "Symbol inspect callback"; end
              def to_s; raise "Symbol to_s callback"; end
            end
            class Display
              def inspect; raise "Object inspect callback"; end
              def to_s; "custom"; end
            end
            hash = {}
            hash[:self] = hash
            def target(known: 0); end
            begin
              target(**{hash => 1})
            rescue ArgumentError => error
              puts error.message
            end
            begin
              target(**{[hash] => 1})
            rescue ArgumentError => error
              puts error.message
            end
            begin
              puts({nil => true, false => 1, 2 => 3.5, "a\nb" => Display.new,
                    :"a b" => [hash, hash]}.to_s)
            rescue RuntimeError => error
              puts error.message
            end
            """;
        const string expected = "unknown keyword: {:self=>{...}}\n" +
            "unknown keyword: [{:self=>{...}}]\n" +
            "String inspect callback\n";
        AssertDisplay(source, expected, json, optimize);
    }

    private static void AssertDisplay(string source, string expected, bool json, bool optimize)
    {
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
