using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class BindingLocalReflectionTests
{
    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits);
        Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("binary-id-provenance", """
            def read_binary_scope_identity
              binary_context = eval("# coding: ASCII-8BIT\nΩraw_binding_probe = 9; binding".b)
              raw = "Ωraw_binding_probe".b
              separate = binding
              [:binary, :utf8].each do |tag|
                name = tag == :binary ? raw : "Ωraw_binding_probe"
                begin
                  separate.local_variable_get(name)
                rescue NameError => error
                  puts [:global_id, tag, error.name.class].inspect
                end
              end
              puts [:binary_local, binary_context.local_variable_get(raw), binary_context.local_variables[0].to_s.encoding.name].inspect
            end
            read_binary_scope_identity
            """, """
            [:global_id, :binary, Symbol]
            [:global_id, :utf8, String]
            [:binary_local, 9, "ASCII-8BIT"]
            """ + "\n"),
        ("fixed-arity", """
            scope = binding
            class ArgumentError
              def initialize(message)
                puts [message.encoding.name, message, yield].inspect
                super(message)
              end
            end
            [[:local_variables, [1]], [:local_variable_defined?, []],
             [:local_variable_get, [:x, :y]], [:local_variable_set, [:x]]].each do |method, arguments|
              begin
                scope.send(method, *arguments) { method }
              rescue ArgumentError => error
                puts error.class
              end
            end
            puts scope.local_variable_set(:_1, 23)
            puts scope.local_variable_get(:_1)
            begin
              scope.eval("_1")
            rescue NameError => error
              puts error.class
            end
            """, """
            ["ASCII-8BIT", "wrong number of arguments (given 1, expected 0)", :local_variables]
            ArgumentError
            ["ASCII-8BIT", "wrong number of arguments (given 0, expected 1)", :local_variable_defined?]
            ArgumentError
            ["ASCII-8BIT", "wrong number of arguments (given 2, expected 1)", :local_variable_get]
            ArgumentError
            ["ASCII-8BIT", "wrong number of arguments (given 1, expected 2)", :local_variable_set]
            ArgumentError
            23
            23
            NameError
            """ + "\n"),
        ("live-frozen-overlay", """
            class ReentrantDefinedName
              def initialize(scope)
                @scope = scope
              end
              def to_str
                @scope.eval('defined_during_conversion = 23')
                'defined_during_conversion'
              end
              private :to_str
            end

            module ReflectionCapture
              LIMIT = 20
              class Keeper
                def initialize
                  @weight = 5
                end
                def capture(seed, optional = 7, keyword: 13)
                  shadow = :outer
                  scope = nil
                  if false
                    untouched = 29
                  end
                  [8].each do |shadow; block_only|
                    block_only = 3
                    scope = binding
                  end
                  scope
                end
              end
            end

            scope = ReflectionCapture::Keeper.new.capture(2).freeze
            snapshot = scope.local_variables
            puts [:before, snapshot, scope.local_variable_get(:untouched)].inspect
            snapshot << :changed_array
            value = Object.new
            puts [:shallow, scope.frozen?, scope.local_variable_set('newly_saved_ref', value).equal?(value),
                  scope.local_variable_get(:newly_saved_ref).equal?(value)].inspect
            puts [:reentry_defined, scope.local_variable_defined?(ReentrantDefinedName.new(scope))].inspect
            scope.local_variable_set(:shadow, 11)
            puts [:captured_body, scope.eval('shadow + block_only + LIMIT + @weight'), snapshot, scope.local_variables].inspect
            begin
              scope.eval('shadow += 4; return 6')
            rescue LocalJumpError => error
              puts [:expired_return, error.class, scope.local_variable_get(:shadow)].inspect
            end

            from_for = nil
            for top_level_number in [1]
              from_for = binding
            end
            from_for.local_variable_set(:for_overlay, 7)
            begin
              from_for.eval('top_level_number += for_overlay; return 42')
            rescue LocalJumpError => error
              puts [:for_boundary_kept, error.class, from_for.local_variable_get(:top_level_number)].inspect
            end
            """, """
            [:before, [:shadow, :block_only, :seed, :optional, :keyword, :scope, :untouched], nil]
            [:shallow, true, true, true]
            [:reentry_defined, true]
            [:captured_body, 39, [:shadow, :block_only, :seed, :optional, :keyword, :scope, :untouched, :changed_array], [:defined_during_conversion, :newly_saved_ref, :shadow, :block_only, :seed, :optional, :keyword, :scope, :untouched]]
            [:expired_return, LocalJumpError, 15]
            [:for_boundary_kept, LocalJumpError, 8]
            """ + "\n"),
        ("name-conversion-errors", """
            b = binding
            def report_missing(binding_object, name)
              binding_object.local_variable_get(name)
            rescue NameError => error
              puts [error.class, error.name, error.name.class, error.receiver.equal?(binding_object), error.message.include?("is not defined for")].inspect
            end
            :seen_binding_missing
            report_missing(b, "seen_binding_missing")
            report_missing(b, "unseen_binding_missing")
            report_missing(b, :absent_binding_symbol)
            class InvalidBindingName
              def inspect
                "invalid binding name"
              end
            end
            begin
              b.local_variable_defined?(InvalidBindingName.new)
            rescue TypeError => error
              puts [error.class, error.message, error.message.encoding.name].inspect
            end
            """, """
            [NameError, :seen_binding_missing, Symbol, true, true]
            [NameError, "unseen_binding_missing", String, true, true]
            [NameError, :absent_binding_symbol, Symbol, true, true]
            [TypeError, "invalid binding name is not a symbol nor a string", "ASCII-8BIT"]
            """ + "\n"),
        ("name-error-identity", """
            class Binding
              def inspect
                puts :binding_message_inspect
                'bound-context'
              end
            end
            first, alternate = binding, binding

            def name_error_for(scope, name)
              scope.local_variable_get(name)
            rescue NameError => error
              error
            end

            fresh = 'unpinned' + '_binding_key_probe'
            held = name_error_for(first, fresh)
            puts [:fresh, held.name.equal?(fresh), held.name.class, held.receiver.equal?(first)].inspect
            fresh << '_suffix'
            puts [:lazy, held.message, held.message.encoding.name].inspect

            fragment = 'dynamic' + '_binding_key_probe'
            dynamic_name = :"#{fragment}"
            before = name_error_for(first, dynamic_name)
            puts [:dynamic_before, before.name.class, before.name.frozen?, first.local_variable_defined?(dynamic_name)].inspect
            first.local_variable_set(dynamic_name, 11)
            after = name_error_for(alternate, fragment)
            puts [:dynamic_after, after.name.class, after.name.equal?(dynamic_name), first.local_variable_get(fragment)].inspect

            bad = "unbound\x00tail"
            error = name_error_for(first, bad)
            puts [:embedded_nul, error.name.equal?(bad), error.message.bytes.include?(0)].inspect
            """, """
            [:fresh, true, String, true]
            binding_message_inspect
            binding_message_inspect
            [:lazy, "local variable `unpinned_binding_key_probe_suffix' is not defined for bound-context", "US-ASCII"]
            [:dynamic_before, String, true, false]
            [:dynamic_after, Symbol, true, 11]
            binding_message_inspect
            [:embedded_nul, true, true]
            """ + "\n"),
        ("name-reentry", """
            class BoundVariableKey
              def initialize(scope, source, name)
                @scope = scope
                @source = source
                @name = name
              end
              def to_str
                @scope.eval(@source)
                @name
              end
              private :to_str
            end
            scope = binding
            reader = BoundVariableKey.new(scope, "published_during_get = 14", "published_during_get")
            puts scope.local_variable_get(reader)
            setter = BoundVariableKey.new(scope, "published_during_set = 15", "published_during_set")
            puts scope.local_variable_set(setter, 18)
            puts scope.eval("[published_during_get, published_during_set]").inspect
            """, """
            14
            18
            [14, 18]
            """ + "\n"),
        ("parameter-slots", """
            def order(a, b = 1, *args, c, optional: 3, required:, **options)
              z = :last
              binding.local_variables
            end
            puts order(0, 1, 2, required: 4).inspect
            def hidden(a, *, flag: 5, **)
              _temporary = a
              binding.local_variables
            end
            puts hidden(8).inspect
            puts [1].map { _1; binding.local_variables }.inspect
            def default_order(p = (pred = 3), k: (key = 4), req: 2)
              after = 1
              binding.local_variables
            end
            puts default_order.inspect

            class ReflectedParametersParent
              def choose(first, second)
                [first, second]
              end
            end
            class ReflectedParametersChild < ReflectedParametersParent
              def choose(_, _)
                scope = binding
                puts [:hidden, super, scope.local_variables, scope.local_variable_get(:_)].inspect
                scope.local_variable_set(:_, 9)
                puts [:saved_values, super].inspect
              end
            end
            ReflectedParametersChild.new.choose(1, 2)
            [[3, 4]].each do |_, _|
              scope = binding
              puts [:hidden_block, scope.local_variables.include?(:_), scope.local_variable_get(:_)].inspect
            end
            """, """
            [:a, :b, :args, :c, :required, :optional, :options, :z]
            [:a, :flag, :_temporary]
            [[:_1]]
            [:p, :k, :req, :pred, :key, :after]
            [:hidden, [1, 2], [:_, :scope], 1]
            [:saved_values, [9, 2]]
            [:hidden_block, true, 3]
            """ + "\n"),
        ("reflection-order", """
            def capture_locals
              x = :outer
              y = 2
              [7].map do |x|
                z = 9
                binding
              end[0]
            end
            binding_value = capture_locals
            old_names = binding_value.local_variables
            puts [old_names, binding_value.local_variable_get("x"), binding_value.local_variable_defined?(:y)].inspect
            puts binding_value.local_variable_set(:x, :modified)
            puts binding_value.eval("x").inspect
            binding_value.local_variable_set("new_variable", 32)
            binding_value.eval("another_variable = 33")
            puts [old_names, binding_value.local_variables,
                  binding_value.local_variable_get(:new_variable), binding_value.local_variable_get(:another_variable)].inspect
            begin
              binding_value.local_variable_get(:Missing)
            rescue NameError => error
              puts error.class
            end
            """, """
            [[:x, :z, :y], 7, true]
            modified
            :modified
            [[:x, :z, :y], [:another_variable, :new_variable, :x, :z, :y], 32, 33]
            NameError
            """ + "\n"),
        ("separate-encodings", """
            π = 7
            scope = binding
            binary_name = "π".b
            puts [scope.local_variable_defined?("π"), scope.local_variable_defined?(binary_name)].inspect
            begin
              scope.local_variable_get(binary_name)
            rescue NameError => error
              puts [error.class, error.name.encoding.name].inspect
            end
            scope.local_variable_set(binary_name, 11)
            puts [π, scope.local_variable_get("π"), scope.local_variable_get(binary_name)].inspect
            names = scope.local_variables.select { |name| name.to_s.bytes == [207, 128] }
            puts names.map { |name| name.to_s.encoding.name }.inspect
            """, """
            [true, false]
            [NameError, "ASCII-8BIT"]
            [7, 7, 11]
            ["ASCII-8BIT", "UTF-8"]
            """ + "\n"),
        ("unicode-names", """
            scope = binding
            ['É_name', 'ǅtitlecase', 'Ⅰroman', 'Ⓐcircle', 'ⅰsmallroman', 'ⓐsmallcircle', 'π', '😀face',
             '×name', '…name', "\u0301name", 'É_name'.b, "a\x00tail", "a\xff".b, "\xff".b.force_encoding('UTF-8')].each do |name|
              begin
                scope.local_variable_set(name, 19)
                puts [name, name.encoding.name, :local, scope.local_variable_get(name)].inspect
              rescue NameError, EncodingError => error
                puts [name, name.encoding.name, error.class].inspect
              end
            end
            ["\u{1F169}", "\u{1F16A}", "\u{1F170}"].each do |name|
              begin
                puts [name, scope.local_variable_set(name, 23)].inspect
              rescue NameError => error
                puts [name, error.class].inspect
              end
            end
            """, """
            ["É_name", "UTF-8", NameError]
            ["ǅtitlecase", "UTF-8", NameError]
            ["Ⅰroman", "UTF-8", NameError]
            ["Ⓐcircle", "UTF-8", NameError]
            ["ⅰsmallroman", "UTF-8", :local, 19]
            ["ⓐsmallcircle", "UTF-8", :local, 19]
            ["π", "UTF-8", :local, 19]
            ["😀face", "UTF-8", :local, 19]
            ["×name", "UTF-8", :local, 19]
            ["…name", "UTF-8", :local, 19]
            ["́name", "UTF-8", :local, 19]
            ["\xC3\x89_name", "ASCII-8BIT", :local, 19]
            ["a\u0000tail", "UTF-8", NameError]
            ["a\xFF", "ASCII-8BIT", :local, 19]
            ["\xFF", "UTF-8", EncodingError]
            ["🅩", NameError]
            ["🅪", 23]
            ["🅰", NameError]
            """ + "\n"),
    ];
}
