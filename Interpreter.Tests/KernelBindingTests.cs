using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class KernelBindingTests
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
        ("compiled-declarations", """
            scope = binding
            begin
              scope.eval("raise 'before write'; pending_eval_local = 42")
            rescue RuntimeError => error
              puts error.message
            end
            puts scope.eval("[defined?(pending_eval_local), pending_eval_local]").inspect
            begin
              scope.eval("malformed_local = (")
            rescue SyntaxError => error
              puts error.class
            end
            puts scope.eval("defined?(malformed_local)").inspect
            """, """
            before write
            ["local-variable", nil]
            SyntaxError
            nil
            """ + "\n"),
        ("definition-policy", """
            class BoundMethodVisibility
              B = binding
              B.eval("fresh = 1; protected; def inside_eval; 1; end")
              def after_outer; 2; end
              B.eval("def after_eval; 3; end")
            end
            obj = BoundMethodVisibility.new
            puts [obj.respond_to?(:inside_eval), obj.respond_to?(:after_outer), obj.respond_to?(:after_eval)].inspect

            puts Binding.respond_to?(:new)
            begin
              Binding.new
            rescue NoMethodError => error
              puts error.class
            end
            class DerivedBinding < Binding
            end
            puts DerivedBinding.respond_to?(:new)
            begin
              DerivedBinding.new
            rescue NoMethodError => error
              puts error.class
            end
            """, """
            [false, false, false]
            false
            NoMethodError
            false
            NoMethodError
            """ + "\n"),
        ("dispatch-and-arity", """
            class BindingCaptureProbe
              LOCAL_CONST = 17
              def initialize
                @weight = 8
              end
              def capture(other)
                x = 7
                begin
                  Kernel.public_send(:binding)
                rescue RuntimeError => error
                  puts [:public_binding_native_caller, error.class, error.message].inspect
                end
                [other.send(:binding), Kernel.send(:binding), Kernel.public_send(:eval, 'binding')]
              end
            end
            owner = BindingCaptureProbe.new
            scopes = owner.capture(Object.new)
            scopes.each do |scope|
              puts [:captured_receiver, scope.eval('self').equal?(owner), scope.eval('self').equal?(Kernel), scope.eval('x + LOCAL_CONST')].inspect
            end

            class << Kernel
              def ruby_binding_proxy
                probe_value = 29
                binding
              end
            end
            proxy = Kernel.public_send(:ruby_binding_proxy)
            puts [:ruby_proxy, proxy.eval('self').equal?(Kernel), proxy.eval('probe_value')].inspect

            class ArgumentError
              def initialize(message)
                puts [:arity, message, message.encoding.name, yield].inspect
                super(message)
              end
            end
            scope = scopes[0]
            begin
              Kernel.binding(:extra) { :capture_block }
            rescue ArgumentError
            end
            begin
              scope.eval(**{}) { :eval_empty }
            rescue ArgumentError
            end
            begin
              scope.eval('raise "unexpected execution"', 'path', 1, :extra) { :eval_excess }
            rescue ArgumentError
            end

            module Kernel
              def eval(*arguments)
                :private_replacement
              end
              private :eval
            end
            class << Kernel
              def eval(*arguments)
                :module_replacement
              end
            end
            puts [:native_binding_eval, eval('x'), Kernel.eval('x'), scope.eval('x + @weight')].inspect
            """, """
            [:public_binding_native_caller, RuntimeError, "Cannot create Binding object for non-Ruby caller"]
            [:captured_receiver, true, false, 24]
            [:captured_receiver, true, false, 24]
            [:captured_receiver, false, true, 24]
            [:ruby_proxy, true, 29]
            [:arity, "wrong number of arguments (given 1, expected 0)", "ASCII-8BIT", :capture_block]
            [:arity, "wrong number of arguments (given 0, expected 1..3)", "ASCII-8BIT", :eval_empty]
            [:arity, "wrong number of arguments (given 4, expected 1..3)", "ASCII-8BIT", :eval_excess]
            [:native_binding_eval, :private_replacement, :module_replacement, 15]
            """ + "\n"),
        ("overlays-and-conversion", """
            class ReentrantBindingSource
              def initialize(scope)
                @scope = scope
              end
              def to_str
                @scope.eval('coerced_name = 19')
                'coerced_name + 2'
              end
              private :to_str
            end

            scope = binding
            puts [:coercion_head, scope.eval(ReentrantBindingSource.new(scope))].inspect
            puts [:recursive_head, scope.eval('first_name = 1; scope.eval("second_name = first_name + 2"); first_name += 4'),
                  scope.eval('[first_name, second_name]')].inspect

            child = scope.eval('binding')
            scope.eval('first_name += 10; private_to_parent = 17')
            child.eval('first_name += 1; private_to_child = 21')
            puts [:parent_head, scope.eval('[first_name, private_to_parent, defined?(private_to_child)]')].inspect
            puts [:child_head, child.eval('[first_name, private_to_child, defined?(private_to_parent)]')].inspect
            """, """
            [:coercion_head, 21]
            [:recursive_head, 5, [5, 3]]
            [:parent_head, [16, 17, nil]]
            [:child_head, [16, 21, nil]]
            """ + "\n"),
        ("reflective-native-caller", """
            module Kernel
              class << self
                def binding_proxy
                  inside_proxy = 52
                  binding
                end
              end
            end
            class BindingIngress
              def run
                local_number = 11
                [:ordinary, :private_send, :public_send, :public_send_to_send, :public_proxy].each do |route|
                  begin
                    scope = case route
                            when :ordinary then Kernel.binding
                            when :private_send then Kernel.send(:binding)
                            when :public_send then Kernel.public_send(:binding)
                            when :public_send_to_send then Kernel.public_send(:send, :binding)
                            when :public_proxy then Kernel.public_send(:binding_proxy)
                            end
                    puts [route, scope.eval("defined?(local_number)"), scope.eval("defined?(inside_proxy)")].inspect
                  rescue RuntimeError => error
                    puts [route, error.class, error.message].inspect
                  end
                end
              end
            end
            BindingIngress.new.run

            class RuntimeError
              def initialize(message)
                puts [:native_frame_error_initializer, message.encoding.name, yield].inspect
                super(message)
              end
            end
            begin
              Kernel.public_send(:binding) { :capture_block }
            rescue RuntimeError => error
              puts [:native_frame_error_message, error.message.encoding.name].inspect
            end
            local_number = 22
            puts Kernel.send(:send, :binding).eval('local_number')
            """, """
            [:ordinary, "local-variable", nil]
            [:private_send, "local-variable", nil]
            [:public_send, RuntimeError, "Cannot create Binding object for non-Ruby caller"]
            [:public_send_to_send, RuntimeError, "Cannot create Binding object for non-Ruby caller"]
            [:public_proxy, nil, "local-variable"]
            [:native_frame_error_initializer, "ASCII-8BIT", :capture_block]
            [:native_frame_error_message, "ASCII-8BIT"]
            22
            """ + "\n"),
        ("retained-invocation", """
            class BindingInvocationParent
              def capture(value)
                value * 2
              end
            end
            class BindingInvocationChild < BindingInvocationParent
              def capture(value)
                [binding, -> { value }]
              end
            end
            scope, reader = BindingInvocationChild.new.capture(12) { |number| number + 3 }
            puts [:expired_yield, scope.eval('yield value')].inspect
            puts [:expired_super_args, scope.eval('super(3)'), scope.eval('super')].inspect
            scope.eval('value += 5')
            puts [:retained_args, scope.eval('yield value'), scope.eval('super'), reader.call].inspect
            begin
              scope.eval('return value')
            rescue LocalJumpError => error
              puts [:expired_return, error.class, error.message, scope.eval('value')].inspect
            end
            """, """
            [:expired_yield, 15]
            [:expired_super_args, 6, 24]
            [:retained_args, 20, 34, 17]
            [:expired_return, LocalJumpError, "unexpected return", 17]
            """ + "\n"),
        ("return-boundaries", """
            def top_binding_return_context
              local = 1
              scope = binding
              begin
                scope.eval('local += 2; return 73')
              ensure
                puts [:method_ensure, local].inspect
              end
              :unexpected_method_return
            end
            puts [:active_method, top_binding_return_context].inspect

            def active_lambda_binding
              local = 11
              action = -> do
                scope = binding
                begin
                  Kernel.eval('local += 2; return 81', scope)
                ensure
                  puts [:lambda_ensure, local].inspect
                end
                :unexpected_lambda_return
              end
              puts [:active_lambda, action.call, local].inspect
              action = -> { binding }
              action.call
            end
            expired = active_lambda_binding
            begin
              expired.eval('local += 2; return 91')
            rescue LocalJumpError => error
              puts [:expired_lambda, error.class, error.message, expired.eval('local')].inspect
            end

            scope = nil
            for number in [1]
              scope = binding
            end
            begin
              scope.eval('number += 1; return 71')
            rescue LocalJumpError => error
              puts [:expired_for, error.class, error.message, scope.eval('number')].inspect
            end
            puts :after_for_binding
            """, """
            [:method_ensure, 3]
            [:active_method, 73]
            [:lambda_ensure, 13]
            [:active_lambda, 81, 13]
            [:expired_lambda, LocalJumpError, "unexpected return", 15]
            [:expired_for, LocalJumpError, "unexpected return", 2]
            after_for_binding
            """ + "\n"),
        ("scope-lifetime", """
            module BindingOuter
              VALUE = 30
              class Holder
                def initialize
                  @weight = 8
                end
                def capture
                  x = 2
                  [binding, binding, -> { x }]
                end
              end
            end
            subject = BindingOuter::Holder.new
            first, second, read = subject.capture
            puts [first.eval("self").equal?(subject), first.eval("VALUE + @weight")].inspect
            puts eval("x += 5", first)
            puts [second.eval("x"), read.call].inspect
            puts first.eval("new_in_first = x + 1")
            puts [first.eval("new_in_first"), second.eval("defined?(new_in_first)")].inspect
            begin
              eval("2", Object.new)
            rescue TypeError => error
              puts error.class
            end
            puts eval("3", nil)
            """, """
            [true, 38]
            7
            [7, 7]
            8
            [8, nil]
            TypeError
            3
            """ + "\n"),
        ("top-level-return", """
            scope = binding
            scope.eval('previous_overlay = 10')
            for number in [1]
              begin
                scope.eval('previous_overlay += 1; return 42')
              ensure
                puts [:captured_top_boundary, scope.eval('previous_overlay')].inspect
              end
            end
            puts :unexpected_return_to_for
            """, """
            [:captured_top_boundary, 11]
            """ + "\n"),
        ("type-and-syntax-reentry", """
            class BindingSourceProbe
              def to_str
                puts :source_before_bad_binding
                "raise 'invalid binding body ran'"
              end
              private :to_str
            end
            class TypeError
              def initialize(message)
                puts [:bad_binding, message, message.encoding.name, yield].inspect
                super(message)
              end
            end
            begin
              eval(BindingSourceProbe.new, false) { :binding_block }
            rescue TypeError
            end
            value = 7
            puts [:nil_binding, Kernel.eval('value += 3', nil), value].inspect

            $syntax_probe_binding = binding
            class SyntaxError
              def initialize(message)
                $syntax_probe_binding.eval('from_initializer = 18')
                puts [:syntax_initialize, message.empty?, message.encoding.name, yield].inspect
                super(message)
              end
            end
            begin
              $syntax_probe_binding.eval('malformed_outer = (') { :syntax_block }
            rescue SyntaxError
              puts [:after_syntax, $syntax_probe_binding.eval('[defined?(malformed_outer), from_initializer]')].inspect
            end
            """, """
            source_before_bad_binding
            [:bad_binding, "wrong argument type false (expected binding)", "ASCII-8BIT", :binding_block]
            [:nil_binding, 10, 10]
            [:syntax_initialize, true, "UTF-8", :syntax_block]
            [:after_syntax, [nil, 18]]
            """ + "\n"),
    ];
}
