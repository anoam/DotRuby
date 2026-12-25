using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class KernelEvalTests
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
        ("arity-and-effects", """
            class ArgumentError
              def initialize(message)
                puts [:arity, message, message.encoding.name, yield].inspect
                super(message)
              end
            end
            begin
              Kernel.eval(**{}) { :empty }
            rescue ArgumentError
            end
            begin
              Kernel.eval('raise "source must not run"', nil, 'name', 1, :extra) { :surplus }
            rescue ArgumentError
            end
            class EvalEffects
              TAG = 57
              def execute
                begin
                  eval('@record = TAG; raise "abort body"')
                rescue RuntimeError
                  puts [:effect, @record, eval('TAG')].inspect
                end
                puts [:last_value, eval('0; @record + 1')].inspect
              end
            end
            EvalEffects.new.execute
            """, """
            [:arity, "wrong number of arguments (given 0, expected 1..4)", "ASCII-8BIT", :empty]
            [:arity, "wrong number of arguments (given 5, expected 1..4)", "ASCII-8BIT", :surplus]
            [:effect, 57, 57]
            [:last_value, 58]
            """ + "\n"),
        ("protected-policy", """
            module EvalPolicyFixture
              class Example
                CONST = 73
                eval("protected; def created_inside_eval; CONST; end")
                def after_eval
                  created_inside_eval
                end
                def nested_run
                  [eval("self"), eval("eval('CONST')")]
                end
              end
            end
            exam = EvalPolicyFixture::Example.new
            puts [exam.respond_to?(:created_inside_eval), exam.respond_to?(:after_eval),
                  exam.after_eval, exam.nested_run[0].equal?(exam), exam.nested_run[1]].inspect
            class EvalReentrantSource
              def to_str
                puts [eval('self').equal?(self), eval('40 + 2')].inspect
                "self"
              end
              private :to_str
            end
            puts eval(EvalReentrantSource.new).equal?(self)

            class EvalInheritedPolicy
              def run
                inherited_policy
              end
              protected
              eval('def inherited_policy; 47; end')
            end

            policy = EvalInheritedPolicy.new
            puts [policy.respond_to?(:inherited_policy), policy.run].inspect
            """, """
            [false, true, 73, true, 73]
            [true, 42]
            true
            [false, 47]
            """ + "\n"),
        ("receiver-and-cref", """
            module EvalLexicalOuter
              MARK = 41
              class Parent
                def initialize(marker)
                  @marker = marker
                end
                def evaluate_on(other)
                  direct = eval('[self, @marker, MARK]')
                  via_send = other.send(:eval, '[self, @marker, MARK]')
                  via_public_send = Kernel.public_send(:eval, '[self, MARK]')
                  puts [direct[0].equal?(self), direct[1], direct[2]].inspect
                  puts [via_send[0].equal?(other), via_send[1], via_send[2]].inspect
                  puts [via_public_send[0].equal?(Kernel), via_public_send[1]].inspect
                  begin
                    other.public_send(:eval, 'raise "body ran"')
                  rescue NoMethodError => error
                    puts [:private, error.message.start_with?("private method")].inspect
                  end
                end
                def evaluate_in_block
                  [1].each do
                    puts [:block, eval('eval("MARK")'), eval('@marker += 2'), @marker].inspect
                  end
                end
              end
            end

            class OtherEvalSubject < EvalLexicalOuter::Parent
              MARK = 900
            end
            first = OtherEvalSubject.new(6)
            first.evaluate_on(OtherEvalSubject.new(11))
            first.evaluate_in_block
            """, """
            [true, 6, 41]
            [true, 11, 41]
            [true, 41]
            [:private, true]
            [:block, 41, 8, 8]
            """ + "\n"),
        ("reentry-and-forms", """
            module EvalCarrier
              MARK = 17
              class Source
                def initialize(mode)
                  @mode = mode
                end
                def to_str
                  puts [:source, @mode, eval('self').equal?(self), Kernel.eval('MARK')].inspect
                  return :bad if @mode == :bad_result
                  raise ArgumentError, 'conversion stopped' if @mode == :raises
                  '[self, ENV_MARK]'
                end
                private :to_str
              end
            end

            module EvalOuterContext
              ENV_MARK = 23
              class Consumer
                def run
                  [:bad_result, :raises, :ok].each do |mode|
                    begin
                      result = eval(EvalCarrier::Source.new(mode))
                      puts [:outer_value, result[0].equal?(self), result[1]].inspect
                    rescue TypeError, ArgumentError => error
                      puts [:outer_error, error.class, error.message].inspect
                    end
                    puts [:restored, eval('self').equal?(self), eval('ENV_MARK')].inspect
                  end
                  begin
                    eval('if true')
                  rescue SyntaxError
                    puts [:syntax, eval('ENV_MARK')].inspect
                  end
                end
              end
            end
            EvalOuterContext::Consumer.new.run

            [true, false, 1, :name].each do |binding_candidate|
              begin
                eval('raise "source must not run"', binding_candidate)
              rescue TypeError => error
                puts [error.class, error.message.encoding.name, error.message].inspect
              end
            end
            """, """
            [:source, :bad_result, true, 17]
            [:outer_error, TypeError, "can't convert EvalCarrier::Source to String (EvalCarrier::Source#to_str gives Symbol)"]
            [:restored, true, 23]
            [:source, :raises, true, 17]
            [:outer_error, ArgumentError, "conversion stopped"]
            [:restored, true, 23]
            [:source, :ok, true, 17]
            [:outer_value, true, 23]
            [:restored, true, 23]
            [:syntax, 23]
            [TypeError, "ASCII-8BIT", "wrong argument type true (expected binding)"]
            [TypeError, "ASCII-8BIT", "wrong argument type false (expected binding)"]
            [TypeError, "ASCII-8BIT", "wrong argument type Integer (expected binding)"]
            [TypeError, "ASCII-8BIT", "wrong argument type Symbol (expected binding)"]
            """ + "\n"),
        ("source-encoding", """
            [
              "'a'",
              "'a'".b,
              "'a'".force_encoding("US-ASCII"),
              "'\xFF'".b,
              "'\xFF'",
              "# coding: utf-8\n'é'".b,
              "# coding: ASCII-8BIT\n'é'"
            ].each do |source|
              begin
                result = eval(source)
                puts [source.encoding.name, result.encoding.name, result.bytes].inspect
              rescue SyntaxError, ArgumentError => error
                puts [source.encoding.name, error.class].inspect
              end
            end
            begin
              puts eval("2\0 + 3")
            rescue SyntaxError, ArgumentError => error
              puts [error.class, error.message].inspect
            end
            """, """
            ["UTF-8", "UTF-8", [97]]
            ["ASCII-8BIT", "ASCII-8BIT", [97]]
            ["US-ASCII", "US-ASCII", [97]]
            ["ASCII-8BIT", "ASCII-8BIT", [255]]
            ["UTF-8", SyntaxError]
            ["ASCII-8BIT", "UTF-8", [195, 169]]
            ["UTF-8", "ASCII-8BIT", [195, 169]]
            2
            """ + "\n"),
        ("syntax-initialization", """
            class SyntaxError
              def initialize(message)
                $eval_syntax_message = message
                begin
                  puts [:syntax_initialize, message.encoding.name, message.empty?, yield].inspect
                rescue LocalJumpError
                  puts [:syntax_initialize, message.encoding.name, message.empty?, :no_block].inspect
                end
                super(message)
              end
            end
            begin
              eval('if true') { :eval_block }
            rescue SyntaxError => error
              puts [:syntax_error, error.class, error.message.encoding.name,
                    error.message.equal?($eval_syntax_message), error.message.empty?].inspect
            end
            """, """
            [:syntax_initialize, "UTF-8", true, :eval_block]
            [:syntax_error, SyntaxError, "UTF-8", true, false]
            """ + "\n"),
        ("syntax-source-encoding", """
            class SyntaxError
              def initialize(message)
                puts [:at_init, message.encoding.name].inspect
                super(message)
              end
            end
            ['if', 'if'.b, 'if'.force_encoding('US-ASCII'),
             "# coding: UTF-8\nif".b, "# coding: ASCII-8BIT\nif"].each do |source|
              begin
                eval(source)
              rescue SyntaxError => error
                puts [:raised, error.message.encoding.name].inspect
              end
            end
            """, """
            [:at_init, "UTF-8"]
            [:raised, "UTF-8"]
            [:at_init, "ASCII-8BIT"]
            [:raised, "ASCII-8BIT"]
            [:at_init, "US-ASCII"]
            [:raised, "US-ASCII"]
            [:at_init, "UTF-8"]
            [:raised, "UTF-8"]
            [:at_init, "ASCII-8BIT"]
            [:raised, "ASCII-8BIT"]
            """ + "\n"),
        ("yield-and-super", """
            def evaluate_yield
              eval("yield 4")
            end
            def evaluate_module_yield
              Kernel.eval("yield 5")
            end
            puts evaluate_yield { |number| number + 1 }
            puts evaluate_module_yield { |number| number + 2 }
            begin
              evaluate_yield
            rescue LocalJumpError => error
              puts [error.class, error.message].inspect
            end
            begin
              eval("yield 1")
            rescue SyntaxError => error
              puts error.class
            end

            class EvalGrammarParent
              def through_super(number)
                number * 2
              end
            end

            class EvalGrammarChild < EvalGrammarParent
              def through_super(number)
                [eval('super(3)'), eval('super')]
              end
            end

            puts EvalGrammarChild.new.through_super(7).inspect
            puts eval("local = 18; local + 1", nil)

            begin
              eval('super')
            rescue NoMethodError => error
              puts [error.class, error.message, error.message.encoding.name].inspect
            end

            def class_body_yield
              eval('class NestedEvalYield; yield; end')
            end
            begin
              class_body_yield { raise "must not run" }
            rescue SyntaxError => error
              puts [error.class, defined?(NestedEvalYield)].inspect
            end
            """, """
            5
            7
            [LocalJumpError, "no block given (yield)"]
            SyntaxError
            [6, 14]
            19
            [NoMethodError, "super called outside of method", "ASCII-8BIT"]
            [SyntaxError, nil]
            """ + "\n"),
        ("recursion-and-unwind", """
            class RecursiveEvalSubject
              MARK = 91
              def dive
                eval('dive')
              end
              def recover
                begin
                  dive
                rescue SystemStackError => error
                  puts [:caught, error.class, eval('self').equal?(self), eval('MARK')].inspect
                end
              end
            end
            RecursiveEvalSubject.new.recover
            puts [:top, eval('6 * 7')].inspect

            class RecursiveEvalSource
              def to_str
                eval(self)
              end
              private :to_str
            end
            begin
              eval(RecursiveEvalSource.new)
            rescue SystemStackError => error
              puts [:coercion, error.class, eval("5 + 6")].inspect
            ensure
              puts [:ensure, Kernel.eval("7 + 7")].inspect
            end
            """, """
            [:caught, SystemStackError, true, 91]
            [:top, 42]
            [:coercion, SystemStackError, 11]
            [:ensure, 14]
            """ + "\n"),
        ("unknown-encoding", """
            class ArgumentError
              def initialize(message)
                begin
                  eval_block = yield
                rescue LocalJumpError
                  eval_block = :no_block
                end
                puts [:argument_initialize, message, message.encoding.name, eval_block].inspect
                super(message)
              end
            end

            ["# coding: M4de_UP-v2\n1", "# coding: no-\xFF\n1".b, "# encoding: \"n☃pe\"\n1"].each do |source|
              begin
                eval(source) { :attached }
              rescue ArgumentError => error
                puts [error.class, error.message.encoding.name].inspect
              end
            end
            puts eval("2 + 3")
            """, """
            [:argument_initialize, "unknown encoding name: M4de_UP-v2", "ASCII-8BIT", :no_block]
            [ArgumentError, "ASCII-8BIT"]
            [:argument_initialize, "unknown encoding name: no-\xFF", "ASCII-8BIT", :no_block]
            [ArgumentError, "ASCII-8BIT"]
            [:argument_initialize, "unknown encoding name: n\xE2\x98\x83pe", "ASCII-8BIT", :no_block]
            [ArgumentError, "ASCII-8BIT"]
            5
            """ + "\n"),
    ];
}
