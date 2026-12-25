using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EvalLocalVariableTests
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
        ("control-syntax", """
            ["break 7", "next 7", "redo", "retry"].each do |control|
              begin
                eval(control)
              rescue SyntaxError => error
                puts [control, error.class].inspect
              end
            end
            begin
              raise "fixture"
            rescue RuntimeError
              begin
                eval("retry")
              rescue SyntaxError => error
                puts error.class
              end
            end

            [3].each do |value|
              begin
                eval("value += 1; break 7")
              rescue SyntaxError => error
                puts [:invalid_after_write, error.class, value].inspect
              end
              puts eval("loop_value = 0; while true; value += 1; break value + loop_value; end")
            end
            """, """
            ["break 7", SyntaxError]
            ["next 7", SyntaxError]
            ["redo", SyntaxError]
            ["retry", SyntaxError]
            SyntaxError
            [:invalid_after_write, SyntaxError, 3]
            4
            """ + "\n"),
        ("dispatch-slots", """
            class ScopeEvalBoundary
              def eval(source)
                wrapper = 31
                super(source)
              end

              def through_override
                wrapper = 95
                puts [:super_ingress, eval('wrapper += 2; wrapper'), wrapper].inspect
              end
            end

            ScopeEvalBoundary.new.through_override

            class ScopeEvalCaller
              def call(other)
                amount = 11
                other.send(:eval, 'amount += @change')
                puts [:separate_receiver, other.instance_variable_get(:@change), amount,
                      Kernel.public_send(:eval, 'amount += 2')].inspect
                eval('class Nested; $inner_visibility = eval("defined?(amount)"); end')
                puts [:class_boundary, $inner_visibility, amount].inspect
                [3].each do |amount|
                  puts [:shadowed, Kernel.public_send(:eval, 'amount += 4'), amount].inspect
                end
                puts [:outside_shadow, amount].inspect
              end
            end

            other = Object.new
            other.instance_variable_set(:@change, 7)
            ScopeEvalCaller.new.call(other)

            base = ScopeEvalCaller
            class ScopeEvalSubclass < eval('base')
              $scope_superclass_result = eval('defined?(base)')
            end
            puts [ScopeEvalSubclass < ScopeEvalCaller, $scope_superclass_result].inspect
            """, """
            [:super_ingress, 33, 95]
            [:separate_receiver, 7, 18, 20]
            [:class_boundary, nil, 20]
            [:shadowed, 7, 7]
            [:outside_shadow, 20]
            [true, nil]
            """ + "\n"),
        ("encoded-slots", """
            def encoded_write_shadow
              π = 7
              puts [:binary_write, eval('π = 31; π'.b), π].inspect
              begin
                eval('π'.b)
              rescue NameError, SyntaxError => error
                puts [:binary_after, error.class].inspect
              end
              puts [:magic_utf8, eval("# coding: utf-8\nπ += 2".b), π].inspect
              puts [:magic_binary, eval("# coding: ASCII-8BIT\nπ = 37; π"), π].inspect
              puts [:shebang_magic, eval("#!/usr/bin/ruby\n# -*- coding: utf-8 -*-\nπ += 1".b), π].inspect
              puts [:bom_utf8, eval("\xef\xbb\xbfπ += 1".b), π].inspect
            end
            encoded_write_shadow

            $eval_syntax_calls = 0
            class SyntaxError
              def initialize(message)
                $eval_syntax_calls += 1
                super(message)
              end
            end
            def bad_magic_source
              π = 4
              begin
                eval("# coding: UTF-8\nπ =".b)
              rescue SyntaxError => error
                puts [:invalid_body, error.class, error.message.encoding.name, π, $eval_syntax_calls].inspect
              end
            end
            bad_magic_source
            """, """
            [:binary_write, 31, 7]
            [:binary_after, NameError]
            [:magic_utf8, 9, 9]
            [:magic_binary, 37, 9]
            [:shebang_magic, 10, 10]
            [:bom_utf8, 11, 11]
            [:invalid_body, SyntaxError, "UTF-8", 4, 1]
            """ + "\n"),
        ("error-phases-and-for", """
            def eval_phases_and_for
              value = 5
              begin
                eval('value = 100; if')
              rescue SyntaxError
                puts [:syntax, value, eval('defined?(discarded_value)')].inspect
              end

              begin
                eval('value += 2; retained = 11; $eval_retained = -> { value += retained }; raise "interrupt eval"')
              rescue RuntimeError
                puts [:runtime, value, eval('defined?(retained)')].inspect
              end
              puts [:retained_after_error, $eval_retained.call, value].inspect

              for number in [2, 3]
                puts [:for_increment, eval('value += number')].inspect
              end
              puts [:after_for, eval('[value, number]')].inspect
            end
            eval_phases_and_for
            """, """
            [:syntax, 5, nil]
            [:runtime, 7, nil]
            [:retained_after_error, 18, 18]
            [:for_increment, 20]
            [:for_increment, 23]
            [:after_for, [23, 3]]
            """ + "\n"),
        ("method-return", """
            class EvalExitExample
              def exits_method
                x = 4
                begin
                  eval('x += 2; return x + 1')
                ensure
                  puts x
                end
                :unreachable
              end
              def exits_block
                x = 10
                [1].each do |i|
                  begin
                    eval('x += i; return x + 2')
                  ensure
                    puts x
                  end
                end
                :unreachable
              end
              def saves_closure
                x = 20
                eval('private_local = 2; -> { x += private_local }')
              end
            end
            example = EvalExitExample.new
            puts example.exits_method
            puts example.exits_block
            closed = example.saves_closure
            puts [closed.call, closed.call].inspect
            """, """
            6
            7
            11
            13
            [22, 24]
            """ + "\n"),
        ("retained-slots", """
            def make_eval_lifetimes(seed, next_seed = eval('seed + 2'), keyword: eval('next_seed + 3'))
              a = 100
              b = eval('fresh = 12; ->(addend) { eval("fresh += addend; seed += fresh; [fresh, seed, keyword]") }')
              [5].each do |a; shadow_only|
                shadow_only = a + 1
                eval('a += shadow_only')
                puts [:block_slot, a, shadow_only].inspect
              end
              puts [:def_slots, a, seed, next_seed, keyword, eval('defined?(fresh)')].inspect
              b
            end

            saved = make_eval_lifetimes(7)
            puts [:retained_first, saved.call(3)].inspect
            puts [:retained_second, saved.call(1)].inspect
            """, """
            [:block_slot, 11, 6]
            [:def_slots, 100, 7, 9, 12, nil]
            [:retained_first, [15, 22, 12]]
            [:retained_second, [16, 38, 12]]
            """ + "\n"),
        ("return-contexts", """
            class ReturnContextBoundary
              begin
                eval('return :bad_class_body')
              rescue LocalJumpError => error
                puts [:class_boundary, error.class, error.message].inspect
              end
            end

            begin
              [1].each do
                begin
                  eval('return :bad_top_block')
                ensure
                  puts :top_block_ensure
                end
              end
            rescue LocalJumpError => error
              puts [:top_block, error.class, error.message].inspect
            end

            def return_from_active_lambda
              x = 3
              done = -> do
                begin
                  eval('x += 2; eval("return x + 3")')
                ensure
                  puts [:lambda_ensure, x].inspect
                end
                :not_reached
              end
              puts [:lambda_return, done.call, x].inspect
              :method_after_lambda
            end
            puts return_from_active_lambda

            def return_from_expired_lambda
              make = -> { -> { eval('return 5') } }
              make.call
            end
            puts [:inner_lambda_result, return_from_expired_lambda.call].inspect

            begin
              for number in [1]
                begin
                  eval('number += 1; return :for_return')
                ensure
                  puts [:for_ensure, number].inspect
                end
              end
            rescue LocalJumpError => error
              puts [:for_boundary, error.class, error.message].inspect
            end
            puts :after_for
            """, """
            [:class_boundary, LocalJumpError, "unexpected return"]
            top_block_ensure
            [:top_block, LocalJumpError, "unexpected return"]
            [:lambda_ensure, 5]
            [:lambda_return, 8, 5]
            method_after_lambda
            [:inner_lambda_result, 5]
            [:for_ensure, 2]
            [:for_boundary, LocalJumpError, "unexpected return"]
            after_for
            """ + "\n"),
        ("top-level-return", """
            value = 1
            begin
              eval('value += 5; return 42')
            ensure
              puts [:top_level_ensure, value].inspect
            end
            puts :unexpected_return_to_script
            """, """
            [:top_level_ensure, 6]
            """ + "\n"),
        ("unset-and-siblings", """
            def unset_and_siblings(first, second: 18)
              if false
                already_declared = 9
              end
              puts [eval('defined?(already_declared)'), eval('already_declared')].inspect
              puts eval("already_declared = first; former_eval = 99; eval('already_declared += second')").inspect
              puts [already_declared, eval("defined?(former_eval)")].inspect
              left = eval('separate = 1; -> { separate += already_declared }')
              right = eval('separate = 10; -> { separate += already_declared }')
              [left, right]
            end
            left, right = unset_and_siblings(2, second: 4)
            puts [left.call, right.call, left.call, right.call].inspect
            2.times do
              puts eval('defined?(fresh_execution_name)').inspect
              puts eval('fresh_execution_name = 99')
            end
            """, """
            ["local-variable", nil]
            6
            [6, nil]
            [7, 16, 13, 22]
            nil
            99
            nil
            99
            """ + "\n"),
    ];
}
