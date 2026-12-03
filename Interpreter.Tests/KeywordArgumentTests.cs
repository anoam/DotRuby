using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class KeywordArgumentTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OptimizerConstantWrappersPreserveUnknownKeywordOrder(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, new GenericKeywordOptimizer());
        using var script = runtime.PrepareBytecode(
            "def target(a:); end; target(a: 0, z: 1, y: 2, z: 3)", useJson: json);
        var error = Assert.Throws<RubyRaisedException>(() => script.Execute());
        Assert.Equal("ArgumentError", error.Error.Class.Name);
        Assert.Equal("unknown keywords: :y, :z", error.Message);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 2)]
    [InlineData(false, 3)]
    [InlineData(true, 3)]
    public void UnknownKeywordSymbolsUseRubyInspection(bool json, int path)
    {
        // CRuby 3.3.5 and 3.4.11 agree on these exact messages. A block,
        // explicit splat, or optimizer wrappers force materialized keyword binding.
        (string Literal, string Message)[] cases =
        [
            ("\"\"", "unknown keyword: :\"\""),
            ("\"a b\"", "unknown keyword: :\"a b\""),
            ("\"a\\\"b\"", "unknown keyword: :\"a\\\"b\""),
            ("\"a'b\"", "unknown keyword: :\"a'b\""),
            ("\"a\\\\b\"", "unknown keyword: :\"a\\\\b\""),
            ("\"a\\nb\"", "unknown keyword: :\"a\\nb\""),
            ("\"a\\tb\"", "unknown keyword: :\"a\\tb\""),
            ("\"a\\rb\"", "unknown keyword: :\"a\\rb\""),
            ("\"a\\x00b\"", "unknown keyword: :\"a\\x00b\""),
            ("\"a\\ab\"", "unknown keyword: :\"a\\ab\""),
            ("\"a\\bb\"", "unknown keyword: :\"a\\bb\""),
            ("\"a\\eb\"", "unknown keyword: :\"a\\eb\""),
            ("\"a\\fb\"", "unknown keyword: :\"a\\fb\""),
            ("\"a\\vb\"", "unknown keyword: :\"a\\vb\""),
            ("\"a\\x01b\"", "unknown keyword: :\"a\\x01b\""),
            ("\"a\\x7Fb\"", "unknown keyword: :\"a\\x7Fb\""),
            ("\"a\\u0085b\"", "unknown keyword: :a\u0085b"),
            ("\"a\\u00A0b\"", "unknown keyword: :a b"),
            ("\"\\u044F\"", "unknown keyword: :я"),
            ("\"a\\u{1F600}\"", "unknown keyword: :a😀"),
            ("\"\\u{1F600}\"", "unknown keyword: :😀"),
            ("\"a\\u0301\"", "unknown keyword: :á"),
            ("\"a\\#{b}\"", "unknown keyword: :\"a\\#{b}\""),
            ("\"a\\#@b\"", "unknown keyword: :\"a\\#@b\""),
            ("\"a\\#@@b\"", "unknown keyword: :\"a\\#@@b\""),
            ("\"a\\#$b\"", "unknown keyword: :\"a\\#$b\""),
            ("\"a#b\"", "unknown keyword: :\"a#b\""),
            ("\"a#\"", "unknown keyword: :\"a#\""),
            ("\"a\\u009fb\"", "unknown keyword: :\"a\\u009Fb\""),
            ("\"a\\u2028b\"", "unknown keyword: :\"a\\u2028b\""),
            ("\"a\\u2029b\"", "unknown keyword: :\"a\\u2029b\""),
            ("\"a\\u0378b\"", "unknown keyword: :\"a\\u0378b\""),
            ("\"a b\\u0085\"", "unknown keyword: :\"a b\\u0085\""),
            ("\"a\\u200bb\"", "unknown keyword: :a\u200bb"),
            ("\"abc\"", "unknown keyword: :abc"),
            ("\"ABC\"", "unknown keyword: :ABC"),
            ("\"_x\"", "unknown keyword: :_x"),
            ("\"x?\"", "unknown keyword: :x?"),
            ("\"x!\"", "unknown keyword: :x!"),
            ("\"x=\"", "unknown keyword: :x="),
            ("\"x?=\"", "unknown keyword: :\"x?=\""),
            ("\"x!=\"", "unknown keyword: :\"x!=\""),
            ("\"@x\"", "unknown keyword: :@x"),
            ("\"@@x\"", "unknown keyword: :@@x"),
            ("\"$x\"", "unknown keyword: :$x"),
            ("\"$1\"", "unknown keyword: :$1"),
            ("\"$01\"", "unknown keyword: :\"$01\""),
            ("\"$-x\"", "unknown keyword: :$-x"),
            ("\"$-\\u044F\"", "unknown keyword: :$-я"),
            ("\"$!\"", "unknown keyword: :$!"),
            ("\"$~\"", "unknown keyword: :$~"),
            ("\"$:\"", "unknown keyword: :$:"),
            ("\"$?\"", "unknown keyword: :$?"),
            ("\"$@\"", "unknown keyword: :$@"),
            ("\"$+\"", "unknown keyword: :$+"),
            ("\"$0\"", "unknown keyword: :$0"),
            ("\"@1\"", "unknown keyword: :\"@1\""),
            ("\"1x\"", "unknown keyword: :\"1x\""),
            ("\"+\"", "unknown keyword: :+"),
            ("\"-\"", "unknown keyword: :-"),
            ("\"*\"", "unknown keyword: :*"),
            ("\"**\"", "unknown keyword: :**"),
            ("\"/\"", "unknown keyword: :/"),
            ("\"%\"", "unknown keyword: :%"),
            ("\"&\"", "unknown keyword: :&"),
            ("\"|\"", "unknown keyword: :|"),
            ("\"^\"", "unknown keyword: :^"),
            ("\"~\"", "unknown keyword: :~"),
            ("\"!\"", "unknown keyword: :!"),
            ("\"<\"", "unknown keyword: :<"),
            ("\">\"", "unknown keyword: :>"),
            ("\"<<\"", "unknown keyword: :<<"),
            ("\">>\"", "unknown keyword: :>>"),
            ("\"<=\"", "unknown keyword: :<="),
            ("\">=\"", "unknown keyword: :>="),
            ("\"<=>\"", "unknown keyword: :<=>"),
            ("\"==\"", "unknown keyword: :=="),
            ("\"===\"", "unknown keyword: :==="),
            ("\"!=\"", "unknown keyword: :!="),
            ("\"=~\"", "unknown keyword: :=~"),
            ("\"!~\"", "unknown keyword: :!~"),
            ("\"[]\"", "unknown keyword: :[]"),
            ("\"[]=\"", "unknown keyword: :[]="),
            ("\"+@\"", "unknown keyword: :+@"),
            ("\"-@\"", "unknown keyword: :-@"),
            ("\"!@\"", "unknown keyword: :\"!@\""),
            ("\"~@\"", "unknown keyword: :\"~@\""),
            ("\"`\"", "unknown keyword: :`"),
            ("\"and\"", "unknown keyword: :and"),
            ("\"nil\"", "unknown keyword: :nil"),
            ("\"foo::bar\"", "unknown keyword: :\"foo::bar\""),
        ];
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, path == 3 ? new GenericKeywordOptimizer() : null);
        runtime.Execute("def target(x: 0); end");
        foreach (var (literal, expected) in cases)
        {
            var argument = path == 2 ? $"**{{:{literal} => 1}}" : $"{literal}: 1";
            var suffix = path == 1 ? " {}" : "";
            using var script = runtime.PrepareBytecode($"target({argument}){suffix}", useJson: json);
            var error = Assert.Throws<RubyRaisedException>(() => script.Execute());
            Assert.Equal("ArgumentError", error.Error.Class.Name);
            Assert.Equal(expected, error.Message);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ComplexUnknownKeywordsPreserveOrderEvaluationAndErrorPrecedence(bool json, bool generic)
    {
        var source = KeywordForm("""
            def mark(n); puts n; n; end
            def target(x:, y: raise("default ran")); puts "body ran"; end
            begin
              target(KW[x: 0, "a b": mark(1), "c d": mark(2)]KW)
            rescue ArgumentError => error
              puts error.message
            end
            begin
              target(KW["a b": mark(3)]KW)
            rescue ArgumentError => error
              puts error.message
            end
            begin
              target(KW[x: 0, "a b": raise("value failed")]KW)
            rescue RuntimeError => error
              puts error.message
            end
            def positional(x, y: 0); end
            begin
              positional(KW["a b": mark(4)]KW)
            rescue ArgumentError => error
              puts error.message
            end
            def reject(**nil); end
            begin
              reject(KW["a b": mark(5)]KW)
            rescue ArgumentError => error
              puts error.message
            end
            """, generic);
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal("1\n2\nunknown keywords: :\"a b\", :\"c d\"\n" +
            "3\nmissing keyword: :x\nvalue failed\n4\n" +
            "wrong number of arguments (given 0, expected 1)\n5\nno keywords accepted\n", output.ToString());
    }

    private sealed class GenericKeywordOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;

        public ExecutionPlan Optimize(ExecutionPlan plan)
        {
            var body = (ExecutionPlan.Statements)plan.Body;
            if (body.Body[^1] is not ExecutionPlan.Call call)
                return plan;
            var keywords = (ExecutionPlan.HashLiteral)call.Arguments[^1];
            var wrapped = keywords with
            {
                Entries = keywords.Entries.Select(entry => entry with
                {
                    Key = new ExecutionPlan.Statements([new ExecutionPlan.Statements([entry.Key!])])
                }).ToArray()
            };
            return plan with
            {
                Body = body with { Body = [.. body.Body[..^1], call with { Arguments = [wrapped] }] }
            };
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void UnknownSymbolKeywordsFollowSurvivingLiteralOrder(bool json, bool block)
    {
        // A block materializes the keyword Hash instead of using the fixed-name
        // call site. Both forms share CRuby's direct keyword-list semantics.
        var suffix = block ? " {}" : "";
        var source = """
            def mark(n)
              puts n
              n
            end
            def target(a:, b: raise("default ran"))
              puts "body ran"
            end
            """;
        foreach (var keys in new[]
        {
            "z: 1, y: 2",
            "z: mark(1), y: mark(2), z: mark(3)",
            "z: 1, x: 2, y: 3, z: 4, x: 5",
            "я: 1, ё: 2, я: 3",
            "z: 1, y: 2, z: raise('value failed')",
            "z: 1, y: 2, z: 3, a: 4, a: 5"
        })
            source += $"\nbegin\n target(a: 0, {keys}){suffix}\nrescue ArgumentError, RuntimeError => error\n puts error.message\nend\n";
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal("unknown keywords: :z, :y\n1\n2\n3\nunknown keywords: :y, :z\n" +
            "unknown keywords: :y, :z, :x\nunknown keywords: :ё, :я\nvalue failed\n" +
            "unknown keywords: :y, :z\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DynamicKeywordHashesRetainInsertionOrderAndKeyTypes(bool json)
    {
        const string source = """
            def target(a:); end
            values = {z: 1, y: 2}
            begin
              target(a: 0, **values, z: 3)
            rescue ArgumentError => error
              puts error.message
            end
            begin
              target(a: 0, **{"z" => 1, "я" => 2})
            rescue ArgumentError => error
              puts error.message
            end
            def missing(z:, a:); end
            begin
              missing(y: 1, x: 2, y: 3)
            rescue ArgumentError => error
              puts error.message
            end
            """;
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal("unknown keywords: :z, :y\nunknown keywords: \"z\", \"я\"\n" +
            "missing keywords: :z, :a\n", output.ToString());
    }

    // A single ** of an explicit Hash forces the existing generic keyword binder.
    private static string KeywordForm(string source, bool generic) =>
        source.Replace("KW[", generic ? "**{" : "").Replace("]KW", generic ? "}" : "");

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FixedAndGenericKeywordsPreserveEvaluationDefaultsReentryAndSuper(bool json, bool generic)
    {
        var source = KeywordForm("""
            def mark(n)
              puts n
              n
            end
            def nested(x:, y: x + 1)
              x + y
            end
            def probe(n, delta:, fallback: nested(KW[x: delta]KW))
              n + delta + fallback
            end
            puts probe(10, KW[delta: mark(1), delta: mark(2)]KW)
            class Parent
              def step(n, delta:, fallback: 0)
                n + delta + fallback
              end
            end
            class Child < Parent
              def step(n, delta:, fallback: 3)
                delta += 1
                super
              end
            end
            puts Child.new.step(10, KW[delta: 2]KW)
            module Functions
              def increment(n, delta:)
                n + delta
              end
              module_function :increment
            end
            puts Functions.increment(4, KW[delta: 2]KW)
            value = nil
            value&.missing(KW[delta: mark(99)]KW)
            def positional(options)
              puts options[:x]
            end
            positional(KW[x: 8]KW)
            def rest(x:, **others)
              puts x, others[:y]
            end
            rest(KW[x: 9, y: 10]KW)
            """, generic);
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal("1\n2\n17\n16\n6\n8\n9\n10\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FixedAndGenericKeywordsPreserveErrorsAndDynamicReplacement(bool json, bool generic)
    {
        var source = KeywordForm("""
            def mark(n)
              puts n
              n
            end
            def missing(x:, y: mark(99)); end
            begin
              missing(KW[z: mark(1), z: mark(2)]KW)
            rescue ArgumentError => error
              puts error.message
            end
            def unknown(x:, y: mark(99)); end
            begin
              unknown(KW[x: 1, z: mark(3), z: mark(4)]KW)
            rescue ArgumentError => error
              puts error.message
            end
            def failing(x:, y: raise("default failed")); end
            begin
              failing(KW[x: 1]KW)
            rescue RuntimeError => error
              puts error.message
            end
            def changing(x:); puts x; end
            changing(KW[x: 5]KW)
            def changing(options); puts options[:x]; end
            changing(KW[x: 6]KW)
            """, generic);
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal("1\n2\nmissing keyword: :x\n3\n4\nunknown keyword: :z\ndefault failed\n5\n6\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BindsAndForwardsKeywordsWithoutTreatingExplicitHashesAsKeywords(bool json)
    {
        const string source = """
            class Base
              def run(a, x:, y: x + 1, **rest)
                puts a, x, y, rest[:z]
              end
            end
            class Child < Base
              def run(a, x:, y: x + 2, **rest)
                x += 1
                super
              end
            end
            Child.new.run(4, x: 1, **{z: 9})
            class Sink
              def initialize(x:)
                puts x
              end
            end
            Sink.new(x: 8)
            def positional(value = 2)
              puts value
            end
            positional(x: 1)
            positional({x: 2})
            positional(**nil)
            """;

        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal("4\n2\n3\n9\n8\n{:x=>1}\n{:x=>2}\n2\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedKeywordCallResolvesReplacementSignaturesOnEveryExecution(bool json, bool generic)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output);
        runtime.Execute("def changing(x:); x; end");
        using var script = runtime.PrepareBytecode(KeywordForm("puts changing(KW[x: 4]KW)", generic), useJson: json);
        script.Execute();
        runtime.Execute("def changing(options); options[:x] + 1; end");
        script.Execute();
        runtime.Execute("def changing(**rest); rest[:x] + 2; end");
        script.Execute();
        runtime.Execute("def changing(x:, y: 3); x + y; end");
        script.Execute();
        Assert.Equal("4\n5\n6\n7\n", output.ToString());
    }

    [Theory]
    [InlineData("def f(x:); end; f", "missing keyword: :x")]
    [InlineData("def f(x:); end; f({x: 1})", "wrong number of arguments")]
    [InlineData("def f(x: 0); end; f(y: 1)", "unknown keyword: :y")]
    [InlineData("def f(**nil); end; f(x: 1)", "no keywords accepted")]
    public void InvalidKeywordCallsRaiseArgumentError(string source, string message)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        var error = Assert.Throws<RubyRaisedException>(() => runtime.Execute(source));
        Assert.Equal("ArgumentError", error.Error.Class.Name);
        Assert.Contains(message, error.Message);
    }
}
