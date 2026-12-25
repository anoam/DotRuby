using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ProtectedVisibilityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InheritedDeclarationUsesItsOwnAccessOwnerAndLiveBody(bool json)
    {
        const string source = """
            class CredentialOrigin
              def token
                :origin
              end
            end
            class CredentialIssuer < CredentialOrigin
              def token
                [:issued, super]
              end
              def inspect_peer(peer)
                peer.token
              rescue NoMethodError => error
                error.message
              end
            end
            class CredentialHolder < CredentialIssuer
              protected "token"
              def inspect_peer(peer)
                [defined?(peer.token), peer.token, peer.respond_to?(:token), peer.respond_to?(:token, true)]
              end
            end
            holder = CredentialHolder.new
            puts CredentialIssuer.new.inspect_peer(holder)
            puts holder.inspect_peer(holder).inspect
            puts holder.__send__(:token).inspect
            class CredentialIssuer
              def token
                [:renewed, super]
              end
            end
            puts holder.inspect_peer(holder).inspect
            """;

        AssertOutput(source, json, """
            protected method `token' called for an instance of CredentialHolder
            ["method", [:issued, :origin], false, true]
            [:issued, :origin]
            ["method", [:renewed, :origin], false, true]
            """);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LexicalDeclarationsApplyToMixinsClassesSingletonBodiesAndBlocks(bool json)
    {
        const string source = """
            module Seal
              protected
              def sign
                :signed
              end
            end
            class Certificate
              include Seal
              def verify(peer)
                [defined?(sign), defined?(self.sign), defined?(peer.sign), peer.sign]
              end
              1.times { protected }
              def local_seal
                :local
              end
              class << self
                protected
                def issuer
                  :issuer
                end
              end
              class << self
                def issue
                  [defined?(Certificate.issuer), Certificate.issuer]
                end
              end
            end
            class Certificate
              def reopened
                :reopened
              end
            end
            certificate = Certificate.new
            puts certificate.verify(Certificate.new).inspect
            puts [certificate.respond_to?(:local_seal), certificate.__send__(:local_seal), certificate.reopened].inspect
            puts Certificate.issue.inspect
            """;

        AssertOutput(source, json, """
            ["method", nil, nil, :signed]
            [false, :local, :reopened]
            ["method", :issuer]
            """);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeniedCallsUseCurrentMissingHookWithKeywordsAndBlock(bool json)
    {
        const string source = """
            class Packet
              def read(header, flag:)
                [header, flag]
              end
              def checksum(flag:)
                flag
              end
              puts protected(:read, "checksum").inspect
              def method_missing(name, header = nil, flag:)
                return [name, header, flag, yield] if name == :read
                super
              end
              private :method_missing
            end
            packet = Packet.new
            puts packet.read({:pos => 1}, flag: 2) { :attached }.inspect
            puts packet.read(:payload, flag: 3) { break :left }.inspect
            begin
              packet.checksum(flag: 4)
            rescue NoMethodError => error
              puts [error.class, error.message, error.message.encoding.name].inspect
            end
            """;

        AssertOutput(source, json, """
            [:read, "checksum"]
            [:read, {:pos=>1}, 2, :attached]
            :left
            [NoMethodError, "protected method `checksum' called for an instance of Packet", "US-ASCII"]
            """);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NamedProtectionInvalidatesPreparedIntegerOperatorFastPath(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        using var send = runtime.PrepareBytecode("""
            begin
              puts 2 + 3
            rescue NoMethodError => error
              puts error.message
            end
            """, useJson: json);
        send.Execute();
        using var protect = runtime.PrepareBytecode("""
            class Integer
              protected :+
              def combine(other)
                self + other
              end
            end
            puts 2.combine(3)
            puts 2.__send__(:+, 3)
            """, useJson: json);
        protect.Execute();
        send.Execute();
        Assert.Equal("5\n5\n5\nprotected method `+' called for an instance of Integer\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CaseMatchingKeepsItsImplicitDispatchForProtectedEquality(bool json)
    {
        const string source = """
            class Range
              protected :===
            end
            pattern = 1..3
            ordinary_when = case 1
            when pattern
              :matched
            end
            splat_when = case 1
            when *[pattern]
              :matched
            end
            begin
              pattern === 1
            rescue NoMethodError => error
              puts error.message
            end
            puts [ordinary_when, splat_when].inspect
            """;

        AssertOutput(source, json, """
            protected method `===' called for an instance of Range
            [:matched, :matched]
            """);
    }

    private static void AssertOutput(string source, bool json, string expected)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected + "\n", output.ToString());
    }
}
