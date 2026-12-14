using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringByteRindexTests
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
            s = "éあaé\x00a"
            puts [s.rindex("a"), s.byterindex("a"), s.byterindex("a", 5), s.byterindex("é", -4), s.byterindex("\x00")].inspect
            puts [s.byterindex(""), s.byterindex("", 12), s.byterindex("", -10), s.byterindex("", -11), "".byterindex("")].inspect
            puts ["aaaa".byterindex("aa"), "aaaa".byterindex("aa", 1), "ababa".byterindex("aba", 1), "ab".byterindex("aba")].inspect
            puts ["éé".byterindex("é", 0), "ああ".byterindex("ああ", 3), "ああ".byterindex("あ", 2 ** 63 - 1)].inspect
            puts ["aba".byterindex("a", 1.8), "aba".byterindex("a", -1.8), "aba".byterindex("", -(2 ** 63))].inspect
            puts ["a\xffa".byterindex("a"), "\xff".byterindex("\xff"), "É".b.byterindex("\x89".b)].inspect
            puts ["abc".force_encoding("US-ASCII").byterindex("é"), "été".byterindex("t".force_encoding("US-ASCII"))].inspect
            """, """
            [5, 9, 5, 6, 8]
            [10, 10, 0, nil, 0]
            [2, 1, 0, nil]
            [0, 0, 3]
            [0, 2, nil]
            [2, nil, 1]
            [nil, 2]
            """ + "\n"),
        ("boundaries", """
            def probe(text, word, offset)
              puts text.byterindex(word, offset).inspect
            rescue => e
              puts [e.class, e.message, e.message.encoding.name].inspect
            end
            probe("あ", nil, -1)
            probe("é", "", 1)
            probe("a\x80", "", 1)
            probe("\xe1\x80", "", 1)
            probe("\x80", "", 0)
            probe("\x80", "", 1)
            probe("a\x80".b, "\x80".b, 1)
            probe("a\x80".force_encoding("US-ASCII"), "", 1)
            probe("é", "é".b, 100)
            probe("\x80".b, "\xc3", 0)
            probe("\x80".b, "é", -2)
            """, """
            [IndexError, "offset 2 does not land on character boundary", "ASCII-8BIT"]
            [IndexError, "offset 1 does not land on character boundary", "ASCII-8BIT"]
            [IndexError, "offset 1 does not land on character boundary", "ASCII-8BIT"]
            [IndexError, "offset 1 does not land on character boundary", "ASCII-8BIT"]
            0
            1
            1
            1
            [Encoding::CompatibilityError, "incompatible character encodings: UTF-8 and ASCII-8BIT", "ASCII-8BIT"]
            [Encoding::CompatibilityError, "incompatible character encodings: ASCII-8BIT and UTF-8", "ASCII-8BIT"]
            nil
            """ + "\n"),
        ("cache", """
            seed = "\x7f".b
            puts seed.ascii_only?
            pattern = seed.succ
            puts [pattern.bytes, pattern.ascii_only?].inspect
            ["a\x80", "\x80", "\x80\x80", "\x80a\x80", "À", "À\x80", "À".b].each do |s|
              puts [s.byteindex(pattern), s.byterindex(pattern), s.byterindex(pattern, 0)].inspect
            end
            ["x", "x".b, ""].each do |word|
              s = "\x7e".b.succ!
              puts [s.byterindex(word, 100), s.succ.ascii_only?].inspect
            end
            """, """
            true
            [[128], true]
            [1, nil, nil]
            [0, 0, 0]
            [0, nil, 0]
            [0, 0, 0]
            [nil, nil, nil]
            [2, nil, nil]
            [1, 1, nil]
            [nil, true]
            [nil, false]
            [1, false]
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
            puts $s.byterindex(Pattern.new("baé", "a"), Offset.new), $s
            puts $s.byterindex(Pattern.new("x", ""), 4).inspect
            puts $s.byterindex(Pattern.new("xxa", "a"), 100).inspect
            puts $s.byterindex(Pattern.new("é", ""), 1)
            puts $s.byterindex(Pattern.new("x", ""), -3).inspect
            begin
              $s.byterindex(Pattern.new("x", ""), 1)
            rescue IndexError => e
              puts e.message, $s
            end
            puts $s.byterindex(Pattern.new("", "")).inspect, $s.bytesize
            """, """
            offset
            pattern
            1
            baé
            pattern
            1
            pattern
            nil
            pattern
            1
            nil
            offset 1 does not land on character boundary
            é
            pattern
            0
            0
            """ + "\n"),
        ("protocols", """
            class Install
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
            class Deny
              def respond_to?(name, priv = false); false; end
              def to_int; raise "called to_int"; end
              def to_str; raise "called to_str"; end
            end
            class Bad
              def to_int; "1"; end
              def to_str; nil; end
            end
            def invoke(*args)
              puts "aba".byterindex(*args) { raise "unused" }
            rescue => e
              puts [e.class, e.message].inspect
            end
            invoke(Install.new, Install.new)
            invoke(Deny.new)
            invoke("a", Deny.new)
            invoke(Bad.new)
            invoke("a", Bad.new)
            invoke("a", nil)
            invoke("a", Float::NAN)
            invoke("a", 2 ** 63)
            invoke("a", -(2 ** 63) - 1)
            invoke("a", **{})
            invoke(flag: true)
            class Fail
              def to_str; raise $raised; end
            end
            $raised = TypeError.new("raised")
            begin
              "abc".byterindex(Fail.new)
            rescue TypeError => e
              puts e.equal?($raised), e.message
            end
            """, """
            [:to_int, true]
            [:to_str, true]
            0
            [TypeError, "no implicit conversion of Deny into String"]
            [TypeError, "no implicit conversion of Deny into Integer"]
            [TypeError, "can't convert Bad to String (Bad#to_str gives NilClass)"]
            [TypeError, "can't convert Bad to Integer (Bad#to_int gives String)"]
            [TypeError, "no implicit conversion from nil to integer"]
            [RangeError, "float NaN out of range of integer"]
            [RangeError, "bignum too big to convert into `long'"]
            [RangeError, "bignum too big to convert into `long'"]
            2
            [TypeError, "no implicit conversion of Hash into String"]
            true
            raised
            """ + "\n"),
        ("binding", """
            module Trace
              def initialize(text)
                puts [text, text.encoding.name, yield].inspect
                super("bound")
              end
            end
            [ArgumentError, TypeError, RangeError, IndexError, Encoding::CompatibilityError].each do |type|
              type.prepend(Trace)
            end
            def invoke(*args)
              "é".byterindex(*args) { :callee }
            rescue => e
              puts [e.class, e.message].inspect
            end
            invoke() { :outer }
            invoke("", 1, 2) { :outer }
            invoke("", 1) { :outer }
            invoke(nil, 100) { :outer }
            invoke("", Float::INFINITY) { :outer }
            invoke("é".b) { :outer }
            """, """
            ["wrong number of arguments (given 0, expected 1..2)", "ASCII-8BIT", :callee]
            [ArgumentError, "bound"]
            ["wrong number of arguments (given 3, expected 1..2)", "ASCII-8BIT", :callee]
            [ArgumentError, "bound"]
            ["offset 1 does not land on character boundary", "ASCII-8BIT", :callee]
            [IndexError, "bound"]
            ["no implicit conversion of nil into String", "ASCII-8BIT", :callee]
            [TypeError, "bound"]
            ["float Inf out of range of integer", "ASCII-8BIT", :callee]
            [RangeError, "bound"]
            ["incompatible character encodings: UTF-8 and ASCII-8BIT", "ASCII-8BIT", :callee]
            [Encoding::CompatibilityError, "bound"]
            """ + "\n"),
        ("lookup", """
            def locate(s)
              s.byterindex("a") { raise "unused" }
            end
            s = "aéa"
            key = {s => 1}.keys[0]
            class String
              def rindex(*args); raise "rindex"; end
              def byteindex(*args); raise "byteindex"; end
              def bytesize; raise "bytesize"; end
              def to_str; raise "to_str"; end
            end
            puts s.respond_to?(:byterindex), locate(s), locate(key)
            module Wrapped
              def byterindex(pattern)
                puts :wrapper
                super
              end
            end
            class String
              prepend Wrapped
            end
            puts locate(s)
            class << s
              def byterindex(pattern); :local; end
            end
            puts locate(s)
            class String
              def byterindex(pattern); :new; end
            end
            puts locate(key), s, key
            """, """
            true
            3
            3
            wrapper
            3
            local
            wrapper
            new
            aéa
            aéa
            """ + "\n"),
        ("subclass", """
            class Text
              def to_str; raise "to_str"; end
              def byterindex(*args); super; end
            end
            puts $text.byterindex("\x00"), "\xff\x00a\xff\x00".b.byterindex($text), $text.class, $text.bytes.inspect
            """, """
            1
            3
            Text
            [255, 0]
            """ + "\n")
    ];
}
