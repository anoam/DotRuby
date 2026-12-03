using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ModuleFunctionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NamedModuleFunctionMakesAPrivateInstanceMethodAndPublicSingletonSnapshot(bool json)
    {
        const string source = """
            module NamedFunctions
              def first; 'first-before'; end
              def second; 'second-before'; end
              result = module_function :first, 'second'
              puts result
              def first; 'first-after'; end
            end
            puts NamedFunctions.first, NamedFunctions.second
            class NamedFunctionsHost
              include NamedFunctions
              def implicit_first; first; end
              def implicit_second; second; end
            end
            puts NamedFunctionsHost.new.implicit_first, NamedFunctionsHost.new.implicit_second
            puts NamedFunctionsHost.new.first
            begin
              NamedFunctionsHost.new.second
            rescue NoMethodError => error
              puts error.class
            end
            """;

        Assert.Equal("first\nsecond\nfirst-before\nsecond-before\nfirst-after\nsecond-before\nfirst-after\nNoMethodError\n",
            Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArgumentlessModuleFunctionIsLexicalAndReopenResetsTheDefault(bool json)
    {
        const string source = """
            module DefaultFunctions
              puts module_function
              def first; 'first'; end
              1.times { def from_block; 'block'; end }
            end
            module DefaultFunctions
              def second; 'second'; end
            end
            puts DefaultFunctions.first, DefaultFunctions.from_block
            begin
              DefaultFunctions.second
            rescue NoMethodError => error
              puts error.class
            end
            class DefaultFunctionsHost
              include DefaultFunctions
              def implicit; [first, from_block, second]; end
            end
            puts DefaultFunctionsHost.new.implicit
            begin
              DefaultFunctionsHost.new.first
            rescue NoMethodError => error
              puts error.class
            end
            puts DefaultFunctionsHost.new.second
            """;

        Assert.Equal("\nfirst\nblock\nNoMethodError\nfirst\nblock\nsecond\nNoMethodError\nsecond\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ModuleFunctionReturnsItsExactArgumentShapeAndSelfReceiverIsAllowed(bool json)
    {
        const string source = """
            module ReturnShape
              def alpha; 'alpha'; end
              def beta; 'beta'; end
              def gamma; 'gamma'; end
              puts module_function(:alpha)
              puts module_function('beta')
              puts module_function(:alpha, 'beta', :gamma)
            end
            module SelfReceiver
              def value; 'value'; end
              puts self.module_function(:value)
            end
            puts SelfReceiver.value
            class SelfReceiverHost
              include SelfReceiver
              def implicit; value; end
            end
            puts SelfReceiverHost.new.implicit
            begin
              SelfReceiverHost.new.value
            rescue NoMethodError => error
              puts error.class
            end
            """;

        Assert.Equal("alpha\nbeta\nalpha\nbeta\ngamma\nvalue\nvalue\nvalue\nNoMethodError\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArgumentlessModuleFunctionInsideAnOrdinaryBlockSetsTheEnclosingPolicy(bool json)
    {
        const string source = """
            module BlockPolicy
              1.times do
                puts module_function
                def inside; 'inside'; end
              end
              def after; 'after'; end
            end
            puts BlockPolicy.inside, BlockPolicy.after
            class BlockPolicyHost
              include BlockPolicy
              def implicit; [inside, after]; end
            end
            puts BlockPolicyHost.new.implicit
            begin
              BlockPolicyHost.new.inside
            rescue NoMethodError => error
              puts error.class
            end
            begin
              BlockPolicyHost.new.after
            rescue NoMethodError => error
              puts error.class
            end
            """;

        Assert.Equal("\ninside\nafter\ninside\nafter\nNoMethodError\nNoMethodError\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ModuleFunctionCopiesAnIncludedMethodButItsSingletonSuperUsesSingletonAncestors(bool json)
    {
        const string source = """
            module ParentFunctions
              def inherited_value; 'parent'; end
            end
            module ChildFunctions
              include ParentFunctions
              puts module_function(:inherited_value)
            end
            puts ChildFunctions.inherited_value
            class ChildFunctionsHost
              include ChildFunctions
              def implicit; inherited_value; end
            end
            puts ChildFunctionsHost.new.implicit
            begin
              ChildFunctionsHost.new.inherited_value
            rescue NoMethodError => error
              puts error.class
            end
            module BaseFunctions
              def value; 'base'; end
              module_function :value
            end
            module DerivedFunctions
              include BaseFunctions
              def value; "derived(#{super})"; end
              module_function :value
            end
            begin
              DerivedFunctions.value
            rescue NoMethodError => error
              puts error.class
            end
            puts BaseFunctions.value
            """;

        Assert.Equal("inherited_value\nparent\nparent\nNoMethodError\nNoMethodError\nbase\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IncludedAncestorSnapshotDoesNotFollowLaterRedefinition(bool json)
    {
        const string source = """
            module ParentSnapshot
              def value; 'old'; end
            end
            module ChildSnapshot
              include ParentSnapshot
              module_function :value
            end
            module ParentSnapshot
              def value; 'new'; end
            end
            puts ChildSnapshot.value
            class SnapshotHost
              include ChildSnapshot
              def implicit; value; end
            end
            puts SnapshotHost.new.implicit
            begin
              SnapshotHost.new.value
            rescue NoMethodError => error
              puts error.class
            end
            """;

        Assert.Equal("old\nnew\nNoMethodError\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ModuleFunctionIsPrivateAndRejectsUnknownMethods(bool json)
    {
        const string source = """
            module Errors
              def known; 'known'; end
              begin
                module_function :missing
              rescue NameError => error
                puts error.class
              end
            end
            begin
              Errors.module_function :known
            rescue NoMethodError => error
              puts error.class
            end
            class NotAModule
              puts defined?(module_function)
              begin
                module_function
              rescue NameError => error
                puts error.class
              end
            end
            """;

        Assert.Equal("NameError\nNoMethodError\n\nNameError\n", Run(source, json));
    }

    private static string Run(string source, bool json)
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        using var script = json ? interpreter.PrepareJson(source) : interpreter.Prepare(source);
        script.Execute();
        return output.ToString();
    }
}
