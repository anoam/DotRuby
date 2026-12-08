using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerNextTests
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
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.True(expected == output.ToString(), $"Unexpected output for {name}:\n{output}");
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("values", """
            edge = 2 ** 62
            big = 2 ** 100
            values = [-big, -edge - 1, -edge, -1, 0, edge - 2, edge - 1, edge, big]
            class Integer
              def succ; :replacement_succ; end
              def +(other); raise "unexpected addition"; end
            end
            values.each do |value|
              answer = value.next { raise "unexpected yield" }
              puts [answer, answer.equal?(value.next)].inspect
            end
            puts 0.succ
            """, """
            [-1267650600228229401496703205375, false]
            [-4611686018427387904, true]
            [-4611686018427387903, true]
            [0, true]
            [1, true]
            [4611686018427387903, true]
            [4611686018427387904, false]
            [4611686018427387905, false]
            [1267650600228229401496703205377, false]
            replacement_succ
            """ + "\n"),
        ("dispatch", """
            def advance(value)
              value.next
            end
            class Numeric
              def next; :ancestor_next; end
            end
            puts advance(1)
            class Integer
              private :succ
            end
            puts advance(1)
            module NextWrapper
              def next; [:wrapped, super]; end
            end
            Integer.prepend(NextWrapper)
            puts advance(1).inspect
            class Integer
              def next; :replacement_next; end
              def succ; :replacement_succ; end
            end
            puts advance(1).inspect
            puts 1.succ
            """, """
            2
            2
            [:wrapped, 2]
            [:wrapped, :replacement_next]
            replacement_succ
            """ + "\n"),
        ("arity", """
            puts 7.next(**{}) { raise "unexpected yield" }
            class ArgumentError
              def initialize(message)
                puts message, message.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts "no block"
                end
                super("observed")
              end
            end
            def invoke(which)
              if which == :two
                0.next(1, 2) { :callee }
              elsif which == :keyword
                (2**80).next(a: 0) { :keyword_callee }
              elsif which == :hash
                1.next({})
              else
                [1, 2].inject(:next)
              end
            rescue ArgumentError => error
              puts error.message
            end
            invoke(:two) { :caller }
            invoke(:keyword) { :keyword_caller }
            invoke(:hash) { :hash_caller }
            invoke(:inject) { :inject_caller }
            """, """
            8
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            callee
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            keyword_callee
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            no block
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            no block
            observed
            """ + "\n")
    ];
}
