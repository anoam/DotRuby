using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableEachEntryTests
{
    private static readonly (string Name, string Source, string NativeOutput)[] Fixtures =
    [
        ("entries", """
            def observe(payload=:missing, k: :default)
              puts payload.class, k
            end

            class Entries
              include Enumerable

              def each(*args, **kw)
                puts args.length, args[0].equal?($source), kw.length
                puts((yield).nil?)
                puts((yield nil).nil?)
                puts((yield $source).nil?)
                puts((yield **$source).nil?)
                puts((yield **$empty).nil?)
                puts((yield $empty).nil?)
                puts((yield $item, **$empty).nil?)
                puts((yield $item, $source).nil?)
                puts((yield $item, **$source).nil?)
                :each_result
              end

              private :each
            end

            $item = [11, 12]
            $nested = [7]
            $source = {k: 8, nested: $nested}
            $empty = {}
            e = Entries.new
            entries = []
            r = e.each_entry($source) { |entry| entries << entry; :block_result }
            puts r.equal?(e), entries.length, entries[0].nil?, entries[1].nil?
            puts entries[2].equal?($source), entries[3].equal?($source)
            observe(entries[2]); observe(entries[3])
            puts entries[3][:nested].equal?($nested), entries[4].nil?, entries[5].equal?($empty)
            puts entries[6].equal?($item), entries[7][0].equal?($item), entries[7][1].equal?($source)
            puts entries[8][0].equal?($item), entries[8][1].equal?($source)
            puts entries[8][1][:nested].equal?($nested), entries[7].equal?(entries[8])
            observe(entries[7][1]); observe(entries[8][1])
            entries[8][1][:k] = 90
            entries[8][1][:nested] << 19
            puts $source[:k], $nested.length

            class PrivateDispatch
              include Enumerable
              def each(x, y)
                puts 'private each', x, y
                yield [1, 2], **$empty
                yield 3, 4
                yield
              end
              private :each
            end

            class SuperDispatch < PrivateDispatch
              def each_entry(x, y)
                puts 'super'
                super
              end
            end

            s = SuperDispatch.new
            puts s.each_entry(7, 8) { |x, y| puts x, y }.equal?(s)
            begin
              s.each_entry(9, 10, 11) {}
            rescue ArgumentError => error
              puts error.class
            end

            class MissingEach
              include Enumerable
              def method_missing(name, *args, **kw)
                puts name, args.length, kw.length, args[0][:k]
                puts((yield 15, 16).nil?)
              end
              private :method_missing
            end

            m = MissingEach.new
            puts m.each_entry(k: 17) { |x, y| puts x, y; 19 }.equal?(m)
            puts m.each_entry(k: 18).each { |x, y| puts x, y; 20 }.equal?(m)

            array = [1, 2]
            class << array
              def each
                puts((yield 21, 22).nil?)
              end
            end
            puts array.each_entry { |x, y| puts x, y; 23 }.equal?(array)
            hash = {25 => 26}
            puts hash.each_entry { |x, y| puts x, y; 27 }.equal?(hash)
            class EmptyEntries
              include Enumerable
              def each; false; end
            end
            empty = EmptyEntries.new
            puts empty.each_entry { raise 'eager block' }.equal?(empty)
            """,
            "21a426c1e62c623a56f51523d4ee0571a6e7fdf6980600924d793d7e1fb540cf"),
        ("replay", """
            def positional(payload=:missing, k: :default)
              puts payload.equal?($saved), k
              :fallback
            end

            class ReplayEntries
              include Enumerable

              def each
                raise 'eager traversal'
              end

              def size
                puts 'size'
                false
              end

              private :each
              private :size
            end

            item = ReplayEntries.new
            $empty = {}
            $payload = [7]
            $positional = {k: 2, payload: $payload}
            $entry = item.each_entry(k: 1, payload: $payload)
            positional_enum = item.each_entry($positional)
            empty_enum = item.each_entry(**$empty)
            positional_empty = item.each_entry($empty)
            copy = $entry.each(10, k: 3)
            puts $entry.class, $entry.each.equal?($entry), !copy.equal?($entry)
            puts $entry.size.equal?(false), empty_enum.size.equal?(false), copy.size.nil?

            class ReplayEntries
              def each(*args, **kw)
                puts 'current each', args.length, kw.length
                if args.length > 0
                  first = args[0]
                  puts first.equal?($saved), first.equal?($positional), first.equal?($empty)
                  unless first.equal?($empty)
                    puts first[:payload].equal?($payload)
                  end
                  if first[:k]
                    first[:k] = first[:k] + 1
                    yield first[:k]
                  end
                  if args.length == 3
                    puts args[1], args[2][:k]
                  end
                  $saved = first
                end
                :each_value
              end

              def size
                puts 'current size'
                $current_size
              end

              private :each
              private :size
            end

            $current_size = Object.new
            puts $entry.size.equal?($current_size), copy.size.nil?
            puts positional_empty.each { raise 'unexpected entry' }.equal?(item)
            puts empty_enum.each { raise 'unexpected entry' }.equal?(item)
            puts positional_enum.each { |x| puts x }.equal?(item)
            puts $positional[:k]
            puts $entry.each { |x| puts x; 33 }.equal?(item)
            puts copy.each { |x| puts x; 34 }.equal?(item)
            puts $entry.each { |x| puts x; 35 }.equal?(item)
            positional($saved)

            $level = 0
            $fail = false
            class ReplayEntries
              def each_entry(*args, k: :default, payload: :default, fallback: positional($saved), **kw)
                puts 'replacement', args.length, k, payload.equal?($payload), fallback, kw.length
                positional($saved)
                if args.length > 0
                  puts args[0].equal?($saved), args[0].equal?($positional), args[0].equal?($empty)
                end
                if args.length == 0 && k != :default && $level == 0
                  $level = 1
                  $saved[:k] = k + 1
                  $entry.each { |x, y| puts 'nested', x, y }
                  $level = 0
                  positional($saved)
                  raise 'replacement failure' if $fail
                end
                yield 41, 42
                :replacement_return
              end
              private :each_entry
            end

            puts $entry.each { |x, y| puts 'outer', x, y }
            puts copy.each { |x, y| puts 'copy', x, y }
            puts positional_enum.each { |x, y| puts 'positional', x, y }
            puts empty_enum.each { |x, y| puts 'empty splat', x, y }
            puts positional_empty.each { |x, y| puts 'empty positional', x, y }
            $fail = true
            begin
              $entry.each {}
            rescue RuntimeError => error
              puts error.message
            end
            positional($saved)
            puts $entry.size.equal?($current_size)

            class ReplayEntries
              def each_entry(h)
                puts 'positional replacement', h.equal?($saved), h[:payload].equal?($payload)
                h[:k] = 99
                h[:payload] << 8
                puts $saved[:k], $payload.length
                :copied
              end
            end
            puts $entry.each {}
            """,
            "cfb30463ac67204b2fa253939713c30321d048d30758b3716114e75905b7af35"),
        ("controls", """
            class ControlledEntries
              include Enumerable

              def each
                $late = ->(x) { yield x, 20 }
                begin
                  puts((yield 1, 10).nil?)
                  puts((yield 3, 30).nil?)
                ensure
                  puts 'each ensure'
                  puts((yield 9, 90).nil?)
                end
                99
              end
            end

            e = ControlledEntries.new
            count = 0
            puts e.each_entry { |pair|
              first = pair[0]
              puts first, pair[1]
              count = count + 1
              if count == 1
                pair[1] = 11
                redo
              end
              puts $late.call(2).nil? if first == 1
              next 71
            }.equal?(e)
            puts 'late', $late.call(4).nil?, count
            puts e.each_entry { |x, y|
              begin
                break 17 if x == 1
                puts x, y
              ensure
                puts 'block ensure'
              end
            }

            def exit_entries(e)
              e.each_entry { |x, y| return 21 if x == 1; puts x, y }
              29
            end

            puts exit_entries(e)
            puts catch(:entry_tag) {
              e.each_entry { |x, y| throw :entry_tag, 31 if x == 1; puts x, y }
              39
            }
            begin
              e.each_entry { |x, y| raise 'entry failure' if x == 1; puts x, y }
            rescue RuntimeError => error
              puts error.message
            end

            class SaveEntries
              include Enumerable
              def each
                $late_exit = ->() { yield 51 }
                false
              end
            end
            s = SaveEntries.new
            puts s.each_entry { break 59 }.equal?(s)
            begin
              $late_exit.call
            rescue LocalJumpError => error
              puts error.message
            end
            def escape_entries(s)
              s.each_entry { return 61 }
            end
            puts escape_entries(s).equal?(s)
            begin
              $late_exit.call
            rescue LocalJumpError => error
              puts error.message
            end
            """,
            "4fc3a13736971f8f3890d7085ce444cbb3b5f0fda4f9900b48d3914a257d2823"),
        ("sizing", """
            class SizedEntries
              include Enumerable
              def each(*args, **kw)
                if args.length > 0 && args[0].class == Hash
                  $captured = args[0]
                end
                puts args.length, kw.length
                puts args[0] if args.length == 1 && args[0].class == Integer
                yield 11
              end
              def size
                21
              end
              private :size
            end
            s = SizedEntries.new
            $empty = {}
            empty = s.each_entry(**$empty)
            copy = empty.each(23)
            unchanged = empty.each(**$empty)
            puts unchanged.equal?(empty), empty.size, copy.size.nil?
            puts copy.each { |x| puts x; 27 }.equal?(s)
            original = s.each_entry(k: 29)
            puts original.each { |x| puts x }.equal?(s)
            $captured.clear
            puts original.each { |x| puts x }.equal?(s)

            class SizedEntries
              def each_entry(*args, **kw)
                puts 'current replacement', args.length, kw.length
                puts args[0] if args.length == 1
                yield 31
                35
              end
              def respond_to?(name, priv)
                puts name, priv
                false
              end
              private :each_entry
            end
            puts copy.each { |x| puts x }
            puts original.each { |x| puts x }
            puts empty.size.nil?
            class MissingSize
              include Enumerable
              def respond_to_missing?(name, priv)
                puts name, priv
                true
              end
              def method_missing(name, *args)
                puts name, args.length
                :missing_size
              end
              private :respond_to_missing?
              private :method_missing
            end
            puts MissingSize.new.each_entry(37).size
            class NoSize
              include Enumerable
            end
            puts NoSize.new.each_entry(39).size.nil?
            class BrokenSize
              include Enumerable
              def size
                raise 'size failure'
              end
              private :size
            end
            begin
              BrokenSize.new.each_entry(41).size
            rescue RuntimeError => error
              puts error.message
            end
            """,
            "1a746f9b15d4dbd79097d4c7042be36d853f292072d6a7d6215f01b069592221"),
        ("emptied-alias", """
            class EmptiedEntry
              include Enumerable
              def each(*args)
                if args.length == 1
                  $alias = args[0]
                  $alias.clear
                end
                puts args.length
                verify_empty_alias($alias)
                yield :entry
              end
              def verify_empty_alias(value=:missing, flag: :default)
                puts value.equal?($alias), value.class, flag
              end
              private :each
            end
            source = EmptiedEntry.new
            entries = source.each_entry(flag: :original)
            2.times do
              puts entries.each { |item| puts item }.equal?(source)
              source.verify_empty_alias($alias)
            end
            """,
            "bd46e29da1090c1530772b119483cf59a58af35c0bb38ec45061ee95c49ed725"),
    ];

    public static IEnumerable<object[]> Cases()
    {
        foreach (var (name, source, nativeOutput) in Fixtures)
            foreach (var json in new[] { false, true })
                foreach (var optimize in new[] { false, true })
                    foreach (var exits in new[] { false, true })
                        yield return [name, source, nativeOutput, json, optimize, exits];
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize, bool exits)
    {
        Assert.NotEmpty(name);
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = exits });
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }

    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RawBlockArityAndPackedArrayIdentity(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var code = runtime.PrepareBytecode("""
            class RawEntries
              include Enumerable

              def each
                puts((yield).nil?)
                puts((yield nil).nil?)
                puts((yield **$empty).nil?)
                puts((yield $empty).nil?)
                puts((yield **$given).nil?)
                puts((yield $given).nil?)
                puts((yield $payload, **$empty).nil?)
                puts((yield $payload, $empty).nil?)
                puts((yield $payload, **$given).nil?)
                puts((yield $payload, 2, 3, 4, 5).nil?)
                puts((yield $payload, $empty).nil?)
                :ignored
              end

              private :each
            end

            $empty = {}
            $given = {k: 14, payload: []}
            $payload = [13]
            $source = RawEntries.new
            $raw_return = 99
            """, useJson: json);
        code.Execute();

        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", Members)!.GetValue(runtime)!;
        var recorder = new RawYieldRecorder(globals["$raw_return"]!);
        var rubyValue = globals["$raw_return"]!.GetType();
        var rubyBlock = typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyBlock")!;
        var capture = typeof(RawYieldRecorder).GetMethod(nameof(RawYieldRecorder.Capture))!
            .MakeGenericMethod(rubyValue).CreateDelegate(rubyBlock, recorder);
        var array = rubyValue.MakeArrayType();
        var noArguments = Expression.New(typeof(ReadOnlySpan<>).MakeGenericType(rubyValue).GetConstructor([array])!,
            Expression.Constant(Array.CreateInstance(rubyValue, 0), array));
        var receiver = Expression.Parameter(typeof(object));
        var dispatch = typeof(RubyInterpreter).GetMethod("InvokeEnumerableProtocol", Members)!;
        var call = Expression.Call(Expression.Constant(runtime), dispatch, Expression.Convert(receiver, rubyValue),
            Expression.Constant("each_entry"), noArguments, Expression.Constant(capture, rubyBlock));
        var invoke = Expression.Lambda<Func<object, object>>(Expression.Convert(call, typeof(object)), receiver).Compile();

        var result = invoke(globals["$source"]!);

        Assert.Same(Reference(globals["$source"]!), Reference(result));
        Assert.Equal(string.Concat(Enumerable.Repeat("true\n", 11)), output.ToString());
        var values = recorder.Values;
        Assert.Equal(new[] { 0, 1, 0, 1, 1, 1, 1, 1, 1, 1, 1 }, values.Select(args => args.Length));
        var empty = Reference(globals["$empty"]!);
        var given = Reference(globals["$given"]!);
        var payload = Reference(globals["$payload"]!);
        Assert.Same(empty, Reference(values[3][0]));
        Assert.NotSame(given, Reference(values[4][0]));
        Assert.Same(given, Reference(values[5][0]));
        Assert.Same(payload, Reference(values[6][0]));

        var pair = Reference(values[7][0]);
        var keywordPair = Reference(values[8][0]);
        var wideTuple = Reference(values[9][0]);
        var repeatedPair = Reference(values[10][0]);
        var type = payload.GetType();
        var count = type.GetProperty("Count", Members)!;
        var capacity = type.GetField("nativeCapacity", Members)!;
        var buffer = type.GetField("buffer", Members)!;
        Assert.IsType(type, pair);
        Assert.NotSame(pair, repeatedPair);
        Assert.Equal(2, count.GetValue(pair));
        Assert.Equal(3, capacity.GetValue(pair));
        Assert.Equal(5, count.GetValue(wideTuple));
        Assert.Equal(8, capacity.GetValue(wideTuple));
        var pairValues = (Array)buffer.GetValue(pair)!;
        var keywordValues = (Array)buffer.GetValue(keywordPair)!;
        var wideValues = (Array)buffer.GetValue(wideTuple)!;
        Assert.Same(payload, Reference(pairValues.GetValue(0)!));
        Assert.Same(empty, Reference(pairValues.GetValue(1)!));
        Assert.Same(payload, Reference(keywordValues.GetValue(0)!));
        Assert.NotSame(given, Reference(keywordValues.GetValue(1)!));
        Assert.Same(payload, Reference(wideValues.GetValue(0)!));
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class RawYieldRecorder(object returnValue)
    {
        public List<object[]> Values { get; } = [];

        public TValue Capture<TValue>(ReadOnlySpan<TValue> arguments) where TValue : struct
        {
            Values.Add(arguments.ToArray().Cast<object>().ToArray());
            return (TValue)returnValue;
        }
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
