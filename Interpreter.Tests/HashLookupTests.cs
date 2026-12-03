using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashLookupTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MixedKeysRetainEqualityDomainsWhenReplacingEntries(bool json)
    {
        const string source = """
            object = Object.new
            other = Object.new
            big = 9223372036854775808
            hash = {"x" => 1, :x => 2, 3 => 3, big => 4, object => 5,
                    "x".b => 6, 3 => 7, big + 0 => 8, object => 9}
            puts hash["x"], hash[:x], hash[3], hash[big + 0], hash[object]
            puts hash[other] == nil, hash[4] == nil, hash[:missing] == nil
            puts hash["missing"] == nil
            """;
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal("6\n2\n7\n8\n9\ntrue\ntrue\ntrue\ntrue\n", output.ToString());
    }
}
