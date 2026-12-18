using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerFloatExponentTests
{
    public static IEnumerable<object[]> PowerCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(PowerCases))]
    public void MatchesPowerContract(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits);
        Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("dispatch", """
            class Integer
              def to_f; raise; end
            end
            class Float
              def coerce(x); raise; end
              def **(x); raise; end
            end
            puts 4.**(0.5) { raise }
            begin
              4.**(0.5, 1) { raise }
            rescue ArgumentError => e
              puts e.message
            end
            class Integer
              def **(x); :override; end
            end
            puts (4 ** 0.5), 4.pow(0.5) { raise }
            begin
              4.pow(0.5, 2)
            rescue TypeError => e
              puts e.message, e.message.encoding.name
            end
            """, """
            2.0
            wrong number of arguments (given 2, expected 1)
            override
            2.0
            Integer#pow() 2nd argument not allowed unless a 1st argument is integer
            ASCII-8BIT
            """ + "\n"),
        ("real", """
            nan = Float::NAN
            inf = Float::INFINITY
            puts [0 ** -0.0, 0.pow(-0.5), 0 ** nan, 1.pow(nan), (3 ** nan).nan?].inspect
            puts [0 ** inf, 0.pow(-inf), (-1) ** inf, (-2).pow(-inf)].inspect
            puts [9 ** 0.5, 16.pow(-0.25), (-2) ** -3.0, (-2).pow(4.0)].inspect
            puts [2 ** -1022.0 == Float::MIN, (-10) ** -401.0, (-10).pow(401.0)].inspect
            """, """
            [1.0, Infinity, 0.0, 1.0, true]
            [0.0, Infinity, 1.0, 0.0]
            [3.0, 0.5, -0.125, 16.0]
            [true, -0.0, -Infinity]
            """ + "\n"),
        ("wide", """
            n = 2 ** 62
            puts [(n + 512).pow(1.0) == n, (n + 513) ** 1.0 == n + 1024].inspect
            big = 2 ** 70
            puts [big ** 0.5 == 2 ** 35, (-big).pow(3.0) == -(2 ** 210)].inspect
            puts [(-big) ** 2.0 == 2 ** 140, (-big) ** -17.0, (-big).pow(17.0)].inspect
            huge = 2 ** 1100
            puts [huge.pow(-0.5), huge ** -0.0, (-huge).pow(-1.0), (-huge) ** 1.0].inspect
            """, """
            [true, true]
            [true, true]
            [true, -0.0, -Infinity]
            [0.0, 1.0, -0.0, -Infinity]
            """ + "\n"),
        // CRuby returns Complex here. DotRuby follows its Float#** domain boundary.
        ("complex result boundary", """
            [-2, -(2 ** 70)].each do |base|
              begin
                puts base ** 0.5
              rescue Math::DomainError => e
                puts e.message
              end
              begin
                puts base.pow(Float::NAN)
              rescue Math::DomainError => e
                puts e.message
              end
            end
            """, """
            Integer#** requires a Complex result
            Integer#** requires a Complex result
            Integer#** requires a Complex result
            Integer#** requires a Complex result
            """ + "\n")
    ];
}
