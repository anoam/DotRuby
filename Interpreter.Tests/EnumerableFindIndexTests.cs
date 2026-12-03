using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableFindIndexTests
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
        var actual = output.ToString();
        Assert.True(expected == Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(actual))),
            $"Unexpected output for {name}:\n{actual}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItemWarningFollowsNativeVerbosityStates(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source)
        {
            using var code = runtime.PrepareBytecode(source, useJson: json);
            code.Execute();
        }

        Run("""
            $quiet = nil
            $normal = false
            $verbose = true
            class << Warning
              def warn(message)
                puts 'warning'
              end
            end
            class WarningStateEntries
              include Enumerable
              def each
                puts 'each'
                yield 1
              end
            end
            """);
        var globals = (IDictionary)typeof(RubyInterpreter)
            .GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        foreach (var state in new[] { "$quiet", "$normal", "$verbose" })
        {
            globals["$VERBOSE"] = globals[state];
            Run("puts WarningStateEntries.new.find_index(1) { raise 'unused' }");
        }

        Assert.Equal("each\n0\nwarning\neach\n0\nwarning\neach\n0\n", output.ToString());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("yield-modes", """
            class Entries
              include Enumerable
              def each
                puts((yield).nil?)
                puts((yield nil).nil?)
                puts((yield **{}).nil?)
                puts((yield $empty).nil?)
                puts((yield k: 7).nil?)
                puts((yield $marker, **{}).nil?)
                puts((yield $marker, k: 8).nil?)
                puts((yield $marker, $empty).nil?)
                puts((yield $marker, 2, 3, 4, 5).nil?)
                puts((yield [$marker, 2]).nil?)
                :ignored
              end
              private :each
            end

            class Receiver
              def probe(value = nil, k: 0)
                puts value.class, k
              end
            end

            $empty = {}
            $marker = []
            entries = Entries.new
            puts entries.find_index { |first, second|
              puts first.class, second.class
              puts first.equal?($empty) if first.is_a?(Hash) && first.empty?
              puts first.equal?($marker) if first.is_a?(Array) && first.empty?
              Receiver.new.probe(first) if first.is_a?(Hash)
              Receiver.new.probe(second) if second.is_a?(Hash)
              false
            }.nil?
            puts entries.find_index(nil)
            puts entries.find_index($empty)
            puts entries.find_index([$marker, 2, 3, 4, 5])
            puts entries.find_index(k: 7)
            puts entries.find_index(**{}) { true }
            puts({1 => 2, 3 => 4}.find_index { |k, v| v == 4 })
            puts({1 => 2, 3 => 4}.find_index([3, 4]))
            """, "dfb89e6908b49573819ca5f5fd573f6a44c02c0b67fbe0928ff27ab13b49f3a6"),
        ("equality", """
            class Wanted
              def ==(other)
                raise 'wrong equality receiver'
              end
            end

            class Entry
              def ==(other)
                puts 'left equality', other.equal?($wanted)
                class << self
                  def ==(other)
                    puts 'current equality'
                    0
                  end
                end
                false
              end
              private :==
            end

            class EqualityEntries
              include Enumerable
              def each
                entry = Entry.new
                puts((yield entry).nil?)
                yield entry
                puts 'unexpected tail'
              end
            end
            $wanted = Wanted.new
            puts EqualityEntries.new.find_index($wanted)

            class IdentityEntry
              def ==(other)
                raise 'identity bypass failed'
              end
            end
            class IdentityEntries
              include Enumerable
              def each
                yield $same
              end
            end
            $same = IdentityEntry.new
            puts IdentityEntries.new.find_index($same)

            class Array
              def ==(other)
                puts 'packed equality', length, self[0].equal?($shallow), other.equal?($wanted)
                $previous_tuple = $last_tuple
                $last_tuple = self
                self << :mutation
                !$previous_tuple.nil?
              end
            end
            class TupleEntries
              include Enumerable
              def each
                yield $shallow, 2, 3, 4
                yield $shallow, 2, 3, 4
              end
            end
            $shallow = []
            puts TupleEntries.new.find_index($wanted)
            puts $previous_tuple.equal?($last_tuple), $last_tuple.length
            """, "36a12c241d755e636a672ea4be08a364674ce914593739c1cc5e648d200e1207"),
        ("control", """
            class ControlEntries
              include Enumerable
              def each
                begin
                  yield 1
                  yield 2
                rescue RuntimeError
                  puts 'rescued predicate'
                  yield 3
                ensure
                  puts 'each ensure'
                end
              end
            end

            entries = ControlEntries.new
            puts(entries.find_index { break 17 })
            def return_from_search
              ControlEntries.new.find_index { return 19 }
              21
            end
            puts return_from_search
            puts catch(:search) { entries.find_index { throw :search, 23 }; 25 }
            puts entries.find_index { |x| next x == 2 }
            tries = 0
            puts entries.find_index { tries = tries + 1; redo if tries == 1; true }
            puts tries
            puts entries.find_index { |x| raise 'failure before increment' if x == 1; x == 3 }

            class RepeatedEnsure
              include Enumerable
              def each
                begin
                  begin
                    yield 1
                  ensure
                    puts((yield 2).nil?)
                  end
                rescue Exception
                  puts 'unexpected rescue'
                ensure
                  yield 3
                  puts 'unexpected tail'
                end
              end
            end
            puts RepeatedEnsure.new.find_index { |x| puts x; x != 2 }

            class ReturningEnsure
              include Enumerable
              def each
                begin
                  yield 1
                ensure
                  puts((yield 2).nil?)
                  return 99
                end
              end
            end
            puts ReturningEnsure.new.find_index { |x| x == 1 }
            """, "06bc6e92927a0436a129e6aa3ff09ce8fedc64eedc824a30b0ad2af30dd71d78"),
        ("retained", """
            class RetainedEntries
              include Enumerable
              def each
                $late = ->(x) { yield x }
                puts((yield 1).nil?)
                puts((yield 2).nil?)
              end
            end
            entries = RetainedEntries.new
            puts entries.find_index { |x|
              puts x
              if x == 1
                puts $late.call(5).nil?
                puts [7, 8].each.find_index(8)
              end
              x == 2 || x == 9
            }
            puts $late.call(7).nil?
            begin
              $late.call(9)
            rescue LocalJumpError => error
              puts error.message
            end

            class ReentrantEquality
              def ==(other)
                puts @kind, other
                if @kind == :first
                  puts $item_callback.call($false_entry).nil?
                end
                @kind == :first || @kind == :later
              end
              def initialize(kind)
                @kind = kind
              end
            end
            class ReentrantItems
              include Enumerable
              def each
                $item_callback = ->(x) { yield x }
                yield ReentrantEquality.new(:first)
              end
            end
            $false_entry = ReentrantEquality.new(:falsey)
            puts ReentrantItems.new.find_index(:item)
            puts $item_callback.call($false_entry).nil?
            begin
              $item_callback.call(ReentrantEquality.new(:later))
            rescue LocalJumpError => error
              puts error.message
            end
            """, "5865fb3740b5d3472759b2203627f5ffb29c0878341df1e2ecf84a429d6e2a7f"),
        ("dispatch", """
            class DispatchEntries
              include Enumerable
              def each
                puts 'original each'
                yield 11
              end
              def size
                raise 'unexpected size lookup'
              end
              private :each
              private :size
            end

            entries = DispatchEntries.new
            saved = entries.find_index(**{})
            puts saved.class, saved.each.equal?(saved), saved.size.nil?
            class DispatchEntries
              def each
                puts 'current each'
                yield 12
                yield 13
              end
            end
            puts saved.each { |x| x == 13 }
            copy = saved.each(13)
            puts copy.size.nil?, copy.each.equal?(copy)
            class DispatchEntries
              def find_index
                puts 'current method'
                yield 14
              end
              private :find_index
            end
            puts saved.each { |x| x == 14 }

            class MissingEntries
              include Enumerable
              def method_missing(name, *arguments)
                puts name, arguments.length
                puts((yield 3).nil?)
                yield 4
              end
              private :method_missing
            end
            class InheritedEntries < MissingEntries
              def find_index(item)
                puts 'super search'
                super
              end
            end
            puts InheritedEntries.new.find_index(4)
            begin
              MissingEntries.new.find_index(1, 2) { raise 'unused' }
            rescue ArgumentError => error
              puts error.message
            end
            class NoEach
              include Enumerable
            end
            begin
              NoEach.new.find_index(1)
            rescue NoMethodError => error
              puts error.class
            end

            array = [1, 2]
            class << array
              def each
                puts 'array each'
                yield 19
              end
            end
            puts array.find_index(2), array.index(2), array.find_index(19).nil?
            class Array
              def find_index(item)
                super
              end
            end
            puts array.find_index(19)
            """, "c2b4425c7e05bfa13d743b940bb71762d3182bbb22634ce45d2716d57e8f9171"),
        ("warning", """
            class WarningEntries
              include Enumerable
              def each
                puts 'original each'
                yield 9
              end
            end
            $warning_entries = WarningEntries.new
            class << Warning
              def warn(message)
                puts 'warning'
                class << $warning_entries
                  def each
                    puts 'replacement each'
                    yield 8
                    yield 9
                  end
                end
              end
            end
            puts $warning_entries.find_index(9) { raise 'unused block' }
            class EmptyEntries
              include Enumerable
              def each
                puts 'empty each'
              end
            end
            puts EmptyEntries.new.find_index(9) { raise 'unused block' }.nil?
            begin
              EmptyEntries.new.find_index(9, 8) { raise 'unused block' }
            rescue ArgumentError => error
              puts error.message
            end
            class << Warning
              def warn(message)
                raise 'warning failed first'
              end
            end
            begin
              WarningEntries.new.find_index(9) { true }
            rescue RuntimeError => error
              puts error.message
            end
            """, "ce3d5eb29be9c0664b07ecbac21d89860e6821dd662b5084ce0ab9ad0b516dd0"),
    ];
}
