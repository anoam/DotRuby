using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class InstanceVariableListTests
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
        ("order", """
            module IvarListModule
              @module_slot = nil
            end
            class IvarListParent
              include IvarListModule
              @class_slot = 10
              def initialize
                @c = 1
                @a = false
                @b = nil
              end
              def update
                @b = :updated
              end
            end
            class IvarListChild < IvarListParent
              @child_slot = 5
            end
            subject = IvarListChild.new
            puts [subject.instance_variable_get(:@a), subject.instance_variable_defined?(:@b)].inspect
            original = subject.instance_variables
            subject.update
            puts subject.instance_variables.inspect
            subject.remove_instance_variable(:@a)
            puts subject.instance_variables.inspect
            subject.instance_variable_set("@a", nil)
            original << :@extra
            puts [original, subject.instance_variables, subject.instance_variable_defined?(:@extra)].inspect
            puts [IvarListModule.instance_variables, IvarListParent.instance_variables, IvarListChild.instance_variables].inspect

            text = "freeze me"
            text.instance_variable_set(:@outer, :first)
            text.instance_variable_set(:@inner, nil)
            text.remove_instance_variable(:@outer)
            text.instance_variable_set(:@outer, :last)
            puts text.freeze.instance_variables.inspect
            """, """
            [false, true]
            [:@c, :@a, :@b]
            [:@c, :@b]
            [[:@c, :@a, :@b, :@extra], [:@c, :@b, :@a], false]
            [[:@module_slot], [:@class_slot], [:@child_slot]]
            [:@inner, :@outer]
            """ + "\n"),
        ("encoding", """
            subject = Object.new
            utf8 = "@é"
            binary = utf8.b
            byte_name = "@\xff".b
            subject.instance_variable_set(utf8, :utf8)
            subject.instance_variable_set(binary, :binary)
            subject.instance_variable_set(byte_name, :binary_byte)
            subject.instance_variable_set("@plain".b, nil)
            puts [subject.instance_variable_get(utf8), subject.instance_variable_get(binary)].inspect
            names = subject.instance_variables
            puts names.map { |name| [name.class, name.to_s.encoding.name, name.to_s.bytes] }.inspect
            puts [names[0].equal?(:@é), names[1].equal?(:"#{binary}"), names[2].equal?(:"#{byte_name}"),
                  names[3].equal?(:@plain)].inspect
            puts names.map { |name| subject.instance_variable_get(name) }.inspect
            subject.remove_instance_variable(names[1])
            subject.instance_variable_set(names[1], :later)
            puts subject.instance_variables.map { |name| subject.instance_variable_get(name) }.inspect
            """, """
            [:utf8, :binary]
            [[Symbol, "UTF-8", [64, 195, 169]], [Symbol, "ASCII-8BIT", [64, 195, 169]], [Symbol, "ASCII-8BIT", [64, 255]], [Symbol, "US-ASCII", [64, 112, 108, 97, 105, 110]]]
            [true, true, true, true]
            [:utf8, :binary, :binary_byte, nil]
            [:utf8, :binary_byte, nil, :later]
            """ + "\n"),
        ("dispatch", """
            class Array
              class << self
                def new
                  raise "Array.new"
                end
              end
              def initialize
                raise "Array#initialize"
              end
            end

            begin
              {}.fetch(:missing)
            rescue KeyError => error
              puts error.key
              error.instance_variable_set(:@visible, nil)
              puts error.instance_variables.inspect
            end

            empty = nil.instance_variables { raise "unexpected yield" }
            other = nil.instance_variables(**{})
            puts [empty.class, empty, empty.equal?(other)].inspect
            empty << :extra
            puts [empty, other, nil.instance_variables].inspect
            puts [false, true, 0, 100000000000000000000, 1.5, :symbol, Rational(1, 2), "frozen".freeze].map { |value|
              value.instance_variables
            }.inspect
            puts Object.new.public_send(:instance_variables).inspect
            """, """
            missing
            [:@visible]
            [Array, [], false]
            [[:extra], [], []]
            [[], [], [], [], [], [], [], []]
            []
            """ + "\n"),
        ("arity", """
            class ArgumentError
              def initialize(message)
                puts [message, message.encoding.name, yield].inspect
                super
              end
            end

            def wrong_arity
              begin
                nil.instance_variables(1, 2) { :callee }
              rescue StandardError => error
                puts error.class
              end
              begin
                nil.instance_variables(key: 1) { :keyword_call }
              rescue StandardError => error
                puts error.class
              end
            end

            wrong_arity { :caller }
            """, """
            ["wrong number of arguments (given 2, expected 0)", "ASCII-8BIT", :callee]
            ArgumentError
            ["wrong number of arguments (given 1, expected 0)", "ASCII-8BIT", :keyword_call]
            ArgumentError
            """ + "\n"),
    ];
}
