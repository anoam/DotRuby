using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ObjectFreezeTests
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
        ("freeze-state-and-writes", """
            class FreezeRecord
              def initialize
                @child = Object.new
                @value = 7
              end
              def write(value)
                @value = value
              end
              def inspect
                "freeze-record"
              end
            end
            subject = FreezeRecord.new
            other = FreezeRecord.new
            alias_of_subject = subject
            child = subject.instance_variable_get(:@child)
            puts [subject.respond_to?(:freeze), subject.respond_to?(:frozen?), subject.frozen? { raise }].inspect
            puts [subject.freeze { raise }.equal?(subject), subject.freeze.equal?(subject), alias_of_subject.frozen?,
                  child.frozen?, other.frozen?, other.write(11)].inspect
            class FreezeRecord
              def frozen?
                false
              end
            end
            begin
              subject.write(20)
            rescue FrozenError => error
              puts [error.receiver.equal?(subject), error.message].inspect
            end
            begin
              subject.instance_variable_set("@value", nil)
            rescue FrozenError => error
              puts [error.receiver.equal?(subject), error.message].inspect
            end
            begin
              subject.remove_instance_variable(:@absent)
            rescue FrozenError => error
              puts [error.receiver.equal?(subject), error.message].inspect
            end
            puts [subject.frozen?, subject.instance_variable_get(:@value)].inspect
            """, """
            [true, true, false]
            [true, true, true, false, false, 11]
            [true, "can't modify frozen FreezeRecord: freeze-record"]
            [true, "can't modify frozen FreezeRecord: freeze-record"]
            [true, "can't modify frozen FreezeRecord: freeze-record"]
            [false, 7]
            """ + "\n"),
        ("freeze-name-conversion", """
            class FreezeName
              def initialize(target, name)
                @target = target
                @name = name
              end
              def to_str
                puts :converting
                @target.freeze
                @name
              end
              private :to_str
            end
            subject = Object.new
            subject.instance_variable_set(:@value, 1)
            begin
              subject.instance_variable_set(FreezeName.new(subject, "@value"), 3)
            rescue FrozenError => error
              puts [error.receiver.equal?(subject), subject.instance_variable_get(:@value)].inspect
            end
            begin
              subject.remove_instance_variable(FreezeName.new(subject, "@bad!"))
            rescue NameError => error
              puts [error.receiver.equal?(subject), subject.frozen?].inspect
            end
            """, """
            converting
            [true, 1]
            converting
            [true, true]
            """ + "\n"),
        ("freeze-singleton", """
            module FreezeSingletonMixin
            end
            class FreezeSingleton
              def to_s
                "attached receiver"
              end
            end
            first = FreezeSingleton.new
            eigen = class << first
              @seed = 19
              def earlier
                :earlier
              end
              self
            end
            metaclass = class << eigen
              self
            end
            puts [eigen.frozen?, FreezeSingleton.frozen?].inspect
            first.freeze
            puts [eigen.frozen?, metaclass.frozen?].inspect
            reopened_metaclass = class << eigen
              self
            end
            puts [reopened_metaclass.equal?(metaclass), metaclass.frozen?].inspect
            late = FreezeSingleton.new.freeze
            late_eigen = class << late
              self
            end
            late_metaclass = class << late_eigen
              self
            end
            puts [eigen.frozen?, late_eigen.frozen?, late_metaclass.frozen?, FreezeSingleton.frozen?, first.earlier].inspect
            begin
              class << first
                @seed = 20
              end
            rescue FrozenError => error
              puts [error.receiver.equal?(eigen), eigen.instance_variable_get(:@seed)].inspect
            end
            begin
              class << first
                private :missing_method
              end
            rescue FrozenError => error
              puts error.receiver.equal?(eigen)
            end
            begin
              class << first
                include FreezeSingletonMixin
              end
            rescue FrozenError => error
              puts [error.receiver.equal?(first), error.message, first.earlier].inspect
            end
            begin
              class << late
                def later
                  :late_singleton
                end
              end
            rescue FrozenError => error
              puts [error.receiver.equal?(late), error.message].inspect
            end
            class FreezeSingleton
              def later
                :late_nominal
              end
            end
            puts [first.later, late.later].inspect
            """, """
            [false, false]
            [true, false]
            [true, true]
            [true, true, true, false, :earlier]
            [true, 19]
            true
            [true, "can't modify frozen object: attached receiver", :earlier]
            [true, "can't modify frozen object: attached receiver"]
            [:late_nominal, :late_nominal]
            """ + "\n"),
        ("freeze-error-and-arity", """
            class Bare < BasicObject
            end
            begin
              Bare.new.freeze
            rescue NoMethodError => error
              puts error.class
            end
            class BareWithFreeze < BasicObject
              include ::Kernel
              def write(value)
                @item = value
              end
            end
            bare = BareWithFreeze.new
            puts [bare.frozen?, bare.freeze.equal?(bare), bare.frozen?].inspect
            begin
              bare.write(1)
            rescue FrozenError => error
              puts error.receiver.equal?(bare)
            end
            begin
              raise FrozenError, "generated exception"
            rescue FrozenError => error
              begin
                error.receiver
              rescue ArgumentError => missing
                puts missing.message, missing.message.encoding.name
              end
            end
            puts [FrozenError.new("message", receiver: bare).receiver.equal?(bare),
                  FrozenError.new(receiver: nil).receiver.nil?].inspect
            class ArgumentError
              def initialize(message)
                puts yield
                super
              end
            end
            def wrong_arity(object, error)
              begin
                object.freeze(1) { :freeze_inner }
              rescue ArgumentError => raised
                puts raised.message, raised.message.encoding.name, object.frozen?
              end
              begin
                object.frozen?(1) { :predicate_inner }
              rescue ArgumentError => raised
                puts raised.message, raised.message.encoding.name
              end
              begin
                error.receiver(1) { :receiver_inner }
              rescue ArgumentError => raised
                puts raised.message, raised.message.encoding.name
              end
            end
            wrong_arity(Object.new, FrozenError.new) { :outer }
            """, """
            NoMethodError
            [false, true, true]
            true
            no receiver is available
            ASCII-8BIT
            [true, true]
            freeze_inner
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            false
            outer
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            receiver_inner
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            """ + "\n"),
    ];
}
