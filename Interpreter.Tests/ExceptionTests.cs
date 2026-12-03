using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ExceptionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RescueRetriesBodyAndRunsElseAndEnsureOnce(bool json)
    {
        const string source = """
            class Custom < StandardError
              def initialize(text)
                super("custom #{text}")
              end
            end
            n = 0
            result = begin
              n += 1
              raise Custom, "bad" if n < 2
              0
            rescue ArgumentError
              puts "wrong clause"
            rescue TypeError, Custom => error
              puts error.class, error.message, $!.message
              retry
            else
              4
            ensure
              puts "ensure", $!
            end
            x = missing() rescue 3
            puts result, x, error.message
            """;
        AssertOutput(source, "Custom\ncustom bad\ncustom bad\nensure\n\n4\n3\ncustom bad\n", json);
    }

    [Fact]
    public void EnsureRunsOnReturnAndCanReplaceTheResult()
    {
        const string source = """
            def f
              2.times do
                begin
                  return 8
                ensure
                  puts "block"
                end
              end
            ensure
              puts "method"
            end
            def g
              return 1
            ensure
              return 2
            end
            puts f, g
            """;
        AssertOutput(source, "block\nmethod\n8\n2\n");
    }

    [Fact]
    public void LoopAndBlockTransfersUnwindEnsureBeforeResuming()
    {
        const string source = """
            i = 0
            result = while true
              begin
                i += 1
                redo if i == 1
                next if i == 2
                break 7
              ensure
                puts i
              end
            end
            puts result
            result = 4.times do |j|
              begin
                next if j == 0
                break 9
              ensure
                puts j
              end
            end
            puts result
            """;
        AssertOutput(source, "1\n2\n3\n7\n0\n1\n9\n");
    }

    [Fact]
    public void RaisedErrorsInRescueOrElseReachOuterHandler()
    {
        const string source = """
            begin
              begin
                raise "first"
              rescue
                raise
              ensure
                puts $!.message
              end
            rescue RuntimeError => error
              puts error.message
            end
            begin
              begin
                1
              rescue
                puts "wrong handler"
              else
                raise "else"
              end
            rescue RuntimeError => error
              puts error.message
            end
            puts $!
            """;
        AssertOutput(source, "first\nfirst\nelse\n\n");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CatchUsesInnermostMatchingTagAndRunsEnsure(bool json)
    {
        const string source = """
            def exit_now
              throw :ok, 42
            ensure
              puts "method"
            end
            result = catch(:ok) do
              value = catch(:ok) do
                begin
                  exit_now
                rescue
                  puts "wrong"
                ensure
                  puts "block"
                end
              end
              puts value
              7
            end
            puts result
            puts(catch { |tag| throw tag, 19 })
            """;
        AssertOutput(source, "method\nblock\n42\n7\n19\n", json);
    }

    [Fact]
    public void UnmatchedThrowIsRescuableAndRetainsTagAndValue()
    {
        const string source = """
            begin
              catch("tag") { throw "tag", 4 }
            rescue UncaughtThrowError => error
              puts error.class, error.tag, error.value
            end
            tag = "tag"
            puts(catch(tag) { throw tag, 5 })
            """;
        AssertOutput(source, "UncaughtThrowError\ntag\n4\n5\n");
    }

    private static void AssertOutput(string source, string expected, bool json = false)
    {
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);
        script.Execute();
        script.Execute();
        Assert.Equal(expected + expected, output.ToString());
    }
}
