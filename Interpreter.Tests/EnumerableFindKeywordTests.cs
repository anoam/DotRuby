using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableFindKeywordTests
{
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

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
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.True(expected == output.ToString(), $"Unexpected output for {name}:\n{output}");
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("arguments", """
            class Search
              include Enumerable
            end

            source = Search.new
            payload = [:before]
            keywords = {k: payload}
            positional = {k: :positional}
            find = source.find(**keywords)
            detect = source.detect(k: :named)
            hash_arg = source.find(positional, **{})
            empty = source.detect(**{})
            kwargs_and_extra = find.each(:extra)
            keywords[:k] = :changed
            payload << :after

            class Search
              def find(arg = :omitted, k: :default)
                puts :find, arg.class, k
                yield self
              end
              private :find

              def detect(arg = :omitted, k: :default)
                puts :detect, arg, k
                yield self
              end
              private :detect
            end

            puts(find.each { |owner| owner.equal?(source) })
            puts(detect.each { break :left })
            puts(empty.each { :empty })
            puts(hash_arg.each { :positional })
            class Search
              def find(*values)
                hash = values[0]
                puts :replacement, hash[:k], values[1], hash.equal?($positional)
                hash[:k] = :updated
                yield :entry
              end
              private :find
            end
            $positional = positional
            puts(find.each { |entry| entry })
            puts(find.each { |entry| entry })
            puts(kwargs_and_extra.each { :appended })
            puts(hash_arg.each { :single })
            puts positional[:k]
            """, """
            find
            Symbol
            before
            after
            true
            detect
            omitted
            named
            left
            detect
            omitted
            default
            empty
            find
            Hash
            default
            positional
            replacement
            before
            after

            false
            entry
            replacement
            before
            after

            false
            entry
            replacement
            before
            after
            extra
            false
            appended
            replacement
            positional

            true
            single
            updated
            """ + "\n"),
        ("fallback", """
            class Search
              include Enumerable
              def each
                puts :each
                yield k: :yielded
              ensure
                puts :ensure
              end
              private :each
            end

            class Hash
              def call
                $fallback = self
                puts :fallback, self[:k]
                :exhausted
              end
              private :call
            end

            def form(value = :omitted, k: :default)
              puts value.class, k
            end
            source = Search.new
            enum = source.detect(k: :input)
            puts enum.size.nil?, enum.each.equal?(enum)
            puts(enum.each { |entry| form(entry); false })
            form($fallback)
            $fallback.clear
            puts(enum.each { form($fallback); false }.nil?)
            $fallback[:k] = :input

            class Search
              def detect(value = :omitted, k: :default)
                form($fallback)
                puts value.class, k
                yield :done
              end
              private :detect
            end
            puts(enum.each { |entry| entry })
            $fallback.clear
            puts(enum.each { |entry| entry })
            $fallback[:k] = :restored
            puts(enum.each { |entry| entry })
            """, """
            true
            true
            each
            Hash
            default
            ensure
            fallback
            input
            exhausted
            Hash
            default
            each
            Hash
            default
            ensure
            true
            Hash
            default
            Symbol
            input
            done
            Hash
            default
            Symbol
            default
            done
            Hash
            default
            Symbol
            restored
            done
            """ + "\n"),
        ("immediate", """
            class InputSearch
              include Enumerable
              def each(*args)
                puts :each, args.length
                yield **{}
                yield k: :yielded
              ensure
                puts :ensure
              end
            end

            class Hash
              def call
                puts :fallback, self[:k]
                :exhausted
              end
              private :call
            end

            def form(value = :omitted, k: :default)
              puts value.class, k
            end
            source = InputSearch.new
            puts(source.find(k: :input) do |entry|
              form(entry)
              if entry
                puts entry[:k]
                break :early
              end
              false
            end)
            puts(source.detect(k: :input) { false })
            puts(source.find(-> { :zero }, **{}) { false })
            begin
              source.detect(:first, k: :input)
            rescue ArgumentError => error
              puts error.message
            end
            begin
              source.find(:first, k: :input) { puts :unexpected }
            rescue ArgumentError => error
              puts error.message
            end
            """, """
            each
            0
            NilClass
            default
            Hash
            default
            yielded
            ensure
            early
            each
            0
            ensure
            fallback
            input
            exhausted
            each
            0
            ensure
            zero
            wrong number of arguments (given 2, expected 0..1)
            wrong number of arguments (given 2, expected 0..1)
            """ + "\n"),
    ];
}
