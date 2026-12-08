using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ModulePrependTests
{
    public static IEnumerable<object[]> Settings()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var optimizeExits in new[] { false, true })
            yield return [json, optimize, optimizeExits];
    }

    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var (name, source, expected) in Fixtures)
        foreach (var settings in Settings())
            yield return [name, source, expected, .. settings];
    }

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json,
        bool optimize, bool optimizeExits)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = optimizeExits });
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.True(output.ToString() == expected, $"Unexpected output for {name}:\n{output}");
    }

    [Theory]
    [MemberData(nameof(Settings))]
    public void PreparedRangeEntriesUsesLatestPrivateEach(bool json, bool optimize, bool optimizeExits)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = optimizeExits });
        using var setup = runtime.PrepareBytecode("""
            module Earlier
              def marker; :early; end
              def each; yield :first; end
              private :each
            end
            module Later
              def marker; :late; end
              def each; yield :last; end
              private :each
            end
            Range.prepend(Earlier)
            $range = (1..3)
            """, useJson: json);
        setup.Execute();
        using var call = runtime.PrepareBytecode("puts $range.marker, $range.entries", useJson: json);
        call.Execute();
        using var mutate = runtime.PrepareBytecode("Range.prepend(Later)", useJson: json);
        mutate.Execute();
        call.Execute();
        Assert.Equal("early\nfirst\nlate\nlast\n", output.ToString());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("late-include", """
            module A; end
            module B; prepend A; end
            module C; end
            module E; include C; end
            class F
              include E, A
              include B
            end
            C.include(B)
            puts F.ancestors
            """, """
            F
            E
            C
            A
            B
            Object
            Kernel
            BasicObject
            """ + "\n"),
        ("active", """
            class Tail
              def path; "."; end
            end
            module Before
              def path; "P" + super; end
            end
            module Layer
              def path
                Layer.prepend(Before)
                "L" + super
              end
            end
            class Receiver < Tail
              include Layer
            end
            r = Receiver.new
            puts r.path, r.path
            """, """
            L.
            PL.
            """ + "\n"),
        ("embeddings", """
            module M
              def trace; "M" + super; end
            end
            module A
              def trace; "A" + super; end
            end
            module B
              def trace; "B" + super; end
            end
            class Tail
              def trace; "."; end
            end
            class Early < Tail
              include M
              include B
            end
            M.prepend(A)
            class Late < Tail
              prepend M
            end
            M.prepend(B)
            puts Early.new.trace, Late.new.trace
            M.prepend(B)
            puts Early.new.trace, Late.new.trace
            """, """
            BBAM.
            BAMB.
            BBAM.
            BAMBB.
            """ + "\n"),
        ("groups", """
            module A
              def trace; "A" + super; end
            end
            module B
              def trace; "B" + super; end
            end
            module C
              def trace; "C" + super; end
            end
            class Parent
              def trace; "."; end
            end
            class Child < Parent
              def trace; "s" + super; end
            end
            child = Child.new
            puts child.trace
            Parent.prepend(A)
            puts child.trace
            Parent.prepend(B, C)
            puts child.trace
            Parent.prepend(A, C)
            puts child.trace, Child.ancestors[0, 5]
            """, """
            s.
            sA.
            sBCA.
            sBCA.
            Child
            B
            C
            A
            Parent
            """ + "\n"),
        ("shared", """
            module Common
              def trace; "S" + super; end
            end
            module Left
              include Common
              def trace; "L" + super; end
            end
            module Right
              include Common
              def trace; "R" + super; end
            end
            class Root
              def trace; "."; end
            end
            class Host < Root
              include Common
              def trace; "H" + super; end
            end
            class Child < Host
            end
            Host.prepend(Left, Right)
            Child.prepend(Common)
            puts Child.new.trace, Child.ancestors[0, 8]
            """, """
            SLRSHS.
            Common
            Child
            Left
            Right
            Common
            Host
            Common
            Root
            """ + "\n"),
    ];
}
