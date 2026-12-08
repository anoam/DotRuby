using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayToStringTests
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
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.True(expected == output.ToString(), $"Unexpected output for {name}:\n{output}");
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("01-layout", """
            a = []
            text = a.to_s { raise "block" }
            text << "!"
            puts text, a.to_s, a.to_s.encoding.name, a.to_s.equal?(a.to_s)
            leaf = [2]
            a << 1 << leaf << leaf
            puts a.to_s, (..a).to_s, (a...).to_s
            a << a
            puts a.to_s
            b = []
            c = [b]
            b << c
            puts c.to_s
            """, """
            []!
            []
            US-ASCII
            false
            [1, [2], [2]]
            ..[1, [2], [2]]
            [1, [2], [2]]...
            [1, [2], [2], [...]]
            [[[...]]]
            """ + "\n"),
        ("02-lookup", """
            class Piece
              def to_s; raise "element to_s"; end
              def inspect
                begin
                  yield
                rescue LocalJumpError
                  return "private-inspect"
                end
              end
              private :inspect
            end
            a = [Piece.new, [3]]
            class << a
              def inspect; "singleton"; end
            end
            puts a.inspect, a.to_s { raise "forwarded block" }, [a].to_s
            class Array
              def inspect; "replacement"; end
            end
            puts a.to_s, [1].to_s, [[1]].to_s, (..a).to_s
            class Array
              def to_s; "new to_s"; end
            end
            puts a.to_s, (..a).to_s
            """, """
            singleton
            [private-inspect, [3]]
            [singleton]
            [private-inspect, replacement]
            [1]
            [replacement]
            ..[private-inspect, replacement]
            new to_s
            ..new to_s
            """ + "\n"),
        ("03-live", """
            class Edit
              def inspect
                puts "callback"
                case $action
                when :grow
                  $owner[1] = :changed
                  $owner << :added
                when :clear
                  $owner.clear
                when :fail
                  raise "interrupted"
                when :reenter
                  return $owner.to_s
                end
                "seen"
              end
            end
            edit = Edit.new
            [:grow, :clear, :fail, :reenter].each do |action|
              $action = action
              $owner = [edit, :old]
              begin
                puts $owner.to_s
              rescue RuntimeError => e
                puts e.message
                $action = nil
                puts $owner.to_s
              end
            end
            begin
              $owner.to_s(1)
            rescue ArgumentError => e
              puts e.message
            end
            begin
              $owner.to_s(k: 1)
            rescue ArgumentError => e
              puts e.message
            end
            puts $owner.to_s(**{})
            """, """
            callback
            [seen, :changed, :added]
            callback
            [seen]
            callback
            interrupted
            callback
            [seen, :old]
            callback
            [[...], :old]
            wrong number of arguments (given 1, expected 0)
            wrong number of arguments (given 1, expected 0)
            callback
            [[...], :old]
            """ + "\n"),
        ("04-bytes", """
            class InspectedBytes
              def initialize(bytes); @bytes = bytes; end
              def inspect; @bytes; end
            end
            def show(array)
              text = array.to_s
              puts text.encoding.name, text.valid_encoding?, text.bytes.join(",")
            end
            show([InspectedBytes.new("x".b)])
            show([InspectedBytes.new("\xff".b)])
            show([InspectedBytes.new("\xff".force_encoding("UTF-8"))])
            show([InspectedBytes.new("x".b), InspectedBytes.new("é")])
            show(["é", :x])
            class InspectionResult
              def to_s; "converted"; end
              private :to_s
            end
            show([InspectedBytes.new(InspectionResult.new)])
            """, """
            ASCII-8BIT
            true
            91,120,93
            US-ASCII
            true
            91,92,120,70,70,93
            UTF-8
            false
            91,255,93
            UTF-8
            true
            91,120,44,32,195,169,93
            UTF-8
            true
            91,34,195,169,34,44,32,58,120,93
            UTF-8
            true
            91,99,111,110,118,101,114,116,101,100,93
            """ + "\n"),
        ("05-arity", """
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts "no block"
                end
                super("custom")
              end
            end
            begin
              [1].to_s(1, 2) { :to_s }
            rescue ArgumentError => error
              puts error.message
            end
            begin
              [].inspect(key: 1) { :inspect }
            rescue ArgumentError => error
              puts error.message
            end
            begin
              [].to_s(nil)
            rescue ArgumentError => error
              puts error.message
            end
            """, """
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            to_s
            custom
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            inspect
            custom
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            no block
            custom
            """ + "\n")
    ];
}
