using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ReflectiveSendTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BothEntriesForwardKeywordsAndBlockWithOrdinaryControlExits(bool json)
    {
        const string source = """
            class LetterReceiver
              def deliver(payload, stamp: 10)
                [payload, stamp, yield]
              ensure
                puts :delivered
              end
              private :deliver
            end
            class LetterName
              def to_str
                puts :name_converted
                "deliver"
              end
              private :to_str
            end
            class LetterChild < LetterReceiver
              def send(*arguments, **keywords)
                [:override, super]
              end
            end
            letter = LetterChild.new
            puts letter.send(LetterName.new, {:stamp => 1}, stamp: 2) { :attached }.inspect
            puts letter.__send__("deliver", {:stamp => 3}, **{}) { :empty }.inspect
            puts BasicObject.new.__send__(:!).inspect
            puts letter.__send__(:deliver, :payload) { break :broke }
            def leave_delivery(receiver)
              receiver.__send__(:deliver, :payload) { return :returned }
              :unreachable
            end
            puts leave_delivery(letter)
            """;
        const string expected = """
            name_converted
            delivered
            [:override, [{:stamp=>1}, 2, :attached]]
            delivered
            [{:stamp=>3}, 10, :empty]
            false
            delivered
            broke
            delivered
            returned
            """;

        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected + "\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingHookAndPreTargetErrorsRetainTheirOwnContexts(bool json)
    {
        const string source = """
            class MissingLetter
              def method_missing(name, value, stamp:)
                [name.class, name.to_s, value, stamp, yield]
              end
              private :method_missing
            end
            class UnknownLetterName
              def to_str
                "mailbox_m8_developer_712"
              end
              private :to_str
            end
            letter = MissingLetter.new
            puts letter.__send__(UnknownLetterName.new, {:stamp => 3}, stamp: 4) { :missing }.inspect
            class OrdinaryLetter
            end
            begin
              OrdinaryLetter.new.send("mailbox_m8_developer_713")
            rescue NoMethodError => error
              puts [error.class, error.message, error.message.encoding.name].inspect
            end
            begin
              OrdinaryLetter.new.send(17)
            rescue TypeError => error
              puts [error.class, error.message].inspect
            end
            class ArgumentError
              def initialize(message)
                puts [message, message.encoding.name].inspect
                puts yield
              rescue LocalJumpError
                puts :no_passed_block
              end
            end
            begin
              letter.send(**{}) { :unexpected }
            rescue ArgumentError
              puts :empty_name
            end
            def missing_name_in_method(receiver)
              receiver.__send__ { :unexpected }
            rescue ArgumentError
              puts :empty_name_in_method
            end
            missing_name_in_method(letter) { :caller }
            """;
        const string expected = """
            [Symbol, "mailbox_m8_developer_712", {:stamp=>3}, 4, :missing]
            [NoMethodError, "undefined method `mailbox_m8_developer_713' for an instance of OrdinaryLetter", "US-ASCII"]
            [TypeError, "17 is not a symbol nor a string"]
            ["no method name given", "ASCII-8BIT"]
            no_passed_block
            empty_name
            ["no method name given", "ASCII-8BIT"]
            caller
            empty_name_in_method
            """;

        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected + "\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreparedCallTracksReplacementAndUndefAndUsesSeparateOwners(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        RubyObject Run(string source)
        {
            using var code = runtime.PrepareBytecode(source, useJson: json);
            return code.Execute();
        }

        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        var ownMethod = typeof(RubyModule).GetMethod("FindOwnMethod", Internal)!;
        var basicObject = Run("BasicObject");
        var kernel = Run("Kernel");
        Assert.NotNull(ownMethod.Invoke(basicObject, ["__send__"]));
        Assert.Null(ownMethod.Invoke(basicObject, ["send"]));
        Assert.NotNull(ownMethod.Invoke(kernel, ["send"]));
        Assert.Null(ownMethod.Invoke(kernel, ["__send__"]));

        var target = Run("""
            class DispatchSubject
              def reply
                :original
              end
              private :reply
              def method_missing(name)
                [:missing, name]
              end
              private :method_missing
            end
            $dispatch_subject = DispatchSubject.new
            DispatchSubject
            """);

        using var script = runtime.PrepareBytecode("""
            puts $dispatch_subject.send(:reply).inspect
            puts $dispatch_subject.__send__("reply").inspect
            """, useJson: json);
        script.Execute();
        Run("""
            class DispatchSubject
              def reply
                :replaced
              end
            end
            """);
        script.Execute();

        // Ruby undef syntax is outside the current VM subset.
        typeof(RubyModule).GetMethod("UndefineMethod", Internal)!.Invoke(target, ["reply"]);
        script.Execute();
        Assert.Equal(":original\n:original\n:replaced\n:replaced\n[:missing, :reply]\n[:missing, :reply]\n",
            output.ToString());
    }
}
