using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashToStringTests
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
            h = {}
            s = h.to_s { raise "unexpected block" }
            s << "!"
            puts s, h.to_s, h.to_s.encoding.name, h.to_s.equal?(h.to_s)
            leaf = {1 => 2}
            puts leaf.to_s, leaf.to_s.encoding.name
            h[:a] = leaf
            h[:b] = [leaf, h]
            puts h.to_s, (..h).to_s, (h...).to_s
            """, """
            {}!
            {}
            US-ASCII
            false
            {1=>2}
            US-ASCII
            {:a=>{1=>2}, :b=>[{1=>2}, {...}]}
            ..{:a=>{1=>2}, :b=>[{1=>2}, {...}]}
            {:a=>{1=>2}, :b=>[{1=>2}, {...}]}...
            """ + "\n"),
        ("02-callbacks", """
            class Key
              def inspect
                puts "key"
                class << $value
                  def inspect
                    begin
                      yield
                    rescue LocalJumpError
                      return "current"
                    end
                  end
                  private :inspect
                end
                "key"
              end
              private :inspect
            end
            $value = Object.new
            h = {Key.new => $value}
            class << h
              def inspect; "single"; end
            end
            puts h.inspect, h.to_s { raise "forwarded" }, {0 => h}.to_s
            class Hash
              def inspect; "new inspect"; end
            end
            puts h.to_s, {1 => {2 => 3}}.to_s
            class Hash
              def to_s; "new text"; end
            end
            puts (..h).to_s
            """, """
            key
            single
            {key=>current}
            {0=>single}
            key
            {key=>current}
            {1=>new inspect}
            ..new text
            """ + "\n"),
        ("03-traversal", """
            class Key
              def inspect
                puts "key"
                case $action
                when :edit
                  $owner[self] = :next
                  $owner[:b] = :updated
                  $owner.delete(:c)
                when :insert
                  $owner[:new] = 3
                when :clear
                  $owner.clear
                when :raise
                  raise "interrupted"
                when :reenter
                  return $owner.to_s
                end
                "key"
              end
            end
            key = Key.new
            [:edit, :insert, :clear, :raise, :reenter].each do |action|
              $action = action
              $owner = {key => :old, :b => 1, :c => 2}
              begin
                puts $owner.to_s
              rescue RuntimeError => e
                puts e.message
              end
              $action = nil
              $owner[:finally] = :ok
              puts $owner.to_s
            end
            """, """
            key
            {key=>:old, :b=>:updated}
            key
            {key=>:next, :b=>:updated, :finally=>:ok}
            key
            can't add a new key into hash during iteration
            key
            {key=>:old, :b=>1, :c=>2, :finally=>:ok}
            key
            {key=>:old}
            {:finally=>:ok}
            key
            interrupted
            key
            {key=>:old, :b=>1, :c=>2, :finally=>:ok}
            key
            {{...}=>:old, :b=>1, :c=>2}
            key
            {key=>:old, :b=>1, :c=>2, :finally=>:ok}
            """ + "\n"),
        ("04-bytes", """
            class Text
              def initialize(value); @v = value; end
              def inspect; @v; end
            end
            class Converted
              def to_s; "converted"; end
              private :to_s
            end
            def show(h)
              s = h.to_s
              puts s.class, s.encoding.name, s.valid_encoding?, s.bytes.join(",")
            end
            show({Text.new("x".b) => 0})
            show({Text.new("x".b) => Text.new("é")})
            show({Text.new("\xff".b) => 1})
            show({0 => Text.new("\xff".force_encoding("UTF-8"))})
            show({Text.new(Converted.new) => 0})
            """, """
            String
            ASCII-8BIT
            true
            123,120,61,62,48,125
            String
            UTF-8
            true
            123,120,61,62,195,169,125
            String
            US-ASCII
            true
            123,92,120,70,70,61,62,49,125
            String
            UTF-8
            false
            123,48,61,62,255,125
            String
            UTF-8
            true
            123,99,111,110,118,101,114,116,101,100,61,62,48,125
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
              {}.to_s(1, 2) { :to_s }
            rescue ArgumentError => error
              puts error.message
            end
            begin
              {1=>2}.inspect(k: 1) { :inspect }
            rescue ArgumentError => error
              puts error.message
            end
            begin
              {}.to_s(k: 1)
            rescue ArgumentError => error
              puts error.message
            end
            puts({}.to_s(**{}) { raise "unexpected block" })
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
            {}
            """ + "\n"),
        ("06-string-symbol", """
            class String
              def inspect; "str"; end
            end
            class Symbol
              def inspect; "sym"; end
            end
            puts({"text" => [:key, {:tag => "value"}]}.to_s)
            class String
              def inspect; raise "inspect callback"; end
            end
            begin
              puts({"a" => 1})
            rescue RuntimeError => error
              puts error.message
            end
            """, """
            {str=>[sym, {sym=>str}]}
            inspect callback
            """ + "\n"),
        ("07-version-format", """
            puts({:foo => 1, :"a b" => 2, 3 => 4}.to_s)
            """, """
            {:foo=>1, :"a b"=>2, 3=>4}
            """ + "\n"),
        ("08-insertion-error", """
            class KeyEdit
              def inspect
                case $active
                when :plain
                  $owner[:new] = 2
                when :block
                  $owner.[]=(:new, 2) { :setter_block }
                end
                "key"
              end
            end
            class RuntimeError
              def initialize(text)
                puts text, text.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts "no block"
                end
                super("checked")
              end
            end
            $owner = {KeyEdit.new => :original}
            [:plain, :block].each do |mode|
              $active = mode
              begin
                puts $owner.to_s { :display_block }
              rescue RuntimeError => e
                puts e.message
              end
            end
            $active = false
            $owner[:new] = 3
            puts $owner.to_s
            """, """
            can't add a new key into hash during iteration
            ASCII-8BIT
            no block
            checked
            can't add a new key into hash during iteration
            ASCII-8BIT
            setter_block
            checked
            {key=>:original, :new=>3}
            """ + "\n"),
        ("09-table-change", """
            class RuntimeError
              def initialize(text)
                puts text, text.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts "no block"
                end
                super("converted")
              end
            end
            class GrowTable
              def inspect
                if $grow
                  [8].tally($owner)
                  puts "growth complete"
                end
                "key"
              end
            end
            $owner = {0 => GrowTable.new}
            7.times { |i| $owner[i+1] = i }
            $grow = true
            begin
              puts $owner.to_s { :display_block }
            rescue RuntimeError => e
              puts e.message
            end
            $grow = false
            puts $owner.to_s
            """, """
            growth complete
            hash representation was changed during iteration
            ASCII-8BIT
            display_block
            converted
            {0=>key, 1=>0, 2=>1, 3=>2, 4=>3, 5=>4, 6=>5, 7=>6, 8=>1}
            """ + "\n")
    ];
}
