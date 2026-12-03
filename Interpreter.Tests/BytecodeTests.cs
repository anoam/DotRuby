using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class BytecodeTests
{
    [Theory]
    [InlineData("i = 0; while i < 100; i += 1; end; i", "", "100")]
    [InlineData("i = 0; begin; i += 1; end while false; i", "", "1")]
    [InlineData("i = 2; i -= 1 until i <= 0; i", "", "0")]
    [InlineData("x = 1; y = x; if y; puts \"текст\", y; else; puts 0; end; y", "текст\n1\n", "1")]
    [InlineData("n = 1; n += (n = 3); n", "", "4")]
    [InlineData("puts nil&.puts(missing()); self.puts 2; 3", "\n2\n", "3")]
    [InlineData("a = a; puts a; a = 9223372036854775807 + 1", "\n", "9223372036854775808")]
    [InlineData("i = 0; result = while i < 4; i += 1; puts 1, (next if i < 3), (break i if true); end; puts result, i; result", "3\n3\n", "3")]
    [InlineData("puts 1, (while true; puts 8, (break 4 if true); end), 2; 7", "1\n4\n2\n", "7")]
    [InlineData("a = 1; [7].each { |x| a += 1; redo if a == 2; next if a == 3; puts x }; a", "", "3")]
    [InlineData("class Outer; N = 1; [2].each { |x| class Inner; puts N; end; puts x }; end; 3", "1\n2\n", "3")]
    [InlineData("[1, 2, 3].each { |x| y = y; puts 9, (next if x == 1), x, y; y = x }; 3",
        "9\n\n2\n\n9\n\n3\n\n", "3")]
    [InlineData("puts 8, (3.times { |i| puts i, (loop { break 4 }); break 5 if i == 1 }), 9; 5",
        "0\n4\n1\n4\n8\n5\n9\n", "5")]
    public void PreparedBytecodeProducesExpectedResultAndStartsWithFreshLocals(string source, string output, string value)
    {
        using var vmOutput = new StringWriter();
        using var vm = new RubyInterpreter(vmOutput).Prepare(source);

        for (var run = 0; run < 2; run++)
        {
            var vmValue = Assert.IsType<RubyInteger>(vm.Execute());
            Assert.Equal(value, vmValue.Value.ToString());
        }

        Assert.Equal(output + output, vmOutput.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NegationDispatchesToOverriddenMethod(bool json)
    {
        const string source = """
            class CustomNegation
              def !
                7
              end
            end
            item = CustomNegation.new
            puts !item
            puts(not item)
            """;
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);

        script.Execute();

        Assert.Equal("7\n7\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MultipleAssignmentEvaluatesTheRightSideBeforeWritingCapturedLocals(bool json)
    {
        const string source = """
            x = 1
            y = 2
            [0].each { x, y = y, x }
            puts x, y
            values = [3]
            puts((x, y = values) == values)
            puts x, y
            x, y = nil
            puts x, y
            """;
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);

        script.Execute();

        Assert.Equal("2\n1\ntrue\n3\n\n\n\n", output.ToString());
    }

    [Fact]
    public void ArrayAppendPreservesIdentityAndEachObservesNewElements()
    {
        const string source = """
            a = [1]
            b = a
            result = a << 2
            result << 3
            b.each do |item|
              puts item
              a << 4 if item == 1
            end
            puts a == [1, 2, 3, 4]
            puts [[1], [2]] == [[1], [3]]
            left = []
            right = []
            left << left
            right << right
            puts left == right
            puts left
            """;
        using var output = new StringWriter();
        new RubyInterpreter(output).Execute(source);

        Assert.Equal("1\n2\n3\n4\ntrue\nfalse\ntrue\n[...]\n", output.ToString());
    }

    [Theory]
    [InlineData("puts missing", "NameError", 5, "undefined local variable or method")]
    [InlineData("puts missing()", "NoMethodError", 5, "undefined method")]
    [InlineData("receiver = self; receiver.puts 1", "NoMethodError", 17, "private method")]
    public void BytecodePreservesCallDiagnostics(string source, string errorClass, int offset, string message)
    {
        var interpreter = new RubyInterpreter(TextWriter.Null);
        using var vm = interpreter.Prepare(source);
        var actual = Assert.Throws<RubyRaisedException>(() => vm.Execute());

        Assert.Equal(errorClass, actual.Error.Class.Name);
        Assert.Contains(message, actual.Message);
        Assert.Equal(offset, actual.ByteOffset);
    }

    [Fact]
    public void UnsupportedExpressionsFailOnlyWhenReached()
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);

        using var vm = interpreter.Prepare("if false; def self.skipped; end; end; puts 1; def self.reached; end");
        var error = Assert.Throws<RubyExecutionException>(() => vm.Execute());

        Assert.Contains("Unsupported Ruby syntax: singleton method definition", error.Message);
        Assert.Equal("1\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UserMethodsUseFreshFramesAndReceiverState(bool json)
    {
        const string source = """
            class Counter
              STEP = 2
              def initialize(start)
                @value = start
                99
              end
              def increment
                previous = previous
                puts previous
                [STEP].each { |step| @value += step }
                @value
              end
            end
            class Child < Counter
              STEP = 10
            end
            a = Child.new(1)
            b = Counter.new(5)
            puts a.increment, a.increment, b.increment
            """;
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);

        script.Execute();
        script.Execute();

        Assert.Equal("\n\n\n3\n5\n7\n\n\n\n3\n5\n7\n", output.ToString());
    }

    [Theory]
    [InlineData("+", "3")]
    [InlineData("<", "true")]
    [InlineData("<=", "true")]
    [InlineData(">", "false")]
    [InlineData(">=", "false")]
    [InlineData("==", "false")]
    public void RedefinitionInvalidatesPreparedIntegerOperator(string operation, string initial)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output);
        using var script = runtime.Prepare($"puts 1 {operation} 2");

        script.Execute();
        runtime.Execute($"class Integer; def {operation}(right); self; end; end");
        script.Execute();

        using var other = new RubyInterpreter(output).Prepare($"puts 1 {operation} 2");
        other.Execute();
        Assert.Equal($"{initial}\n1\n{initial}\n", output.ToString());
    }

    [Fact]
    public void InitializeIsPrivateAndReceivesConstructorArguments()
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        runtime.Execute("class Counter; def initialize(value); @value = value; end; end");

        var arity = Assert.Throws<RubyRaisedException>(() => runtime.Execute("Counter.new"));
        Assert.Equal("ArgumentError", arity.Error.Class.Name);
        Assert.Contains("given 0, expected 1", arity.Message);
        var visibility = Assert.Throws<RubyRaisedException>(() => runtime.Execute("Counter.new(1).initialize(2)"));
        Assert.Contains("private method `initialize'", visibility.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SuperTraversesPrependsClassIncludesAndSuperclass(bool json)
    {
        const string source = """
            class Base
              def f(n); n; end
            end
            module Inner
              STEP = 2
              def f(n); super(n + STEP); end
            end
            module Outer
              include Inner
              def f(n); n += 4; super; end
            end
            module First
              def f(n); super(n + 8); end
            end
            class Child < Base
              include Outer, Inner
              prepend First
              def f(n); super(n + 16); end
            end
            puts Child.ancestors, Child.new.f(1), Child::STEP
            """;
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);
        script.Execute();
        script.Execute();
        const string expected = "First\nChild\nOuter\nInner\nBase\nObject\nKernel\nBasicObject\n31\n2\n";
        Assert.Equal(expected + expected, output.ToString());
    }

    [Fact]
    public void ReopenedModuleUpdatesExistingMixinsAndPreservesSuperPositions()
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output);
        runtime.Execute("""
            class Base
              def f; 1; end
            end
            module Layer
              def f; super() + 2; end
            end
            class Child < Base
              include Layer
              prepend Layer
            end
            puts Child.new.f
            module Layer
              def f; super + 4; end
            end
            module Extra
              def g; 8; end
            end
            module Layer
              include Extra
            end
            puts Child.new.f, Child.new.g
            """);
        Assert.Equal("5\n9\n8\n", output.ToString());
    }

    [Fact]
    public void PrependingIntoIntegerInvalidatesPreparedOperators()
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output);
        using var script = runtime.Prepare("puts 1 + 2, 1 < 2");
        script.Execute();
        runtime.Execute("""
            module Override
              def +(n); super(n - -1); end
              def <(n); false; end
            end
            class Integer
              prepend Override
            end
            """);
        script.Execute();
        Assert.Equal("3\ntrue\n4\nfalse\n", output.ToString());
    }

    [Fact]
    public void LateIncludeCanRepeatAnAncestorBeforeTheEmbedding()
    {
        using var output = new StringWriter();
        new RubyInterpreter(output).Execute("""
            module A; end
            module B; end
            class C; include A; end
            C.include B
            A.include B
            puts C.ancestors
            """);
        Assert.Equal("C\nB\nA\nB\nObject\nKernel\nBasicObject\n", output.ToString());
    }

    [Theory]
    [InlineData("module A; include A; end", "cyclic include")]
    [InlineData("module A; end; module B; prepend A; end; module A; include B; end", "cyclic include")]
    [InlineData("class A; end; class B; include A; end", "expects a Module")]
    public void MixinsRejectInvalidAncestors(string source, string message)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Assert.Contains(message, Assert.Throws<RubyExecutionException>(() => runtime.Execute(source)).Message);
    }
}
