using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringByteIndexTests
{
    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits,
            name == "subclass" ? StringSubclassFixture.SetUpBinaryText : null);
        Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("positions", """
            s = "éあaé\x00"
            puts [s.index("a"), s.byteindex("a"), s.byteindex("é", 2), s.byteindex("é", -3), s.byteindex("\x00")].inspect
            puts [s.byteindex(""), s.byteindex("", 9), s.byteindex("", 10), s.byteindex("", -9), s.byteindex("", -10)].inspect
            puts ["aaaa".byteindex("aaa", 1), "</</h".byteindex("</h"), "ありがとう".byteindex("が"), "".byteindex("")].inspect
            puts ["a\xffa".byteindex("a", 1), "\xff".byteindex("\xff"), "É".b.byteindex("\x89".b, 1)].inspect
            puts ["abc".force_encoding("US-ASCII").byteindex("é"), "été".byteindex("t".force_encoding("US-ASCII"))].inspect
            puts ["abc".byteindex("b", 1.8), "abc".byteindex("b", -1.8), "aa".byteindex("", -(2 ** 63))].inspect
            """, """
            [2, 5, 6, 6, 8]
            [0, 9, nil, 0, nil]
            [1, 2, 6, 0]
            [2, nil, 1]
            [nil, 2]
            [1, nil, nil]
            """ + "\n"),
        ("boundaries", """
            def probe(text, pattern, start)
              puts text.byteindex(pattern, start).inspect
            rescue => e
              puts e.class, e.message, e.message.encoding.name
            end
            probe("あ", nil, -1)
            probe("a\x80", "", 1)
            probe("\x80", "", 0)
            probe("\x80", "", 1)
            probe("\xe2\x80", "", 1)
            probe("a\x80".b, "\x80".b, 1)
            probe("a\x80".force_encoding("US-ASCII"), "", 1)
            probe("\x80".b, "é", 1)
            probe("\x80".b, "\xc3", 0)
            probe("é", "é".b, 4)
            needle = "a".tr("^x", "©")
            puts ["é".byteindex(needle), "a\xA9".byteindex(needle), "é\xA9".byteindex(needle)].inspect
            """, """
            IndexError
            offset 2 does not land on character boundary
            ASCII-8BIT
            IndexError
            offset 1 does not land on character boundary
            ASCII-8BIT
            0
            1
            IndexError
            offset 1 does not land on character boundary
            ASCII-8BIT
            1
            1
            Encoding::CompatibilityError
            incompatible character encodings: ASCII-8BIT and UTF-8
            ASCII-8BIT
            Encoding::CompatibilityError
            incompatible character encodings: ASCII-8BIT and UTF-8
            ASCII-8BIT
            nil
            [nil, 1, 2]
            """ + "\n"),
        ("cache", """
            ["a", "a".b, ""].each do |needle|
              [0, 1, 2].each do |start|
                s = "\x7e".b.succ!
                puts [s.byteindex(needle, start), s.succ.ascii_only?].inspect
              end
            end
            s = "\x7f".b
            puts s.ascii_only?
            needle = s.succ
            puts ["\xe1\x80".byteindex(needle), "\xe1\x80x".byteindex(needle), "À\x80".byteindex(needle)].inspect
            """, """
            [nil, true]
            [nil, true]
            [nil, false]
            [nil, false]
            [nil, false]
            [nil, false]
            [0, false]
            [1, false]
            [nil, false]
            true
            [nil, 1, 2]
            """ + "\n"),
        ("mutation", """
            class Offset
              def to_int
                puts :offset
                $s.replace("éabc")
                -3
              end
              private :to_int
            end
            class Pattern
              def initialize(text, pattern)
                @text = text
                @pattern = pattern
              end
              def to_str
                puts :pattern
                $s.replace(@text)
                @pattern
              end
              private :to_str
            end
            $s = "z"
            puts $s.byteindex(Pattern.new("éba", "a"), Offset.new), $s
            puts $s.byteindex(Pattern.new("", ""), 3).inspect, $s.bytesize
            $s = "ab"
            puts $s.byteindex(Pattern.new("é", "a".tr("^x", "©")), 1), $s
            puts $s.byteindex(Pattern.new("x", ""), 3).inspect, $s
            puts $s.byteindex(Pattern.new("x", ""), -3).inspect, $s
            begin
              $s.byteindex(Pattern.new("x", ""), 1)
            rescue IndexError => e
              puts e.message, $s
            end
            """, """
            offset
            pattern
            3
            éba
            pattern
            nil
            0
            pattern
            1
            é
            nil
            é
            nil
            é
            offset 1 does not land on character boundary
            é
            """ + "\n"),
        ("protocols", """
            class Change
              def respond_to?(name, priv = false)
                puts [name, priv].inspect
                class << self
                  def to_int; 1; end
                  def to_str; "a"; end
                  private :to_str
                  private :to_int
                end
                true
              end
            end
            class Masked
              def respond_to?(name, priv = false)
                puts [name, priv].inspect
                false
              end
              def to_str; raise "called to_str"; end
              def to_int; raise "called to_int"; end
            end
            class Bad
              def to_int; nil; end
              def to_str; 1; end
            end
            class Fail
              def to_str
                raise $raised
              end
            end
            def invoke(*args)
              puts "aba".byteindex(*args) { raise "unused" }
            rescue => e
              puts e.class, e.message, e.message.encoding.name
            end
            invoke(Change.new, Change.new)
            invoke(Masked.new)
            invoke("a", Masked.new)
            invoke(Bad.new)
            invoke("a", Bad.new)
            invoke("a", nil)
            invoke("a", Float::NAN)
            invoke("a", 2 ** 63)
            invoke("a", -(2 ** 63) - 1)
            invoke("b", **{})
            invoke(flag: true)
            $raised = TypeError.new("raised")
            begin
              "abc".byteindex(Fail.new)
            rescue TypeError => e
              puts e.equal?($raised), e.message
            end
            """, """
            [:to_int, true]
            [:to_str, true]
            2
            [:to_str, true]
            TypeError
            no implicit conversion of Masked into String
            ASCII-8BIT
            [:to_int, true]
            TypeError
            no implicit conversion of Masked into Integer
            ASCII-8BIT
            TypeError
            can't convert Bad to String (Bad#to_str gives Integer)
            ASCII-8BIT
            TypeError
            can't convert Bad to Integer (Bad#to_int gives NilClass)
            ASCII-8BIT
            TypeError
            no implicit conversion from nil to integer
            ASCII-8BIT
            RangeError
            float NaN out of range of integer
            ASCII-8BIT
            RangeError
            bignum too big to convert into `long'
            ASCII-8BIT
            RangeError
            bignum too big to convert into `long'
            ASCII-8BIT
            1
            TypeError
            no implicit conversion of Hash into String
            ASCII-8BIT
            true
            raised
            """ + "\n"),
        ("errors", """
            module BindingTrace
              def initialize(text)
                puts text, text.encoding.name, yield
                super("bound")
              end
            end
            class ArgumentError
              prepend BindingTrace
            end
            class TypeError
              prepend BindingTrace
            end
            class RangeError
              prepend BindingTrace
            end
            class IndexError
              prepend BindingTrace
            end
            class Encoding::CompatibilityError
              prepend BindingTrace
            end
            class Arity
              def to_str(arg); end
            end
            def invoke(*args)
              "é".byteindex(*args) { :callee }
            rescue => e
              puts e.class, e.message
            end
            invoke() { :outer }
            invoke("", 1, 2) { :outer }
            invoke("", 1) { :outer }
            invoke(nil) { :outer }
            invoke("", -Float::INFINITY) { :outer }
            invoke("é".b) { :outer }
            invoke(Arity.new) { :outer }
            """, """
            wrong number of arguments (given 0, expected 1..2)
            ASCII-8BIT
            callee
            ArgumentError
            bound
            wrong number of arguments (given 3, expected 1..2)
            ASCII-8BIT
            callee
            ArgumentError
            bound
            offset 1 does not land on character boundary
            ASCII-8BIT
            callee
            IndexError
            bound
            no implicit conversion of nil into String
            ASCII-8BIT
            callee
            TypeError
            bound
            float -Inf out of range of integer
            ASCII-8BIT
            callee
            RangeError
            bound
            incompatible character encodings: UTF-8 and ASCII-8BIT
            ASCII-8BIT
            callee
            Encoding::CompatibilityError
            bound
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            callee
            ArgumentError
            bound
            """ + "\n"),
        ("messages", """
            [IndexError, RangeError, Encoding::CompatibilityError].each do |type|
              text = "\xff".b
              error = type.new(text)
              text << "!"
              puts [error.message.equal?(text), error.message.bytes, error.message.encoding.name].inspect
              begin
                raise type, text
              rescue => e
                text << "?"
                puts [e.class, e.message.equal?(text), e.message.bytes, e.message.encoding.name].inspect
              end
            end
            """, """
            [true, [255, 33], "ASCII-8BIT"]
            [IndexError, true, [255, 33, 63], "ASCII-8BIT"]
            [true, [255, 33], "ASCII-8BIT"]
            [RangeError, true, [255, 33, 63], "ASCII-8BIT"]
            [true, [255, 33], "ASCII-8BIT"]
            [Encoding::CompatibilityError, true, [255, 33, 63], "ASCII-8BIT"]
            """ + "\n"),
        ("lookup", """
            def locate(s)
              s.byteindex("a") { raise "unused" }
            end
            s = "éa"
            key = {s => 1}.keys[0]
            class String
              def index(*args); raise "index"; end
              def bytesize; raise "bytesize"; end
              def to_str; raise "to_str"; end
            end
            puts s.respond_to?(:byteindex), locate(s), locate(key)
            module Wrapped
              def byteindex(pattern)
                puts :wrapper
                super
              end
            end
            class String
              prepend Wrapped
            end
            puts locate(s)
            class << s
              def byteindex(pattern); :local; end
            end
            puts locate(s)
            class String
              def byteindex(pattern); :new; end
            end
            puts locate(key), s, key
            """, """
            true
            2
            2
            wrapper
            2
            local
            wrapper
            new
            éa
            éa
            """ + "\n"),
        ("subclass", """
            class Text
              def to_str; raise "to_str"; end
              def byteindex(*args); super; end
            end
            puts $text.byteindex("\x00"), "a\xff\x00".b.byteindex($text), $text.class, $text.bytes.inspect
            """, """
            1
            1
            Text
            [255, 0]
            """ + "\n")
    ];
}
