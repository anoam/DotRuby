using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeConstructionTests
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
        ("01-construction", """
            class Child < Range
              def initialize(left, right)
                puts [self.begin, self.end, exclude_end?].inspect
                puts super(left, right, yield).inspect
                @mark = :ready
              end
              def mark; @mark; end
            end
            a = 'a'
            b = 'c'
            r = Child.new(a, b) { 0 }
            puts [r.class, r.begin.equal?(a), r.end.equal?(b), r.exclude_end?, r.mark].inspect
            begin
              r.initialize(1, 2)
            rescue NoMethodError
              puts 'private'
            end
            [false, nil, '', 0].each { |flag| puts Range.new(nil, nil, flag).exclude_end? }
            puts Range.new(1, 3).equal?(Range.new(1, 3))
            class Range
              def initialize(*args); @args = args; end
            end
            r = Range.new(4, 5)
            puts [r.begin, r.end, r.exclude_end?, (4...5).inspect].inspect
            """, """
            [nil, nil, false]
            nil
            [Child, true, true, true, :ready]
            private
            false
            false
            true
            true
            false
            [nil, nil, false, "4...5"]
            """ + "\n"),
        ("02-comparison", """
            $log = ->(name, other) { puts [name, other].inspect }
            class Left < BasicObject
              def method_missing(name, other)
                $log.call(name, other)
                $value
              end
            end
            [nil, false, :unordered].each do |value|
              $value = value
              left = Left.new
              begin
                puts Range.new(left, 9).end, (left..9).end
              rescue ArgumentError => error
                puts error.message
              end
            end
            class Integer
              def <=>(other); puts :compare; false; end
            end
            high = 4611686018427387903
            [[high, 0], [1, high + 1], [high + 1, high], [nil, high+1], [high+1, nil]].each do |pair|
              puts Range.new(*pair).exclude_end?
            end
            """, """
            [:<=>, 9]
            bad value for range
            [:<=>, 9]
            [:<=>, 9]
            9
            9
            [:<=>, 9]
            [:<=>, 9]
            9
            9
            false
            compare
            false
            compare
            false
            false
            false
            """ + "\n"),
        ("03-reentry", """
            class EmptyRange < Range
              def initialize(*args); super(*args) unless args.empty?; end
              def fill(*args); initialize(*args); end
            end
            class LeftEdge
              def initialize(owner, reply); @owner = owner; @reply = reply; end
              def <=>(right)
                puts [@owner.begin, @owner.end, @owner.exclude_end?].inspect
                @owner.fill(6, 8, true)
                @reply
              end
            end
            [false, nil].each do |reply|
              r = EmptyRange.new
              e = LeftEdge.new(r, reply)
              begin
                puts r.fill(e, 2).inspect
              rescue ArgumentError => error
                puts error.message
              end
              puts [r.begin.equal?(e), r.end, r.exclude_end?].inspect
              begin
                r.fill(nil, nil)
              rescue NameError => error
                puts error.message
              end
            end
            r = EmptyRange.new
            begin
              r.fill('a', 2)
            rescue ArgumentError
              puts r.fill(nil, nil, true).inspect
            end
            puts r.exclude_end?
            """, """
            [nil, nil, false]
            nil
            [true, 2, false]
            `initialize' called twice
            [nil, nil, false]
            bad value for range
            [false, 8, true]
            `initialize' called twice
            nil
            true
            """ + "\n"),
        ("04-freeze", """
            class Range
              def mark; @mark = :written; end
              def again(*a); initialize(*a) { :original }; end
            end
            class ChildRange < Range; end
            class ArgumentError
              def initialize(m); puts [m, yield].inspect; super(m); end
            end
            class FrozenError
              def initialize(m); puts m.inspect; super; end
            end
            r = Range.new(1, 2)
            begin
              r.again(1)
            rescue ArgumentError => e
              puts e.message
            end
            begin
              r.again(5, 6)
            rescue FrozenError => e
              puts e.message
            end
            begin
              (2...4).mark
            rescue FrozenError => e
              puts e.message
            end
            begin
              class << r
                def mark; :override; end
              end
            rescue FrozenError => e
              puts e.message
            end
            puts ChildRange.new(2, 4).mark
            module EarlySingleton
              def initialize(a, b)
                class << self
                  def special; :eigen; end
                end
                super(a, b)
              end
            end
            class Range; prepend EarlySingleton; end
            s = Range.new(6, 7)
            puts [s.special, s.mark].inspect
            begin
              s.again(1, 2)
            rescue NameError => error
              puts error.message
            end
            """, """
            ["wrong number of arguments (given 1, expected 2..3)", :original]
            wrong number of arguments (given 1, expected 2..3)
            "can't modify frozen Range: "
            can't modify frozen Range: 1..2
            "can't modify frozen Range: "
            can't modify frozen Range: 2...4
            "can't modify frozen object: 1..2"
            can't modify frozen object: 1..2
            written
            [:eigen, :written]
            `initialize' called twice
            """ + "\n"),
        ("05-singleton-allocator", """
            class Grandchild < Range; end
            class TypeError
              def initialize(message)
                puts [message, message.encoding.name, yield].inspect
                super(message)
              end
            end
            [Range.new(2, 4), Grandchild.new(3, 5)].each do |r|
              eigenclass = class << r; self; end
              begin
                eigenclass.new { :original }
              rescue => e
                puts [e.class, e.message].inspect
              end
            end
            """, """
            ["can't create instance of singleton class", "ASCII-8BIT", :original]
            [TypeError, "can't create instance of singleton class"]
            ["can't create instance of singleton class", "ASCII-8BIT", :original]
            [TypeError, "can't create instance of singleton class"]
            """ + "\n"),
    ];
}
