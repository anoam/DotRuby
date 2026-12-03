using System.Globalization;
using System.Numerics;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RubyInterpreterTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClassBodyHasItsOwnSelfAndLocalsAndReopeningKeepsIdentity(bool useJson)
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        const string source = """
            x = 1
            result = class Parent
              x = 2
              puts self, x
              self
            end
            class Child < Parent
              puts self.name, superclass
            end
            class Child
              puts superclass
            end
            puts x
            result
            """;
        using var script = useJson ? interpreter.PrepareJson(source) : interpreter.Prepare(source);

        var parent = Assert.IsType<RubyClass>(script.Execute());

        Assert.Equal("Parent", parent.Name);
        Assert.Same(parent, interpreter.Execute("Parent"));
        Assert.Same(parent, Assert.IsType<RubyClass>(interpreter.Execute("Child")).Superclass);
        Assert.Same(parent, script.Execute());
        Assert.Equal("Parent\n2\nChild\nParent\nParent\n1\nParent\n2\nChild\nParent\nParent\n1\n", output.ToString());
        Assert.Equal("NilClass", interpreter.Execute("class Empty; end").Class.Name);
    }

    [Theory]
    [InlineData("class Outer; N = 7; class Inner; puts N; end; end; puts Outer::Inner, ::Outer::N", "7\nOuter::Inner\n7\n")]
    [InlineData("class Parent; N = 1; end; class Child < Parent; puts N; end; puts Child::N", "1\n1\n")]
    [InlineData("class Outer; class Inner; end; end; class Outer::Inner; puts self; end", "Outer::Inner\n")]
    public void ClassDeclarationsUseLexicalAndQualifiedConstantLookup(string source, string expected)
    {
        using var output = new StringWriter();
        new RubyInterpreter(output).Execute(source);

        Assert.Equal(expected, output.ToString());
    }

    [Theory]
    [InlineData("class A; end; class A < String; end", "TypeError", "superclass mismatch")]
    [InlineData("class A < 1; end", "TypeError", "superclass must be an instance of Class")]
    [InlineData("A = 1; class A; end", "TypeError", "A is not a class")]
    [InlineData("class A < Missing; end", "NameError", "uninitialized constant Missing")]
    [InlineData("x = 1; class A; x; end", "NameError", "undefined local variable or method")]
    [InlineData("class Outer; N = 7; end; class Outer::Inner; N; end", "NameError", "uninitialized constant Outer::Inner::N")]
    public void ClassDeclarationErrorsAreRubyErrors(string source, string errorClass, string message)
    {
        var interpreter = new RubyInterpreter(TextWriter.Null);

        var error = Assert.Throws<RubyRaisedException>(() => interpreter.Execute(source));

        Assert.Equal(errorClass, error.Error.Class.Name);
        Assert.Contains(message, error.Message);
    }

    [Fact]
    public void ClassIsRegisteredBeforeItsBodyRuns()
    {
        var interpreter = new RubyInterpreter(TextWriter.Null);

        var error = Assert.Throws<RubyRaisedException>(() =>
            interpreter.Execute("class A; BeforeFailure = A; missing; end"));

        var rubyClass = Assert.IsType<RubyClass>(interpreter.Execute("A"));
        Assert.Same(rubyClass, interpreter.Execute("A::BeforeFailure"));
        Assert.Same(rubyClass, Assert.IsType<RubyNameError>(error.Error).Receiver);
    }

    [Theory]
    [InlineData("a = 1 + 3", "4")]
    [InlineData("a = 1 + 3\na = a + 0x10\na", "20")]
    [InlineData("a = 9223372036854775807 + 1", "9223372036854775808")]
    [InlineData("a = 4611686018427387903 + 1", "4611686018427387904")]
    [InlineData("a = -4611686018427387904 - 1", "-4611686018427387905")]
    [InlineData("a = -4611686018427387904 + -4611686018427387904", "-9223372036854775808")]
    [InlineData("a = 4611686018427387904 - 4611686018427387904", "0")]
    public void IntegerAssignmentReturnsTheValueWithoutPrinting(string source, string expected)
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);

        var result = Assert.IsType<RubyInteger>(interpreter.Execute(source));

        Assert.Equal("Integer", result.Class.Name);
        Assert.Equal(BigInteger.Parse(expected, CultureInfo.InvariantCulture), result.Value);
        Assert.Equal("", output.ToString());
    }

    [Theory]
    [InlineData("""puts "Hellow world" """, "Hellow world\n")]
    [InlineData("a = 1 + 3\nputs a", "4\n")]
    [InlineData("""self.puts(1, nil, "already\n")""", "1\n\nalready\n")]
    [InlineData("puts", "\n")]
    [InlineData("a = a\nputs a", "\n")]
    [InlineData("a = a; b = 0; puts a, b, [0, -1]; if b; puts 1; end", "\n0\n0\n-1\n1\n")]
    [InlineData("a = 4611686018427387904; puts a > 4611686018427387903, a == 4611686018427387904, a - 1", "true\ntrue\n4611686018427387903\n")]
    [InlineData("число = 7\nкопия = число\nчисло = 9\nputs копия, число", "7\n9\n")]
    [InlineData("a = puts \"side effect\"\na = 2\nputs a", "side effect\n2\n")]
    [InlineData("foo = 1\nputs \"Это: #{foo}\"", "Это: 1\n")]
    [InlineData("""puts "x#{}:#{nil}:#{1; 2}" """, "x::2\n")]
    [InlineData("""puts "outer #{"inner #{1 + 3}"}!" """, "outer inner 4!\n")]
    [InlineData("""puts "\#{missing}" """, "#{missing}\n")]
    [InlineData("a = 1\nputs \"#{a = a + 3}:#{a}\"\nputs a", "4:4\n4\n")]
    [InlineData("n = 0; puts \"#{n += 1}:#{n += 1}:#{n += 1}:#{n += 1}\"; puts n", "1:2:3:4\n4\n")]
    [InlineData("s = \"аб\"; old = s; s = \"#{s}x\"; puts old, s, \"#{nil}\"", "аб\nабx\n\n")]
    [InlineData("i = 0\nwhile i < 3\n  puts i\n  i += 1\nend\nputs i", "0\n1\n2\n3\n")]
    [InlineData("i = 3; i -= 1 until i <= 0; puts i", "0\n")]
    [InlineData("puts 9 while false; puts 9 until true; puts 1", "1\n")]
    [InlineData("begin; puts 1; end while false; begin; puts 2; end until true", "1\n2\n")]
    [InlineData("puts (while 0; break 7; end), (while nil; end)", "7\n\n")]
    [InlineData("i = 0; while i < 4; i += 1; next if i == 2; puts i; break if i >= 3; end", "1\n3\n")]
    [InlineData("i = 0; while i < 1; i += 1; redo if i == 1; puts i; end", "2\n")]
    [InlineData("puts (while true; a = until false; break 2; end; break a + 3; end)", "5\n")]
    [InlineData("puts (while (break 3; true); end), true, false", "3\ntrue\nfalse\n")]
    [InlineData("i = 0; while i < 2; i += 1; next puts i; end; puts i", "1\n2\n2\n")]
    [InlineData("i = 0; until i > 1; i += 1; unless i == 1; puts 2; else; puts 1; end; end", "1\n2\n")]
    [InlineData("sum = 0; 4.times { |i| sum += i }; puts sum", "6\n")]
    [InlineData("a = 1; 2.times { |i; a| a = i; 1.times { a += 2 }; puts a }; puts a", "2\n3\n1\n")]
    [InlineData("puts (loop { break 1, 2 })", "1\n2\n")]
    [InlineData("puts (loop { n = 2.times { break 3 }; break n + 1 })", "4\n")]
    [InlineData("puts (3.times { |i| next if i == 0; break i }); puts (2.times {}); puts (-1).times {}", "1\n2\n-1\n")]
    [InlineData("[[1, 2], [3]].each { |x, y| puts x, y }; for n in [4, 5]; x = n; end; puts n, x", "1\n2\n3\n\n5\n5\n")]
    [InlineData("a = 0; 2.times { for x in [1, 2]; a += x; end }; puts a", "6\n")]
    [InlineData("puts (for x in [1, 2]; next if x == 1; break x + 1; end)", "3\n")]
    public void PutsWritesRubyTextAndReturnsNil(string source, string expected)
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);

        var result = interpreter.Execute(source);

        Assert.Equal(expected, output.ToString());
        Assert.Equal("NilClass", result.Class.Name);
    }

    [Theory]
    [InlineData("2.times { a = a; puts a; a = 3 }; 2.times { puts _1 }", "\n\n0\n1\n", "Integer")]
    [InlineData("i = 0; [7].each { |x| i += 1; redo if i == 1; puts i, x }", "2\n7\n", "Array")]
    public void IteratorsReturnTheReceiverOnNormalCompletion(string source, string expected, string resultClass)
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);

        var result = interpreter.Execute(source);

        Assert.Equal(expected, output.ToString());
        Assert.Equal(resultClass, result.Class.Name);
    }

    [Theory]
    [InlineData("puts a", "NameError", 5)]
    [InlineData("puts a()", "NoMethodError", 5)]
    [InlineData("""puts "prefix #{a}" """, "NameError", 15)]
    public void FailedArgumentEvaluationRaisesBeforePuts(string source, string errorClass, int offset)
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);

        var exception = Assert.Throws<RubyRaisedException>(() => interpreter.Execute(source));

        var error = Assert.IsType<RubyNameError>(exception.Error);
        Assert.Equal(errorClass, error.Class.Name);
        Assert.Equal("a", error.Name);
        Assert.Equal(offset, exception.ByteOffset);
        Assert.Equal("", output.ToString());
    }

    [Fact]
    public void MissingMethodInsideABlockKeepsTheInnerCallError()
    {
        const string source = "1.times { missing() }";
        var interpreter = new RubyInterpreter(TextWriter.Null);

        var exception = Assert.Throws<RubyRaisedException>(() => interpreter.Execute(source));

        var error = Assert.IsType<RubyNameError>(exception.Error);
        Assert.Equal("NoMethodError", error.Class.Name);
        Assert.Equal("missing", error.Name);
        Assert.Equal(source.IndexOf("missing", StringComparison.Ordinal), exception.ByteOffset);
    }

    [Fact]
    public void PrivateVisibilityDependsOnCallSyntaxEvenForTheSameReceiver()
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);

        var exception = Assert.Throws<RubyRaisedException>(() =>
            interpreter.Execute("puts 1; self.puts 2; receiver = self; receiver.puts 3"));

        var error = Assert.IsType<RubyNameError>(exception.Error);
        Assert.Equal("NoMethodError", error.Class.Name);
        Assert.Equal("puts", error.Name);
        Assert.Same(interpreter.Execute("self"), error.Receiver);
        Assert.Contains("private method", error.Message);
        Assert.Equal("1\n2\n", output.ToString());
    }

    [Fact]
    public void SyntaxErrorUsesPrismDiagnosticAndPreventsAllExecution()
    {
        const string prefix = "puts \"до ошибки\"\n";
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);

        var exception = Assert.Throws<RubyRaisedException>(() => interpreter.Execute(prefix + "puts(1 + )"));

        Assert.Equal("SyntaxError", exception.Error.Class.Name);
        Assert.Equal("ScriptError", exception.Error.Class.Superclass?.Name);
        Assert.Contains("expected an expression after the operator", exception.Message);
        Assert.Equal(System.Text.Encoding.UTF8.GetByteCount(prefix + "puts(1 + "), exception.ByteOffset);
        Assert.Equal("", output.ToString());
        Assert.Equal("NilClass", interpreter.Execute("puts 4").Class.Name);
        Assert.Equal("4\n", output.ToString());
    }

    [Fact]
    public void PreparedScriptUsesFreshLocalsForEachRun()
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        using var script = interpreter.Prepare("a = a; puts a; a = 1; 2.times { a += 1 }; puts a");

        script.Execute();
        script.Execute();

        Assert.Equal("\n3\n\n3\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreparedScriptDefersInvalidStringHostProjectionUntilExecutionReachesIt(bool json)
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        using var script = json
            ? interpreter.PrepareJson("if false; puts \"\\xFF\"; end; puts 1; puts \"\\xFF\"")
            : interpreter.Prepare("if false; puts \"\\xFF\"; end; puts 1; puts \"\\xFF\"");

        var error = Assert.Throws<RubyExecutionException>(() => script.Execute());

        Assert.Equal("Only UTF-8 text is supported.", error.Message);
        Assert.Equal("1\n", output.ToString());
    }

    [Fact]
    public void PreparedScriptCreatesFreshStringObjects()
    {
        using var script = new RubyInterpreter(TextWriter.Null).Prepare("\"строка\"");

        var first = script.Execute();
        var second = script.Execute();

        Assert.Equal("String", first.Class.Name);
        Assert.NotSame(first, second);
    }

    [Fact]
    public void JsonAndBinaryPreparationPreserveSyntaxDiagnostics()
    {
        const string source = "puts \"до ошибки\"\nputs(1 + )";
        var interpreter = new RubyInterpreter(TextWriter.Null);

        var binary = Assert.Throws<RubyRaisedException>(() => interpreter.Prepare(source));
        var json = Assert.Throws<RubyRaisedException>(() => interpreter.PrepareJson(source));

        Assert.Equal(json.Message, binary.Message);
        Assert.Equal(json.ByteOffset, binary.ByteOffset);
        Assert.Equal("SyntaxError", binary.Error.Class.Name);
    }

    [Theory]
    [InlineData("\uFEFF# frozen_string_literal: true\r\nчисло = -0x100000000000000000001\r\nputs \"Это: #{число}\"\r\n__END__\r\ndata")]
    [InlineData("sum = 0; 4.times { |i; x| x = i; sum += x }; puts sum")]
    [InlineData("if false; def skip(x = 1.5); { key: /test/ }; end; end; puts 7")]
    public void JsonAndBinaryPreparationAgree(string source)
    {
        using var binaryOutput = new StringWriter();
        using var jsonOutput = new StringWriter();
        using var binary = new RubyInterpreter(binaryOutput).Prepare(source);
        using var json = new RubyInterpreter(jsonOutput).PrepareJson(source);

        Assert.Equal(json.Execute().Class.Name, binary.Execute().Class.Name);
        Assert.Equal(jsonOutput.ToString(), binaryOutput.ToString());
    }

    [Fact]
    public void OptimizerReplacesThePlanOnceBeforeRepeatedExecution()
    {
        var optimizer = new ReplacingOptimizer(IPlanOptimizer.CurrentContractVersion);
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output, optimizer);
        using var script = interpreter.Prepare("puts 1");

        Assert.Equal(42, Assert.IsType<RubyInteger>(script.Execute()).Value);
        Assert.Equal(42, Assert.IsType<RubyInteger>(script.Execute()).Value);
        Assert.Equal(1, optimizer.Calls);
        Assert.Empty(output.ToString());
    }

    [Theory]
    [InlineData(2)]
    [InlineData(IPlanOptimizer.CurrentContractVersion + 1)]
    public void InterpreterRejectsAnIncompatibleOptimizer(int version)
    {
        var optimizer = new ReplacingOptimizer(version);
        var error = Assert.Throws<InvalidDataException>(() => new RubyInterpreter(TextWriter.Null, optimizer));

        Assert.Contains("incompatible", error.Message);
        Assert.Equal(0, optimizer.Calls);
    }

    private sealed class ReplacingOptimizer(int contractVersion) : IPlanOptimizer
    {
        public int ContractVersion { get; } = contractVersion;
        public int Calls { get; private set; }

        public ExecutionPlan Optimize(ExecutionPlan plan)
        {
            Calls++;
            return plan with { Body = new ExecutionPlan.SmallIntegerLiteral(42) };
        }
    }

    [Fact]
    public void LocalVariablesAreScopedToOneExecution()
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        interpreter.Execute("a = 4");

        var exception = Assert.Throws<RubyRaisedException>(() => interpreter.Execute("puts a"));

        Assert.Equal("NameError", exception.Error.Class.Name);
        Assert.Equal("", output.ToString());
    }
}
