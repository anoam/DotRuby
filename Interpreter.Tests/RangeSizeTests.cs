using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeSizeTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var optimizeExits in new[] { false, true })
        foreach (var (name, source, expected) in Fixtures)
            yield return [name, source, expected, json, optimize, optimizeExits];
    }

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = optimizeExits });
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.True(expected == output.ToString(), $"Unexpected output for {name}:\n{output}");
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("bounds", """
            def report_size(range)
              begin
                size = range.size
                puts size.nil? ? :nil_size : size
              rescue NoMethodError => error
                puts error.class
              end
            end

            report_size(1..4)
            report_size(1...4)
            report_size(3..3)
            report_size(3...3)
            report_size(5..-1)
            report_size(-4611686018427387904..4611686018427387903)
            report_size(-4611686018427387904...4611686018427387903)
            report_size(4611686018427387903..4611686018427387904)
            report_size(4611686018427387904...4611686018427387906)
            report_size(4611686018427387906..4611686018427387904)
            report_size(-100000000000000000000..100000000000000000000)
            report_size(1..)
            report_size(...0.5)
            report_size(0.5...)
            report_size(..-2)
            report_size(nil..nil)
            report_size('a'..'z')
            report_size('z'..)
            report_size(...'z')
            report_size(:a..:z)

            range = (1..4)
            class Range
              def begin
                raise 'size read begin'
              end
              def end
                raise 'size read end'
              end
              def exclude_end?
                raise 'size read exclude_end?'
              end
            end
            begin
              puts(range.size(**{}) { raise 'size invoked block' })
              range.size(extra: true)
            rescue ArgumentError => error
              puts error.class, error.message
            rescue NoMethodError => error
              puts error.class
            end
            begin
              range.size(1)
            rescue ArgumentError => error
              puts error.class, error.message
            rescue NoMethodError => error
              puts error.class
            end
            """, """
            4
            3
            1
            0
            0
            9223372036854775808
            9223372036854775807
            2
            2
            0
            200000000000000000001
            Infinity
            Infinity
            Infinity
            Infinity
            nil_size
            nil_size
            nil_size
            nil_size
            nil_size
            4
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            """ + "\n"),
        ("floating", """
            def report_float_size(range)
              begin
                value = range.size
                puts value.class, value
              rescue FloatDomainError => error
                puts error.class, error.message
              rescue NoMethodError => error
                puts error.class
              end
            end

            report_float_size(1.0..16.0)
            report_float_size(1.0...16.0)
            report_float_size(1.1..15.9)
            report_float_size(1.5...2.0)
            report_float_size(1.5..1.5)
            report_float_size(1.5...1.5)
            report_float_size(2.0..1.9)
            report_float_size(0.1..4.1)
            report_float_size(0.1...4.1)
            report_float_size(0.1..1.0999999999999999)
            report_float_size(1e20...2e20)
            report_float_size(1.0..4)
            report_float_size(1...4.0)
            infinity = 1.0 / 0.0
            report_float_size(0..infinity)
            report_float_size(-infinity...0)
            report_float_size(infinity..0)
            report_float_size(0...-infinity)
            report_float_size(-infinity..infinity)
            report_float_size(infinity...infinity)
            report_float_size(-infinity..-infinity)
            """, """
            Integer
            16
            Integer
            15
            Integer
            15
            Integer
            1
            Integer
            1
            Integer
            0
            Integer
            0
            Integer
            5
            Integer
            4
            Integer
            2
            Integer
            100000000000000000000
            Integer
            4
            Integer
            3
            Float
            Infinity
            Float
            Infinity
            Integer
            0
            Integer
            0
            Float
            Infinity
            FloatDomainError
            NaN
            FloatDomainError
            NaN
            """ + "\n"),
        ("float_conversion", """
            class RangeSizeFloatEnd < Numeric
              def initialize(value)
                @value = value
              end
              def <=>(other)
                0
              end
              def to_f
                puts 'private to_f', @value
                @value
              end
              private :to_f
              def coerce(other)
                puts 'construct coerce'
                [other, 2.0]
              end
            end

            def float_conversion_size(range)
              begin
                puts range.size
              rescue FloatDomainError => error
                puts error.class, error.message
              rescue TypeError => error
                puts error.class, error.message
              rescue NoMethodError => error
                puts error.class
              end
            end

            float_conversion_size(RangeSizeFloatEnd.new(1.25)..4.25)
            float_conversion_size(1.25...RangeSizeFloatEnd.new(4.25))
            float_conversion_size(RangeSizeFloatEnd.new(1)..4.25)
            float_conversion_size(RangeSizeFloatEnd.new(0.0 / 0.0)..4.25)
            class RangeSizeMissingFloat < Numeric
              def <=>(other)
                0
              end
            end
            float_conversion_size(RangeSizeMissingFloat.new..2.0)
            """, """
            private to_f
            1.25
            4
            construct coerce
            private to_f
            4.25
            3
            private to_f
            1
            TypeError
            can't convert RangeSizeFloatEnd to Float (RangeSizeFloatEnd#to_f gives Integer)
            private to_f
            NaN
            FloatDomainError
            NaN
            TypeError
            can't convert RangeSizeMissingFloat into Float
            """ + "\n"),
        ("protocol", """
            class RangeSizeQuotient
              def *(other)
                puts 'quotient *', other
                :scaled
              end
              private :*
              def +(other)
                puts 'quotient +', other
                :incremented
              end
              private :+
              def to_s
                'quotient'
              end
            end

            class RangeSizeSpan
              def div(other)
                puts 'span div', other
                RangeSizeQuotient.new
              end
              private :div
            end

            class RangeSizeNumber < Numeric
              def initialize(name, greater)
                @name = name
                @greater = greater
              end
              def <=>(other)
                puts 'construct compare', @name
                0
              end
              def >(other)
                puts 'endpoint >', @name
                @greater
              end
              private :>
              def -(other)
                puts 'endpoint -', @name
                RangeSizeSpan.new
              end
              private :-
              def +(other)
                puts 'endpoint +', @name, other
                :advanced
              end
              private :+
            end

            def report_protocol_size(range)
              puts range.size
            rescue NoMethodError => error
              puts error.class
            end

            first = RangeSizeNumber.new(:first, false)
            low = RangeSizeNumber.new(:low, false)
            high = RangeSizeNumber.new(:high, :truthy)
            report_protocol_size(first..high)
            report_protocol_size(first...high)
            report_protocol_size(first...low)
            report_protocol_size(high..low)
            report_protocol_size(first..)
            report_protocol_size(..high)
            """, """
            construct compare
            first
            endpoint >
            first
            endpoint -
            high
            span div
            1
            quotient +
            1
            incremented
            construct compare
            first
            endpoint >
            first
            endpoint -
            high
            span div
            1
            quotient *
            1
            endpoint +
            first
            scaled
            endpoint >
            high
            quotient +
            1
            incremented
            construct compare
            first
            endpoint >
            first
            endpoint -
            low
            span div
            1
            quotient *
            1
            endpoint +
            first
            scaled
            endpoint >
            low
            quotient
            construct compare
            high
            endpoint >
            high
            0
            Infinity
            Infinity
            """ + "\n"),
        ("default_div", """
            class RangeSizeDivisorResult
              def floor
                puts 'private floor'
                4
              end
              private :floor
            end

            class RangeSizeDifference < Numeric
              def /(unit)
                puts 'private /', unit
                RangeSizeDivisorResult.new
              end
              private :/
            end

            class RangeSizeQuotientRange < Numeric
              def <=>(other)
                0
              end
              def >(other)
                false
              end
              def -(other)
                RangeSizeDifference.new
              end
            end

            first = RangeSizeQuotientRange.new
            last = RangeSizeQuotientRange.new
            begin
              puts (first..last).size
            rescue NoMethodError => error
              puts error.class
            end
            """, """
            private /
            1
            private floor
            5
            """ + "\n"),
        ("dispatch", """
            low = 4611686018427387904
            high = 4611686018427387908
            small = (1..4)
            floating = (1.0..4.0)
            inclusive = (low..high)
            exclusive = (low...high)

            class Numeric
              def div(other)
                raise 'Numeric div replaced native Integer div'
              end
              def *(other)
                raise 'Numeric multiply replaced native Integer multiply'
              end
            end
            def report_dispatch_size(range)
              puts range.size
            rescue NoMethodError => error
              puts error.class
            end
            report_dispatch_size(inclusive)
            report_dispatch_size(exclusive)

            class Integer
              def coerce(other)
                puts 'coerce unit', other
                [other, 0]
              end
              private :coerce
              def >(other)
                puts 'Integer >'
                false
              end
              private :>
              def -(other)
                puts 'Integer -'
                4
              end
              private :-
              def div(other)
                puts 'Integer div', other
                2
              end
              private :div
              def *(other)
                puts 'Integer *', other
                3
              end
              private :*
              def +(other)
                puts 'Integer +', other
                7
              end
              private :+
            end
            report_dispatch_size(small)
            report_dispatch_size(floating)
            report_dispatch_size(inclusive)
            report_dispatch_size(exclusive)

            class Integer
              def coerce(other)
                [0, other]
              end
              def <(other)
                puts 'Integer <'
                true
              end
              private :<
            end
            report_dispatch_size(inclusive)
            class Integer
              def coerce(other)
                nil
              end
            end
            begin
              report_dispatch_size(inclusive)
            rescue ArgumentError => error
              puts error.class, error.message
            end
            """, """
            5
            4
            4
            4
            coerce unit
            1
            Integer >
            Integer -
            Integer div
            1
            Integer +
            1
            7
            coerce unit
            1
            Integer >
            Integer -
            Integer div
            1
            Integer *
            1
            Integer +
            3
            Integer >
            2
            Integer <
            0
            ArgumentError
            comparison of Integer with 0 failed
            """ + "\n"),
        ("mixed_subtraction", """
            class RangeSizeMixed < Numeric
              def initialize(as_integer)
                @as_integer = as_integer
              end
              def <=>(other)
                0
              end
              def >(other)
                puts 'start >'
                false
              end
              def coerce(other)
                puts 'start coerce', other
                if @as_integer
                  [other, 2]
                else
                  [6.25, 2.5]
                end
              end
              private :coerce
            end

            integer_start = RangeSizeMixed.new(true)
            float_start = RangeSizeMixed.new(false)
            def mixed_size(range)
              puts range.size
            rescue NoMethodError => error
              puts error.class
            end
            mixed_size(integer_start..6)
            mixed_size(integer_start..4611686018427387906)
            mixed_size(float_start..6)
            class Integer
              def -(other)
                puts 'replacement -'
                7
              end
              private :-
            end
            mixed_size(integer_start..6)
            """, """
            start >
            start coerce
            6
            5
            start >
            start coerce
            4611686018427387906
            4611686018427387905
            start >
            start coerce
            6
            4
            start >
            replacement -
            8
            """ + "\n"),
    ];
}
