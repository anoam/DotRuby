using System.Collections;
using System.Reflection;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayFreezeTests
{
    private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic;

    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize, bool optimizeExits)
    {
        var actual = NumericNativeCases.Run(source, json, optimize, optimizeExits);
        Assert.True(expected == actual, $"Unexpected output for {name}:\n{actual}");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ActualSubclassFreezesInPlaceWithoutDetachingBorrowedStorage(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source)
        {
            using var code = runtime.PrepareBytecode(source, useJson: json);
            code.Execute();
        }

        // Bind a RubyArray with a nominal subclass the same way as other storage tests.
        Run(SubclassSetup);
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", InstanceFields)!.GetValue(runtime)!;
        var seed = globals["$seed"]!;
        var seedArray = Reference(seed);
        var arrayType = seedArray.GetType();
        var storage = arrayType.GetField("buffer", InstanceFields)!;
        var buffer = (Array)storage.GetValue(seedArray)!;
        var before = buffer.Cast<object>().ToArray();
        var array = arrayType.GetConstructors(InstanceFields | BindingFlags.Public).Single()
            .Invoke([Reference(globals["$subclass"]!), buffer]);
        globals["$a"] = seed.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!
            .Invoke(null, [array]);

        Run(SubclassBody);

        Assert.Equal(SubclassExpected, output.ToString());
        Assert.Same(array, Reference(globals["$a"]!));
        Assert.Same(buffer, storage.GetValue(array));
        Assert.Equal(before, buffer.Cast<object>().ToArray());
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private const string SubclassSetup = """
        class FreezeArraySubclass < Array
        end
        $subclass = FreezeArraySubclass
        $child = 'child'
        $seed = [$child, 2, 3, 4, 5]
        """;

    private const string SubclassBody = """
        class << $a
          def seed
            @mark = 9
          end
          def mark
            @mark
          end
          def inspect
            'subclass detail'
          end
        end
        $a.seed
        puts [$a.class == FreezeArraySubclass, $a.frozen?, $a.freeze.equal?($a), $a.frozen?, $a.mark].inspect
        begin
          $a.clear
        rescue FrozenError => error
          puts [error.receiver.equal?($a), error.message.start_with?("can't modify frozen "), error.message.end_with?(': subclass detail')].inspect
        end
        result = $a.to_a
        result << 6
        $child << '!'
        puts [result.class == Array, result.frozen?, $a.length, $a[0], result[0].equal?($a[0])].inspect
        """;

    private const string SubclassExpected = """
        [true, false, true, true, 9]
        [true, true, true]
        [true, false, 5, "child!", true]
        """ + "\n";

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("freeze-state", """
            child = ['mutable']
            a = [child]
            b = a
            a.instance_variable_set(:@mark, 4)
            eigen = class << a
              def marker
                @mark
              end
              def write
                @mark = 7
              end
              def frozen?
                false
              end
              self
            end
            puts [eigen.frozen?, a.freeze { raise 'block used' }.equal?(a), a.freeze.equal?(b), eigen.frozen?].inspect
            puts [a.frozen?, a[0].equal?(child), child.frozen?, a.marker].inspect
            child << 'still mutable'
            a[0][0] << '!'
            copy = a[0, 1]
            copy << 9
            puts [a, copy, copy.frozen?, a.to_a.equal?(a)].inspect
            [
              :write, :instance_variable_set, :remove_instance_variable, :push
            ].each do |op|
              begin
                args = op == :instance_variable_set ? [:@mark, 10] : op == :remove_instance_variable ? [:@missing] : []
                a.send(op, *args)
              rescue FrozenError => error
                puts [op, error.receiver.equal?(a), a.marker].inspect
              end
            end
            begin
              class << a
                def forbidden
                end
              end
            rescue FrozenError => error
              puts [:eigenclass, error.receiver.equal?(a)].inspect
            end
            late = [].freeze
            late_eigen = class << late
              self
            end
            puts [late.frozen?, late_eigen.frozen?, Array.frozen?].inspect
            long = [1, 2, 3, 4, 5, 6, 7, 8, 9]
            view = long[0, 7]
            puts [long.frozen?, view.frozen?].inspect
            long.freeze
            view[0] = 100
            puts [long[0], view[0], view.frozen?].inspect
            """, """
            [false, true, true, true]
            [false, true, false, 4]
            [[["mutable!", "still mutable"]], [["mutable!", "still mutable"], 9], false, true]
            [:write, true, 4]
            [:instance_variable_set, true, 4]
            [:remove_instance_variable, true, 4]
            [:push, true, 4]
            [:eigenclass, true]
            [true, true, false]
            [false, false]
            [1, 100, false]
            """ + "\n"),
        ("frozen-mutations", """
            class IndexProtocol
              def to_int
                puts :index_coercion
                0
              end
            end
            class ArrayProtocol
              def to_ary
                puts :array_coercion
                [9]
              end
            end
            index = IndexProtocol.new
            other = ArrayProtocol.new
            [[1, nil], []].each do |array|
              array.freeze
              [
                [:push, []], [:unshift, []], [:concat, []], [:concat, [other]], [:replace, [other]],
                [:pop, [0]], [:shift, [0]], [:delete, [7]], [:delete, [1]], [:delete_at, [index]],
                [:slice!, [index, 0]], [:fill, [9, index, 0]], [:insert, [index]], [:insert, [index, 4]],
                [:reverse!, []], [:rotate!, [index]], [:compact!, []], [:flatten!, [0]], [:clear, []],
                [:[]=, [index, 7]], [:sort!, []]
              ].each do |operation, arguments|
                begin
                  result = array.send(operation, *arguments)
                  puts [operation, result, array].inspect
                rescue FrozenError => error
                  puts [operation, error.class, error.receiver.equal?(array), array].inspect
                end
              end
            end
            [:map!, :collect!, :delete_if, :keep_if, :reject!, :select!, :filter!, :sort_by!].each do |method|
              array = [1, 2]
              pending = array.send(method)
              array.freeze
              begin
                pending.each { |element| puts [:unexpected_callback, method, element].inspect; true }
              rescue FrozenError => error
                puts [method, pending.class, error.receiver.equal?(array)].inspect
              end
            end
            """, """
            [:push, FrozenError, true, [1, nil]]
            [:unshift, FrozenError, true, [1, nil]]
            [:concat, FrozenError, true, [1, nil]]
            [:concat, FrozenError, true, [1, nil]]
            [:replace, FrozenError, true, [1, nil]]
            [:pop, FrozenError, true, [1, nil]]
            [:shift, FrozenError, true, [1, nil]]
            [:delete, nil, [1, nil]]
            [:delete, FrozenError, true, [1, nil]]
            index_coercion
            [:delete_at, FrozenError, true, [1, nil]]
            [:slice!, FrozenError, true, [1, nil]]
            index_coercion
            [:fill, FrozenError, true, [1, nil]]
            [:insert, FrozenError, true, [1, nil]]
            [:insert, FrozenError, true, [1, nil]]
            [:reverse!, FrozenError, true, [1, nil]]
            index_coercion
            [:rotate!, FrozenError, true, [1, nil]]
            [:compact!, FrozenError, true, [1, nil]]
            [:flatten!, FrozenError, true, [1, nil]]
            [:clear, FrozenError, true, [1, nil]]
            [:[]=, FrozenError, true, [1, nil]]
            [:sort!, FrozenError, true, [1, nil]]
            [:push, FrozenError, true, []]
            [:unshift, FrozenError, true, []]
            [:concat, FrozenError, true, []]
            [:concat, FrozenError, true, []]
            [:replace, FrozenError, true, []]
            [:pop, FrozenError, true, []]
            [:shift, FrozenError, true, []]
            [:delete, nil, []]
            [:delete, nil, []]
            index_coercion
            [:delete_at, nil, []]
            [:slice!, FrozenError, true, []]
            index_coercion
            [:fill, FrozenError, true, []]
            [:insert, FrozenError, true, []]
            [:insert, FrozenError, true, []]
            [:reverse!, FrozenError, true, []]
            index_coercion
            [:rotate!, FrozenError, true, []]
            [:compact!, FrozenError, true, []]
            [:flatten!, FrozenError, true, []]
            [:clear, FrozenError, true, []]
            [:[]=, FrozenError, true, []]
            [:sort!, FrozenError, true, []]
            [:map!, Enumerator, true]
            [:collect!, Enumerator, true]
            [:delete_if, Enumerator, true]
            [:keep_if, Enumerator, true]
            [:reject!, Enumerator, true]
            [:select!, Enumerator, true]
            [:filter!, Enumerator, true]
            [:sort_by!, Enumerator, true]
            """ + "\n"),
        ("freeze-conversion", """
            class ArrayFreezeCoercion
              def initialize(array, value)
                @array = array
                @value = value
              end
              def to_int
                puts :to_int
                @array.freeze
                @value
              end
              def to_ary
                puts :to_ary
                @array.freeze
                @value
              end
            end

            [
              [:delete_at, 0], [:delete_at, 9], [:pop, 0], [:pop, -1],
              [:shift, 0], [:shift, 1], [:insert, 0], [:insert, 1],
              [:slice!, 0], [:slice!, 1], [:rotate!, 0], [:fill, 0],
              [:[]=, 0], [:flatten!, 0], [:flatten!, 1], [:replace, [9]],
              [:concat, [9]], [:concat, []]
            ].each do |method, value|
              a = [1, [2]]
              converter = ArrayFreezeCoercion.new(a, value)
              args = if method == :[]= || (method == :insert && value == 1)
                [converter, 9]
              elsif method == :slice!
                [0, converter]
              elsif method == :fill
                [9, converter, 0]
              else
                [converter]
              end
              begin
                repeated = a.send(method, *args)
                puts [method, :return, repeated, a.frozen?, a].inspect
              rescue FrozenError => error
                puts [method, :frozen, error.receiver.equal?(a), a].inspect
              rescue ArgumentError => error
                puts [method, :argument, error.message, a.frozen?, a].inspect
              end
            end

            [:map!, :sort!, :sort_by!, :select!, :delete_if, :fill].each do |method|
              a = [3, 1, 2]
              begin
                result = a.send(method) do |x, y|
                  puts [method, :yield, x, y].inspect
                  a.freeze
                  if method == :sort!
                    x <=> y
                  else
                    method == :delete_if
                  end
                end
                puts [method, :return, result, a.frozen?, a].inspect
              rescue FrozenError => error
                puts [method, error.message, a.frozen?, a].inspect
              end
            end
            """, """
            to_int
            [:delete_at, :frozen, true, [1, [2]]]
            to_int
            [:delete_at, :return, nil, true, [1, [2]]]
            to_int
            [:pop, :frozen, true, [1, [2]]]
            to_int
            [:pop, :argument, "negative array size", true, [1, [2]]]
            to_int
            [:shift, :return, [], true, [1, [2]]]
            to_int
            [:shift, :frozen, true, [1, [2]]]
            to_int
            [:insert, :return, [1, [2]], true, [1, [2]]]
            to_int
            [:insert, :frozen, true, [1, [2]]]
            to_int
            [:slice!, :return, [], true, [1, [2]]]
            to_int
            [:slice!, :frozen, true, [1, [2]]]
            to_int
            [:rotate!, :frozen, true, [1, [2]]]
            to_int
            [:fill, :frozen, true, [1, [2]]]
            to_int
            [:[]=, :frozen, true, [1, [2]]]
            to_int
            [:flatten!, :return, nil, true, [1, [2]]]
            to_int
            [:flatten!, :frozen, true, [1, [2]]]
            to_ary
            [:replace, :return, [9], true, [9]]
            to_ary
            [:concat, :frozen, true, [1, [2]]]
            to_ary
            [:concat, :return, [1, [2]], true, [1, [2]]]
            [:map!, :yield, 3, nil]
            [:map!, "can't modify frozen Array: [3, 1, 2]", true, [3, 1, 2]]
            [:sort!, :yield, 1, 2]
            [:sort!, "array frozen during sort", true, [3, 1, 2]]
            [:sort_by!, :yield, 3, nil]
            [:sort_by!, :yield, 1, nil]
            [:sort_by!, :yield, 2, nil]
            [:sort_by!, "can't modify frozen Array: [3, 1, 2]", true, [3, 1, 2]]
            [:select!, :yield, 3, nil]
            [:select!, :yield, 1, nil]
            [:select!, :yield, 2, nil]
            [:select!, "can't modify frozen Array: [3, 1, 2]", true, [3, 1, 2]]
            [:delete_if, :yield, 3, nil]
            [:delete_if, :yield, 1, nil]
            [:delete_if, :yield, 2, nil]
            [:delete_if, "can't modify frozen Array: [3, 1, 2]", true, [3, 1, 2]]
            [:fill, :yield, 0, nil]
            [:fill, :yield, 1, nil]
            [:fill, :yield, 2, nil]
            [:fill, :return, [false, false, false], true, [false, false, false]]
            """ + "\n"),
        ("freeze-error-and-arity", """
            class FrozenError
              def initialize(message)
                puts [:initialize, message[0, message.length], message.encoding.name].inspect
                begin
                  puts [:block, yield].inspect
                rescue LocalJumpError
                  puts :no_block
                end
                super(message)
              end
            end

            class ArgumentError
              def initialize(message)
                puts [:arity, message, message.encoding.name].inspect
                begin
                  puts [:block, yield].inspect
                rescue LocalJumpError
                  puts :no_block
                end
                super(message)
              end
            end

            def run(item, operation, arguments, with_block)
              begin
                if with_block
                  item.send(operation, *arguments) { :inner }
                else
                  item.send(operation, *arguments)
                end
              rescue FrozenError => error
                begin
                  puts [:frozen, operation, error.message, error.message.encoding.name, error.receiver.equal?(item)].inspect
                rescue ArgumentError => missing
                  puts [:frozen, operation, error.message, error.message.encoding.name, missing.message].inspect
                end
              rescue ArgumentError => error
                puts [:invalid_arity, operation].inspect
              end
            end

            a = [1, 2].freeze
            [
              [:push, []], [:push, [1]], [:delete, [1]], [:shift, [1, 2]],
              [:slice!, []], [:map!, []], [:map!, [1]], [:[]=, []],
              [:reverse!, [1]], [:freeze, [1]], [:frozen?, [1]],
              [:sort!, [1]], [:sort_by!, [1]], [:flatten!, [1, 2]],
              [:rotate!, [1, 2]], [:insert, []], [:fill, [1, 2, 3]]
            ].each do |method, args|
              run(a, method, args, true) { :outer }
            end

            b = [3, 1, 2]
            begin
              b.sort! { |x, y| b.freeze; x <=> y }
            rescue FrozenError => error
              puts [:during_sort, error.message, error.message.encoding.name].inspect
              begin
                error.receiver
              rescue ArgumentError => missing
                puts [:missing_receiver, missing.message].inspect
              end
            end
            """, """
            [:initialize, "can't modify frozen Array: ", "ASCII-8BIT"]
            [:block, :inner]
            [:frozen, :push, "can't modify frozen Array: [1, 2]", "ASCII-8BIT", true]
            [:initialize, "can't modify frozen Array: ", "ASCII-8BIT"]
            [:block, :inner]
            [:frozen, :push, "can't modify frozen Array: [1, 2]", "ASCII-8BIT", true]
            [:initialize, "can't modify frozen Array: ", "ASCII-8BIT"]
            [:block, :inner]
            [:frozen, :delete, "can't modify frozen Array: [1, 2]", "ASCII-8BIT", true]
            [:initialize, "can't modify frozen Array: ", "ASCII-8BIT"]
            [:block, :inner]
            [:frozen, :shift, "can't modify frozen Array: [1, 2]", "ASCII-8BIT", true]
            [:initialize, "can't modify frozen Array: ", "ASCII-8BIT"]
            [:block, :inner]
            [:frozen, :slice!, "can't modify frozen Array: [1, 2]", "ASCII-8BIT", true]
            [:initialize, "can't modify frozen Array: ", "ASCII-8BIT"]
            [:block, :inner]
            [:frozen, :map!, "can't modify frozen Array: [1, 2]", "ASCII-8BIT", true]
            [:arity, "wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            [:block, :inner]
            [:invalid_arity, :map!]
            [:arity, "wrong number of arguments (given 0, expected 2..3)", "ASCII-8BIT"]
            [:block, :inner]
            [:invalid_arity, :[]=]
            [:arity, "wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            [:block, :inner]
            [:invalid_arity, :reverse!]
            [:arity, "wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            [:block, :inner]
            [:invalid_arity, :freeze]
            [:arity, "wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            [:block, :outer]
            [:invalid_arity, :frozen?]
            [:arity, "wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            [:block, :inner]
            [:invalid_arity, :sort!]
            [:arity, "wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            [:block, :inner]
            [:invalid_arity, :sort_by!]
            [:arity, "wrong number of arguments (given 2, expected 0..1)", "ASCII-8BIT"]
            [:block, :inner]
            [:invalid_arity, :flatten!]
            [:arity, "wrong number of arguments (given 2, expected 0..1)", "ASCII-8BIT"]
            [:block, :inner]
            [:invalid_arity, :rotate!]
            [:arity, "wrong number of arguments (given 0, expected 1+)", "ASCII-8BIT"]
            [:block, :inner]
            [:invalid_arity, :insert]
            [:arity, "wrong number of arguments (given 3, expected 0..2)", "ASCII-8BIT"]
            [:block, :inner]
            [:invalid_arity, :fill]
            [:initialize, "array frozen during sort", "ASCII-8BIT"]
            [:block, 0]
            [:during_sort, "array frozen during sort", "ASCII-8BIT"]
            [:arity, "no receiver is available", "ASCII-8BIT"]
            no_block
            [:missing_receiver, "no receiver is available"]
            """ + "\n"),
    ];
}
