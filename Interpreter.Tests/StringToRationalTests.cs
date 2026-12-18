using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringToRationalTests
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
        ("bytes", """
            ["\xFF7", "37\xFF/0", "7\0/0".b, "\u00A05", "１.5", "2.5\xFF".force_encoding("US-ASCII")].each do |s|
              s.freeze
              r = s.to_r { raise "yielded" }
              puts [r, r.class, r.frozen?, r.equal?(s.to_r), s.bytes, s.encoding.name].inspect
            end
            s = "21"
            s << "/4"
            s.chomp!("/4")
            puts s.to_r.inspect
            """, """
            [(0/1), Rational, true, false, [255, 55], "UTF-8"]
            [(37/1), Rational, true, false, [51, 55, 255, 47, 48], "UTF-8"]
            [(7/1), Rational, true, false, [55, 0, 47, 48], "ASCII-8BIT"]
            [(0/1), Rational, true, false, [194, 160, 53], "UTF-8"]
            [(0/1), Rational, true, false, [239, 188, 145, 46, 53], "UTF-8"]
            [(5/2), Rational, true, false, [50, 46, 53, 255], "US-ASCII"]
            (21/1)
            """ + "\n"),
        ("dispatch", """
            module Kernel
              def Rational(x)
                raise
              end
              private :Rational
            end
            def read(s)
              s.to_r
            end
            s = ".125"
            class << s
              def to_f
                raise
              end
              def bytes
                raise
              end
              def to_r
                puts :singleton
                super
              end
            end
            puts read(s).inspect
            puts read("3.4").inspect
            class String
              def to_r
                :changed
              end
            end
            puts read("3.4")
            """, """
            singleton
            (1/8)
            (17/5)
            changed
            """ + "\n"),
        ("errors", """
            class ZeroDivisionError
              def initialize(msg)
                puts yield
                super(msg)
              end
            end
            begin
              "1/0".to_r(2)
            rescue => e
              puts e.class, e.message, e.message.encoding.name
            end
            ["1/.", "0/00", "1/0.0tail", "1e999999999999999999999/0"].each do |s|
              begin
                s.to_r { :division }
              rescue => e
                puts e.class, e.message, e.message.encoding.name
              end
            end
            """, """
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            division
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            division
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            division
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            division
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            """ + "\n"),
        ("powers", """
            module Warning
              class << self
                def warn(msg)
                  puts msg.include?("in a**b, b may be too big")
                end
              end
            end
            class FloatDomainError
              def initialize(msg)
                puts yield
                super(msg)
              end
            end
            ["1e9942067", "-0e4611686018427387904", "2e4611686018427387905", "3e999999999999999999999/2e999999999999999999998"].each do |s|
              begin
                puts s.to_r { :overflow }.inspect
              rescue => e
                puts e.class, e.message, e.message.encoding.name
              end
            end
            ["-1e-9942067", "1e-4611686018427387904"].each do |s|
              x = s.to_r
              puts x.class, (1.0 / x).infinite?
            end
            """, """
            true
            overflow
            FloatDomainError
            Infinity
            ASCII-8BIT
            true
            overflow
            FloatDomainError
            Infinity
            ASCII-8BIT
            overflow
            FloatDomainError
            Infinity
            ASCII-8BIT
            (15/1)
            true
            Float
            -1
            Float
            1
            """ + "\n"),
        ("prefix", """
            ["", "words 2", "\t\v\f\r\n -1_2.3_4e+2/5_0", ".52tail",
             "1/2.5e-2", "6E-1/.3", "0x12", "1_2__3", "0_.5", "2.0_e2/2",
             "2.00_/4", "2.3_/4", "1.", "1./2", "1e", "1e+/2", "1e-/",
             "9/", "9/-3", "9/ 3", "9/3/2", "9 /3", "8/2e++3",
             "123456789012345678901.01234567890123456789", "10e1_2/2e1_3"].each do |s|
              puts s.to_r.inspect
            end
            """, """
            (0/1)
            (0/1)
            (-617/25)
            (13/25)
            (40/1)
            (2/1)
            (0/1)
            (12/1)
            (1/2)
            (100/1)
            (1/2)
            (23/10)
            (1/1)
            (1/2)
            (1/1)
            (1/2)
            (1/1)
            (9/1)
            (9/1)
            (9/1)
            (3/1)
            (9/1)
            (4/1)
            (12345678901234567890101234567890123456789/100000000000000000000)
            (1/2)
            """ + "\n")
    ];
}
