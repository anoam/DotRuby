using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class PublicSendTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SameClassCallerCanReflectivelyInvokeOnlyPublicTargets(bool json)
    {
        const string source = """
            class PublicSendPeer
              def reply(data, key:)
                [data, key, yield]
              end
              def secret
                :private_body
              end
              private :secret
              def guarded
                :protected_body
              end
              protected :guarded
              def relay(peer)
                puts peer.guarded
                puts peer.public_send(:guarded, {key: 1}, key: 2) { :attached }.inspect
                puts peer.send(:secret)
                puts peer.__send__(:guarded)
              end
              def method_missing(name, data, key:)
                [name, data, key, yield]
              end
              private :method_missing
            end
            peer = PublicSendPeer.new
            puts peer.public_send("reply", {key: 1}, key: 2) { :public }.inspect
            peer.relay(PublicSendPeer.new)
            puts peer.public_send(:secret, {key: 3}, key: 4) { :private }.inspect
            puts peer.public_send(:method_missing, :explicit, {key: 5}, key: 6) { :direct }.inspect
            """;
        const string expected = """
            [{:key=>1}, 2, :public]
            protected_body
            [:guarded, {:key=>1}, 2, :attached]
            private_body
            protected_body
            [:secret, {:key=>3}, 4, :private]
            [:explicit, {:key=>5}, 6, :direct]
            """;

        AssertOutput(source, expected, json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConversionAndErrorInitializationUseThePublicSendFrame(bool json)
    {
        const string source = """
            class PublicSendTarget
              def result
                :base
              end
              def required(value)
                value
              end
            end
            class PublicSendName
              def initialize(target)
                @target = target
              end
              def to_str
                receiver = @target
                class << receiver
                  def result
                    :singleton
                  end
                end
                "result"
              end
              private :to_str
            end
            target = PublicSendTarget.new
            puts target.public_send(PublicSendName.new(target))
            target = PublicSendTarget.new
            puts target.send(PublicSendName.new(target))

            class ArgumentError
              def initialize(message)
                puts [message, message.encoding.name].inspect
                puts yield
              end
            end
            def public_send_errors(receiver)
              begin
                receiver.public_send(**{}) { :attached }
              rescue ArgumentError
                puts :caught
              end
              begin
                receiver.public_send(:required) { :binding }
              rescue ArgumentError
                puts :caught
              end
              begin
                receiver.send { :unused }
              rescue ArgumentError
                puts :caught
              end
            end
            public_send_errors(target) { :lexical }
            """;
        const string expected = """
            singleton
            base
            ["no method name given", "ASCII-8BIT"]
            attached
            caught
            ["wrong number of arguments (given 0, expected 1)", "ASCII-8BIT"]
            binding
            caught
            ["no method name given", "ASCII-8BIT"]
            lexical
            caught
            """;

        AssertOutput(source, expected, json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingReasonSurvivesRewritingAndTracksNestedPublicDispatch(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        using var setup = runtime.PrepareBytecode("""
            class PublicSendOuter
              def private_body
              end
              private :private_body
              def method_missing(name, nested = nil)
                if nested
                  begin
                    PublicSendInner.new.public_send(nested)
                  rescue NoMethodError => error
                    puts error.message
                  end
                end
                super(:rewritten)
              end
              private :method_missing
            end
            class PublicSendInner
              def protected_body
              end
              protected :protected_body
            end
            $public_send_outer = PublicSendOuter.new
            """, useJson: json);
        setup.Execute();

        using var call = runtime.PrepareBytecode("$public_send_outer.public_send(:private_body)", useJson: json);
        var failure = Assert.Throws<RubyRaisedException>(() => call.Execute());
        var error = Assert.IsType<RubyNameError>(failure.Error);
        Assert.Equal("NoMethodError", error.Class.Name);
        Assert.Equal("rewritten", error.Name);
        Assert.Equal("PublicSendOuter", error.Receiver.Class.Name);
        Assert.Equal("private method `rewritten' called for an instance of PublicSendOuter", error.Message);

        using var nestedCall = runtime.PrepareBytecode(
            "$public_send_outer.public_send(:private_body, :protected_body)", useJson: json);
        var nestedFailure = Assert.Throws<RubyRaisedException>(() => nestedCall.Execute());
        Assert.Equal("protected method `rewritten' called for an instance of PublicSendOuter", nestedFailure.Message);
        Assert.Equal("protected method `protected_body' called for an instance of PublicSendInner\n", output.ToString());

        Assert.Equal(error.Message, Assert.Throws<RubyRaisedException>(() => call.Execute()).Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnknownNameErrorRetainsReasonOnlyOnThePublicEntry(bool json)
    {
        const string source = """
            class PublicSendUnknownName
              def secret
              end
              private :secret
              def method_missing(name, entry)
                absent = "public_send_unknown_" + "dynamic_name"
                begin
                  if entry == :public
                    Object.new.public_send(absent)
                  else
                    Object.new.send(absent)
                  end
                rescue NoMethodError
                end
                super(:rewritten)
              end
              private :method_missing
            end
            receiver = PublicSendUnknownName.new
            [:public, :permissive].each do |entry|
              begin
                receiver.public_send(:secret, entry)
              rescue NoMethodError => error
                puts error.message
              end
            end
            """;
        const string expected = """
            private method `rewritten' called for an instance of PublicSendUnknownName
            undefined method `rewritten' for an instance of PublicSendUnknownName
            """;

        AssertOutput(source, expected, json);
    }

    private static void AssertOutput(string source, string expected, bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected + "\n", output.ToString());
    }
}
