using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashFreezeTests
{
    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize, bool optimizeExits)
    {
        var actual = NumericNativeCases.Run(source, json, optimize, optimizeExits);
        Assert.True(expected == actual, $"Unexpected output for {name}:\n{actual}");
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("freeze-state", """
            h = Hash.new { |receiver, key| [receiver.frozen?, key] }.compare_by_identity
            key = "key"
            child = ["child"]
            h[key] = child
            h.instance_variable_set(:@mark, 4)
            eigen = class << h
              def marker
                @mark
              end
              def write
                @mark = 7
              end
              self
            end
            puts [h.frozen?, eigen.frozen?, h.freeze { raise 'block used' }.equal?(h), h.freeze.equal?(h), eigen.frozen?].inspect
            puts [h.class == Hash, h.frozen?, h.compare_by_identity?, h.keys[0].equal?(key), h[key].equal?(child), key.frozen?, child.frozen?, h.marker].inspect
            key << '!'
            child << 'mutable'
            puts [h[key], h['key!'], h.compare_by_identity.equal?(h), h.to_h.equal?(h)].inspect
            copy = h.merge
            copy[:new] = 9
            puts [copy.frozen?, copy.compare_by_identity?, copy.default_proc.equal?(h.default_proc), copy[:new], h.size].inspect
            class Hash
              def frozen?
                false
              end
            end
            [
              [:write, []], [:instance_variable_set, [:@mark, 7]], [:remove_instance_variable, [:@missing]], [:clear, []]
            ].each do |op, args|
              begin
                h.send(op, *args)
              rescue FrozenError => e
                puts [op, e.receiver.equal?(h), h.marker].inspect
              end
            end
            begin
              class << h
                def forbidden
                end
              end
            rescue FrozenError => e
              puts [:eigenclass, e.receiver.equal?(h)].inspect
            end
            late = {}.freeze
            puts((class << late; self; end).frozen?)
            """, """
            [false, false, true, true, true]
            [true, true, true, true, true, false, false, 4]
            [["child", "mutable"], [true, "key!"], true, true]
            [false, true, true, 9, 1]
            [:write, true, 4]
            [:instance_variable_set, true, 4]
            [:remove_instance_variable, true, 4]
            [:clear, true, 4]
            [:eigenclass, true]
            true
            """ + "\n"),
        ("arity-and-iteration", """
            class HashFreezeInspect
              def initialize(table)
                @table = table
              end
              def inspect
                begin
                  @table.rehash
                rescue RuntimeError, FrozenError => e
                  puts [:inspect_rehash, e.class].inspect
                end
                "key"
              end
            end
            h = {1 => 2}.freeze
            [
              [:freeze, [0]], [:frozen?, [0]], [:[]=, [1]], [:delete, []], [:shift, [0]], [:clear, [0]],
              [:compact!, [0]], [:replace, []], [:rehash, [0]], [:compare_by_identity, [0]], [:default=, []],
              [:default_proc=, []], [:initialize, [1, 2]], [:transform_keys!, [1, 2]], [:transform_keys!, [1]],
              [:transform_values!, [0]], [:delete_if, [0]], [:keep_if, [0]], [:reject!, [0]], [:select!, [0]], [:filter!, [0]]
            ].each do |name, args|
              begin
                h.send(name, *args)
              rescue ArgumentError, TypeError, FrozenError => e
                puts [name, e.class].inspect
              end
            end
            begin
              h.replace(h)
            rescue FrozenError => e
              puts [:self_replace, e.receiver.equal?(h)].inspect
            end
            [true, false].each do |before|
              h = {1 => 2}
              h.freeze if before
              h.each do |key, value|
                h.freeze
                begin
                  h.rehash
                rescue RuntimeError, FrozenError => e
                  puts [:rehash, before, e.class].inspect
                end
              end
            end
            h = {}
            key = HashFreezeInspect.new(h)
            h[key] = 1
            begin
              h.update({key => 2}) { |k, v, n| h.freeze; n }
            rescue FrozenError => e
              puts [:merge, e.receiver.equal?(h), h[key]].inspect
            end
            """, """
            [:freeze, ArgumentError]
            [:frozen?, ArgumentError]
            [:[]=, ArgumentError]
            [:delete, ArgumentError]
            [:shift, ArgumentError]
            [:clear, ArgumentError]
            [:compact!, ArgumentError]
            [:replace, ArgumentError]
            [:rehash, ArgumentError]
            [:compare_by_identity, ArgumentError]
            [:default=, ArgumentError]
            [:default_proc=, ArgumentError]
            [:initialize, FrozenError]
            [:transform_keys!, ArgumentError]
            [:transform_keys!, TypeError]
            [:transform_values!, ArgumentError]
            [:delete_if, ArgumentError]
            [:keep_if, ArgumentError]
            [:reject!, ArgumentError]
            [:select!, ArgumentError]
            [:filter!, ArgumentError]
            [:self_replace, true]
            [:rehash, true, FrozenError]
            [:rehash, false, RuntimeError]
            [:inspect_rehash, FrozenError]
            [:merge, true, 1]
            """ + "\n"),
        ("callback-order", """
            class FreezeHashConversion
              def initialize(target)
                @target = target
              end
              def to_hash
                @target.freeze
                {1 => 3}
              end
              def to_proc
                @target.freeze
                ->(table, key) { 11 }
              end
            end

            [:replace, :default_proc=, :merge!, :update, :transform_keys!].each do |op|
              h = {1 => 2}
              source = FreezeHashConversion.new(h)
              begin
                result = h.send(op, source)
                puts [op, result.class, h, h.frozen?, h[:missing]].inspect
              rescue FrozenError => e
                puts [op, e.receiver.equal?(h), h].inspect
              end
            end
            [2, 3].each do |number|
              h = {1 => 2}
              begin
                h.update({1 => 10}) { |key, before, after| h.freeze; number }
                puts [:conflict, h].inspect
              rescue FrozenError => e
                puts [:conflict_error, e.receiver.equal?(h), h].inspect
              end
            end

            class FreezeHashKey
              def initialize(target)
                @target = target
              end
              def hash
                @target.freeze if @active
                @hash
              end
              def eql?(other)
                true
              end
              def setup(value, active)
                @hash = value
                @active = active
              end
            end
            [:delete, :rehash, :tally, :assign_same, :assign_new].each do |op|
              h = {}
              key = FreezeHashKey.new(h)
              key.setup(7, false)
              h[key] = 2 if op != :tally
              key.setup(op == :rehash ? 8 : 7, true)
              begin
                value = case op
                when :delete then h.delete(key)
                when :rehash then h.rehash; h[key]
                when :tally then [key].tally(h); h[key]
                when :assign_same then h[key] = 2
                when :assign_new then h[key] = 3
                end
                puts [op, value, h.size, h.frozen?].inspect
              rescue FrozenError => e
                puts [op, e.receiver.equal?(h), h.size].inspect
              end
            end
            """, """
            [:replace, Hash, {1=>3}, true, nil]
            [:default_proc=, Proc, {1=>2}, true, 11]
            [:merge!, true, {1=>2}]
            [:update, true, {1=>2}]
            [:transform_keys!, true, {1=>2}]
            [:conflict, {1=>2}]
            [:conflict_error, true, {1=>2}]
            [:delete, 2, 0, true]
            [:rehash, 2, 1, true]
            [:tally, 1, 1, true]
            [:assign_same, 2, 1, true]
            [:assign_new, true, 1]
            """ + "\n"),
        ("error-blocks", """
            class FrozenError
              def initialize(message)
                begin
                  puts [:error_block, yield].inspect
                rescue LocalJumpError
                  puts :no_error_block
                end
                super(message)
              end
            end
            h = {1 => 2}.freeze
            [:initialize, :[]=, :delete, :merge!, :clear, :delete_if, :transform_keys!, :transform_values!].each do |op|
              args = op == :[]= ? [1, 2] : op == :delete ? [3] : op == :initialize ? [1, 2] : []
              begin
                h.send(op, *args) { :call_block }
              rescue FrozenError => e
                puts [op, e.message, e.receiver.equal?(h)].inspect
              end
            end
            """, """
            [:error_block, :call_block]
            [:initialize, "can't modify frozen Hash: {1=>2}", true]
            [:error_block, :call_block]
            [:[]=, "can't modify frozen Hash: {1=>2}", true]
            [:error_block, :call_block]
            [:delete, "can't modify frozen Hash: {1=>2}", true]
            [:error_block, :call_block]
            [:merge!, "can't modify frozen Hash: {1=>2}", true]
            [:error_block, :call_block]
            [:clear, "can't modify frozen Hash: {1=>2}", true]
            [:error_block, :call_block]
            [:delete_if, "can't modify frozen Hash: {1=>2}", true]
            [:error_block, :call_block]
            [:transform_keys!, "can't modify frozen Hash: {1=>2}", true]
            [:error_block, :call_block]
            [:transform_values!, "can't modify frozen Hash: {1=>2}", true]
            """ + "\n"),
        ("enumerable-writes", """
            class YieldsHashPairs
              include Enumerable
              def each
                table = yield([1, 2])
                table.freeze
                begin
                  yield([3, 4])
                rescue FrozenError => e
                  puts [:to_h, e.receiver.equal?(table)].inspect
                end
              end
            end
            h = {1 => 2}.freeze
            begin
              [1, 2].tally(h)
            rescue FrozenError => e
              puts [:tally, e.receiver.equal?(h), h].inspect
            end
            puts YieldsHashPairs.new.to_h.inspect
            """, """
            [:tally, true, {1=>2}]
            [:to_h, true]
            {1=>2}
            """ + "\n"),
        ("merge-slot", """
            [false, true].each do |large|
              [2, 4].each do |result|
                h = large ? {1 => 2, 2 => 0, 3 => 0, 4 => 0, 5 => 0, 6 => 0, 7 => 0, 8 => 0, 9 => 0} : {1 => 2}
                begin
                  h.merge!({1 => 3}) do |key, old_value, new_value|
                    h[key] = 4
                    h.freeze
                    result
                  end
                  puts [large, result, h[1], h.frozen?].inspect
                rescue FrozenError => e
                  puts [large, result, e.receiver.equal?(h), h[1]].inspect
                end
              end
            end
            """, """
            [false, 2, 2, true]
            [false, 4, true, 4]
            [true, 2, 2, true]
            [true, 4, true, 4]
            """ + "\n"),
        ("frozen-mutations", """
            class HashProtocol
              def hash
                puts :hash_callback
                33
              end
              def eql?(other)
                puts :eql_callback
                true
              end
            end
            class HashCoercion
              def to_hash
                puts :hash_coercion
                {3 => 4}
              end
            end
            key = HashProtocol.new
            table_source = HashCoercion.new
            [{}, {1 => nil}].each do |table|
              table.freeze
              [
                [:[]=, [key, 8]], [:delete, [key]], [:delete, [1]], [:clear, []], [:shift, []],
                [:compact!, []], [:compare_by_identity, []], [:rehash, []], [:merge!, []],
                [:update, [table_source]], [:replace, [table_source]], [:default=, [7]],
                [:default_proc=, [nil]], [:initialize, [3]], [:transform_keys!, [table_source]]
              ].each do |operation, arguments|
                begin
                  result = table.send(operation, *arguments)
                  puts [operation, result, table].inspect
                rescue FrozenError => error
                  puts [operation, error.class, error.receiver.equal?(table), table].inspect
                end
              end
            end
            [:delete_if, :keep_if, :reject!, :select!, :filter!, :transform_keys!, :transform_values!].each do |method|
              table = {1 => 2}
              pending = table.send(method)
              table.freeze
              begin
                pending.each { |*values| puts [:unexpected_callback, method, values].inspect; true }
              rescue FrozenError => error
                puts [method, pending.class, error.receiver.equal?(table)].inspect
              end
            end
            """, """
            [:[]=, FrozenError, true, {}]
            [:delete, FrozenError, true, {}]
            [:delete, FrozenError, true, {}]
            [:clear, FrozenError, true, {}]
            [:shift, FrozenError, true, {}]
            [:compact!, FrozenError, true, {}]
            [:compare_by_identity, FrozenError, true, {}]
            [:rehash, FrozenError, true, {}]
            [:merge!, FrozenError, true, {}]
            [:update, FrozenError, true, {}]
            [:replace, FrozenError, true, {}]
            [:default=, FrozenError, true, {}]
            [:default_proc=, FrozenError, true, {}]
            [:initialize, FrozenError, true, {}]
            hash_coercion
            [:transform_keys!, FrozenError, true, {}]
            [:[]=, FrozenError, true, {1=>nil}]
            [:delete, FrozenError, true, {1=>nil}]
            [:delete, FrozenError, true, {1=>nil}]
            [:clear, FrozenError, true, {1=>nil}]
            [:shift, FrozenError, true, {1=>nil}]
            [:compact!, FrozenError, true, {1=>nil}]
            [:compare_by_identity, FrozenError, true, {1=>nil}]
            [:rehash, FrozenError, true, {1=>nil}]
            [:merge!, FrozenError, true, {1=>nil}]
            [:update, FrozenError, true, {1=>nil}]
            [:replace, FrozenError, true, {1=>nil}]
            [:default=, FrozenError, true, {1=>nil}]
            [:default_proc=, FrozenError, true, {1=>nil}]
            [:initialize, FrozenError, true, {1=>nil}]
            hash_coercion
            [:transform_keys!, FrozenError, true, {1=>nil}]
            [:delete_if, Enumerator, true]
            [:keep_if, Enumerator, true]
            [:reject!, Enumerator, true]
            [:select!, Enumerator, true]
            [:filter!, Enumerator, true]
            [:transform_keys!, Enumerator, true]
            [:transform_values!, Enumerator, true]
            """ + "\n"),
        ("freeze-during-mutation", """
            [:delete_if, :keep_if, :reject!, :select!, :transform_values!, :transform_keys!].each do |method|
              table = {1 => 2, 3 => 4}
              begin
                table.send(method) do |a, b|
                  puts [method, :yield, a, b].inspect
                  table.freeze
                  if method == :transform_values! || method == :transform_keys!
                    a + 10
                  else
                    method == :delete_if || method == :reject!
                  end
                end
                puts [method, :returned, table, table.frozen?].inspect
              rescue FrozenError => error
                puts [method, :frozen_error, error.receiver.equal?(table), table, table.frozen?].inspect
              end
            end
            class FreezingKey
              def initialize(table)
                @table = table
              end
              def hash
                puts :hash_callback
                @table.freeze
                31
              end
              def inspect
                "key"
              end
            end
            table = {}
            key = FreezingKey.new(table)
            begin
              table[key] = 8
              puts [:set, :returned, table, table.frozen?].inspect
            rescue FrozenError => error
              puts [:set, :frozen_error, error.receiver.equal?(table), table, table.frozen?].inspect
            end
            """, """
            [:delete_if, :yield, 1, 2]
            [:delete_if, :frozen_error, true, {1=>2, 3=>4}, true]
            [:keep_if, :yield, 1, 2]
            [:keep_if, :frozen_error, true, {1=>2, 3=>4}, true]
            [:reject!, :yield, 1, 2]
            [:reject!, :frozen_error, true, {1=>2, 3=>4}, true]
            [:select!, :yield, 1, 2]
            [:select!, :frozen_error, true, {1=>2, 3=>4}, true]
            [:transform_values!, :yield, 2, nil]
            [:transform_values!, :frozen_error, true, {1=>2, 3=>4}, true]
            [:transform_keys!, :yield, 1, nil]
            [:transform_keys!, :frozen_error, true, {3=>4}, true]
            hash_callback
            [:set, :frozen_error, true, {}, true]
            """ + "\n"),
        ("identity-and-default", """
            table = {}
            table.compare_by_identity
            table.default = 13
            table.freeze
            puts [table.compare_by_identity?, table[:absent], table.default, table.frozen?].inspect
            [:compare_by_identity, :rehash].each do |method|
              begin
                result = table.send(method)
                puts [method, :returned, result.equal?(table)].inspect
              rescue FrozenError => error
                puts [method, :frozen_error, error.receiver.equal?(table)].inspect
              end
            end
            begin
              table.default = 13
            rescue FrozenError => error
              puts [:default, :frozen_error, error.receiver.equal?(table)].inspect
            end
            """, """
            [true, 13, 13, true]
            [:compare_by_identity, :returned, true]
            [:rehash, :frozen_error, true]
            [:default, :frozen_error, true]
            """ + "\n"),
    ];
}
