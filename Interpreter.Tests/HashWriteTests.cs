using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashWriteTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WritesMutateAliasesReturnValuesAndPreserveKeyOrder(bool json)
    {
        const string source = """
            hash = {"first" => 1, :second => 2}
            other = hash
            value = Object.new
            puts (hash[:third] = value) == value
            puts hash.[]=("first".b, 4)
            puts other[:third] == value, other["first"]
            hash[:third] = 3
            puts hash
            """;
        Assert.Equal("true\n4\ntrue\n4\n{\"first\"=>4, :second=>2, :third=>3}\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NewStringKeysAreSnapshotsAndUpdatesKeepOriginalStoredKey(bool json)
    {
        const string source = """
            key = "abc"
            hash = {}
            hash[key] = 1
            key.tr!("a", "d")
            replacement = "abc".b
            hash[replacement] = 2
            replacement.tr!("a", "e")
            puts hash["abc"], hash[key] == nil, hash[replacement] == nil, hash
            invalid = "\xDC".b
            hash[invalid] = 3
            invalid.tr!("\xDC".b, "A".b)
            puts hash["\xDC".b], hash["\xDC"] == nil
            puts hash["é"] = 4
            puts hash["é".b] == nil
            """;
        Assert.Equal("2\ntrue\ntrue\n{\"abc\"=>2}\n3\ntrue\n4\ntrue\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WritesUseExistingKeyEqualityDomains(bool json)
    {
        const string source = """
            hash = {}
            object = Object.new
            big = 9223372036854775808
            hash[:x] = 1
            hash["x"] = 2
            hash[3] = 3
            hash[big] = 4
            hash[object] = 5
            hash[big + 0] = 6
            hash[nil] = 7
            hash[true] = 8
            hash[false] = 9
            puts hash[:x], hash["x"], hash[3], hash[big], hash[object]
            puts hash[Object.new] == nil, hash[nil], hash[true], hash[false]
            """;
        Assert.Equal("1\n2\n3\n6\n5\ntrue\n7\n8\n9\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SetterSyntaxKeepsRhsButExplicitCallReturnsOverrideResult(bool json)
    {
        const string source = """
            class Hash
              def []=(key, value)
                puts key, value
                :override
              end
            end
            def receiver(hash)
              puts :receiver
              hash
            end
            def key
              puts :key
              :k
            end
            def value
              puts :value
              42
            end
            hash = {}
            puts(receiver(hash)[key] = value)
            puts hash.[]=(:k, 43)
            puts(hash[*[:k]] = 44)
            puts hash[:k] == nil
            """;
        Assert.Equal("receiver\nkey\nvalue\nk\n42\n42\nk\n43\noverride\nk\n44\n44\ntrue\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrongArityRaisesRubyArgumentErrorWithoutMutation(bool json)
    {
        const string source = """
            hash = {:a => 1}
            begin
              hash.[]=()
            rescue ArgumentError => error
              puts error.message
            end
            begin
              hash.[]=(:a)
            rescue ArgumentError => error
              puts error.message
            end
            begin
              hash.[]=(:a, 2, 3)
            rescue ArgumentError => error
              puts error.message
            end
            puts hash
            """;
        Assert.Equal("wrong number of arguments (given 0, expected 2)\nwrong number of arguments (given 1, expected 2)\nwrong number of arguments (given 3, expected 2)\n{:a=>1}\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AssignmentPreservesHashRhsAndSafeNavigationSkipsArguments(bool json)
    {
        const string source = """
            hash = {}
            value = {:a => 1}
            puts((hash[:x] = value) == value)
            puts hash[:x] == value
            missing = nil
            def fail
              raise "must not evaluate"
            end
            puts(missing&.[]=(fail, fail) == nil)
            class Setter
              def value=(value)
                :ignored
              end
            end
            puts(Setter.new.value = 7)
            """;
        Assert.Equal("true\ntrue\ntrue\n7\n", Run(source, json));
    }

    private static string Run(string source, bool json)
    {
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);
        script.Execute();
        return output.ToString();
    }
}
