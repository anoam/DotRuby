using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class InstanceVariableQueryTests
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidNamePreservesClrMetadata(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        using var setup = runtime.PrepareBytecode("$subject = Object.new", useJson: json);
        var receiver = setup.Execute();
        using var query = runtime.PrepareBytecode("$subject.instance_variable_get(:\"@invalid?\")", useJson: json);
        var raised = Assert.Throws<RubyRaisedException>(() => query.Execute());
        var error = Assert.IsType<RubyNameError>(raised.Error);
        Assert.Equal("NameError", error.Class.Name);
        Assert.Equal("@invalid?", error.Name);
        Assert.Same(receiver, error.Receiver);
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("storage", """
          class IvarQueryBase
            @entry = :base
          end
          class IvarQuerySubject < IvarQueryBase
            @entry = :subject
            def initialize
              @entry = nil
              @😀9 = 7
            end
            def synchronize
              @entry = :changed
            end
            def ordinary
              [@entry, defined?(@entry), defined?(@missing)]
            end
          end
          class IvarQueryChild < IvarQuerySubject
          end
          class IvarQueryName
            def initialize(target)
              @target = target
            end
            def to_str
              @target.synchronize
              "@entry"
            end
            private :to_str
          end
          class IvarQueryString < String
            def to_str
              raise "must use stored String bytes"
            end
            private :to_str
          end
          class IvarQuerySymbolCapture
            def method_missing(name)
              name
            end
          end
          subject = IvarQuerySubject.new
          puts [subject.instance_variable_get(:@entry), subject.instance_variable_defined?("@entry"),
                subject.instance_variable_get("@missing"), subject.instance_variable_defined?(:@missing)].inspect
          puts [subject.instance_variable_get("@😀9"), subject.instance_variable_get(:@😀9),
                subject.instance_variable_get("@😀9".b), subject.instance_variable_get("@\xff".b)].inspect
          binary_name = IvarQuerySymbolCapture.new.send("@\xff".b)
          puts [subject.instance_variable_defined?(binary_name), subject.instance_variable_defined?("@entry".b)].inspect
          puts [subject.instance_variable_get(IvarQueryName.new(subject)), subject.ordinary,
                subject.instance_variable_get(IvarQueryString.new("@entry"))].inspect
          puts [IvarQueryBase.instance_variable_get(:@entry), IvarQuerySubject.instance_variable_get(:@entry),
                IvarQueryChild.instance_variable_defined?(:@entry)].inspect
          [nil, false, true, 23, 100000000000000000000, 1.5, :x, Rational(1, 2), "frozen".freeze].each do |receiver|
            puts [receiver.instance_variable_get(:@entry), receiver.instance_variable_defined?(:@entry)].inspect
          end
          """, """
          [nil, true, nil, false]
          [7, 7, nil, nil]
          [false, true]
          [:changed, [:changed, "instance-variable", nil], :changed]
          [:base, :subject, false]
          [nil, false]
          [nil, false]
          [nil, false]
          [nil, false]
          [nil, false]
          [nil, false]
          [nil, false]
          [nil, false]
          [nil, false]
          """ + "\n"),
        ("errors", """
          class IvarQueryMissing
            def inspect
              "missing-name"
            end
            def to_str
              puts :nil_conversion
              nil
            end
            private :to_str
          end
          class IvarQueryWrong
            def to_str
              puts :non_string_conversion
              :symbol_result
            end
            private :to_str
          end
          class IvarQueryRaised
            def to_str
              raise "raised inside to_str"
            end
            private :to_str
          end
          class IvarQueryBrokenString < String
            def inspect
              "broken-name"
            end
          end
          invalid = "@bad!"
          begin
            nil.instance_variable_get(invalid)
          rescue NameError => error
            invalid << "later"
            puts [error.class, error.message, error.message.encoding.name].inspect
          end
          ["@", "@2x", "@@cm", "@x=", "@a-b", "@a\x00b", :"@x?", "@😀!", "@\xff!".b,
           "@\xff", IvarQueryBrokenString.new("@\xff"), IvarQueryMissing.new,
           IvarQueryWrong.new, IvarQueryRaised.new, 23].each do |name|
            begin
              42.instance_variable_defined?(name)
            rescue StandardError => error
              puts [error.class, error.message, error.message.encoding.name].inspect
            end
          end
          begin
            nil.instance_variable_get(IvarQueryRaised.new, :extra)
          rescue ArgumentError => error
            puts [error.class, error.message, error.message.encoding.name].inspect
          end
          begin
            nil.instance_variable_defined?
          rescue ArgumentError => error
            puts [error.class, error.message, error.message.encoding.name].inspect
          end
          puts [nil.instance_variable_get(:@unused, **{}), nil.instance_variable_defined?(:@unused) { raise "not run" }].inspect
          """, """
          [NameError, "`@bad!later' is not allowed as an instance variable name", "US-ASCII"]
          [NameError, "`@' is not allowed as an instance variable name", "US-ASCII"]
          [NameError, "`@2x' is not allowed as an instance variable name", "US-ASCII"]
          [NameError, "`@@cm' is not allowed as an instance variable name", "US-ASCII"]
          [NameError, "`@x=' is not allowed as an instance variable name", "US-ASCII"]
          [NameError, "`@a-b' is not allowed as an instance variable name", "US-ASCII"]
          [NameError, "`@a\x00b' is not allowed as an instance variable name", "US-ASCII"]
          [NameError, "`@x?' is not allowed as an instance variable name", "US-ASCII"]
          [NameError, "`@😀!' is not allowed as an instance variable name", "UTF-8"]
          [NameError, "`@\xFF!' is not allowed as an instance variable name", "ASCII-8BIT"]
          [EncodingError, "invalid symbol in encoding UTF-8 :\"@\\xFF\"", "ASCII-8BIT"]
          [EncodingError, "invalid symbol in encoding UTF-8 :broken-name", "ASCII-8BIT"]
          nil_conversion
          [TypeError, "missing-name is not a symbol nor a string", "ASCII-8BIT"]
          non_string_conversion
          [TypeError, "can't convert IvarQueryWrong to String (IvarQueryWrong#to_str gives Symbol)", "ASCII-8BIT"]
          [RuntimeError, "raised inside to_str", "UTF-8"]
          [TypeError, "23 is not a symbol nor a string", "ASCII-8BIT"]
          [ArgumentError, "wrong number of arguments (given 2, expected 1)", "ASCII-8BIT"]
          [ArgumentError, "wrong number of arguments (given 0, expected 1)", "ASCII-8BIT"]
          [nil, false]
          """ + "\n"),
    ];
}
