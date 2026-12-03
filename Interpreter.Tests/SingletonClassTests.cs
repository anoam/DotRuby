using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class SingletonClassTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChangingIntegerPlusVisibilityInvalidatesPreparedFastPath(bool json)
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        using var script = json ? interpreter.PrepareJson("puts 1 + 2") : interpreter.Prepare("puts 1 + 2");

        script.Execute();
        Assert.Equal("3\n", output.ToString());

        interpreter.Execute("class Integer; private :+; end");

        var error = Assert.Throws<RubyRaisedException>(() => script.Execute());
        Assert.Equal("NoMethodError", error.Error.Class.Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SingletonMethodsBelongToOneObjectAndReopenWithSuper(bool json)
    {
        const string source = """
            class Nominal
              def step; 20; end
            end
            first = Nominal.new
            second = Nominal.new
            eigen = class << first
              def step; super + 1; end
              private def hidden; 40; end
              def visible; hidden + 2; end
              self
            end
            puts first.step, second.step, first.visible
            puts first.class == Nominal, eigen.class == Class, eigen.superclass == Nominal
            puts defined?(first.visible), defined?(second.visible)
            begin
              first.hidden
            rescue NoMethodError => error
              puts error.class
            end
            puts eigen == (class << first; self; end)
            """;

        Assert.Equal("21\n20\n42\ntrue\ntrue\ntrue\nmethod\n\nNoMethodError\ntrue\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SingletonClassesPreserveClassMethodInheritanceAndDynamicPrivateDispatch(bool json)
    {
        const string source = """
            class Parent
              class << self
                def message; :parent; end
              end
            end
            class Child < Parent; end
            puts Child.message, Child.class
            puts (class << Child; self; end).superclass == (class << Parent; self; end)
            class Visibility
              class << self
                def private(method); puts method; end
              end
              private def value; :visible; end
            end
            puts Visibility.new.value
            """;

        Assert.Equal("parent\nClass\ntrue\nvalue\nvisible\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BuiltInClassMethodsInheritThroughTheirSingletonClasses(bool json)
    {
        const string source = """
            class << Numeric
              def numeric_ancestor; :numeric; end
            end
            puts Integer.numeric_ancestor, Float.numeric_ancestor
            puts (class << Integer; self; end).superclass == (class << Numeric; self; end)
            puts (class << Float; self; end).superclass == (class << Numeric; self; end)
            """;

        Assert.Equal("numeric\nnumeric\ntrue\ntrue\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExistingSingletonClassesAreUsedForSpecialValuesAndImmediateValuesAreRejected(bool json)
    {
        const string source = """
            puts (class << nil; self; end) == NilClass
            puts (class << true; self; end) == TrueClass
            puts (class << false; self; end) == FalseClass
            [1, 4611686018427388417, 2.0, :name].each do |value|
              begin
                class << value
                  nil
                end
              rescue TypeError => error
                puts error.message
              end
            end
            """;

        Assert.Equal("true\ntrue\ntrue\ncan't define singleton\ncan't define singleton\ncan't define singleton\ncan't define singleton\n",
            Run(source, json));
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
