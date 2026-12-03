using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeStringEachTests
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
        ("fast", """
            def trace_range(range)
              size = range.each.size
              puts size.nil?
              count = 0
              result = range.each do |value|
                puts value.bytes.join(','), value.encoding.name
                count = count + 1
                break :limit if count == 5
              end
              puts result.equal?(range), count
            end

            trace_range('X'..'Z')
            trace_range('Y'...'[')
            trace_range('x'..'x')
            trace_range('x'...'x')
            trace_range('z'..'a')
            trace_range('8'..'9')
            trace_range('8'..'11')
            trace_range('0098'.b...'000102')
            trace_range('0001'..'2')
            trace_range('009'..)
            trace_range('4611686018427387902'..'4611686018427387905')
            trace_range('4611686018427387903'...)
            trace_range('x'.force_encoding('US-ASCII')..'z'.b)

            first = 'a'
            last = 'c'
            range = (first..last)
            class String
              def succ
                raise 'fast string walk sent succ'
              end
            end
            range.each do |value|
              puts value, value.equal?(first), value.equal?(last)
              first.replace('y')
              last.clear
            end
            """, """
            true
            88
            UTF-8
            89
            UTF-8
            90
            UTF-8
            true
            3
            true
            89
            UTF-8
            90
            UTF-8
            true
            2
            true
            120
            UTF-8
            true
            1
            true
            true
            0
            true
            true
            0
            true
            56
            UTF-8
            57
            UTF-8
            true
            2
            true
            56
            US-ASCII
            57
            US-ASCII
            49,48
            US-ASCII
            49,49
            US-ASCII
            true
            4
            true
            48,48,57,56
            US-ASCII
            48,48,57,57
            US-ASCII
            48,49,48,48
            US-ASCII
            48,49,48,49
            US-ASCII
            true
            4
            true
            48,48,48,49
            US-ASCII
            48,48,48,50
            US-ASCII
            true
            2
            true
            48,48,57
            US-ASCII
            48,49,48
            US-ASCII
            48,49,49
            US-ASCII
            48,49,50
            US-ASCII
            48,49,51
            US-ASCII
            false
            5
            true
            52,54,49,49,54,56,54,48,49,56,52,50,55,51,56,55,57,48,50
            US-ASCII
            52,54,49,49,54,56,54,48,49,56,52,50,55,51,56,55,57,48,51
            US-ASCII
            52,54,49,49,54,56,54,48,49,56,52,50,55,51,56,55,57,48,52
            US-ASCII
            52,54,49,49,54,56,54,48,49,56,52,50,55,51,56,55,57,48,53
            US-ASCII
            true
            4
            true
            52,54,49,49,54,56,54,48,49,56,52,50,55,51,56,55,57,48,51
            US-ASCII
            52,54,49,49,54,56,54,48,49,56,52,50,55,51,56,55,57,48,52
            US-ASCII
            52,54,49,49,54,56,54,48,49,56,52,50,55,51,56,55,57,48,53
            US-ASCII
            52,54,49,49,54,56,54,48,49,56,52,50,55,51,56,55,57,48,54
            US-ASCII
            52,54,49,49,54,56,54,48,49,56,52,50,55,51,56,55,57,48,55
            US-ASCII
            false
            5
            true
            120
            US-ASCII
            121
            US-ASCII
            122
            US-ASCII
            true
            3
            a
            false
            false
            b
            false
            false
            c
            false
            false
            """ + "\n"),
        ("bytes", """
            def show_value(value)
              puts value.bytes.join(','), value.encoding.name, value.ascii_only?, value.valid_encoding?
            end

            def walk(range)
              result = range.each { |value| show_value(value) }
              puts result.equal?(range)
            end

            walk('ay99'..'az01')
            walk('zz'..'zz')
            walk('aa'...'aa')
            walk('aa'..'a')
            walk(''..'')
            walk(''..'d')
            walk('Ρ'..'Υ')
            walk('é'...'ë')
            walk('８'..'９')
            walk("\xFD".b.."\xFF".b)
            walk("\xFE".."\xFF")
            walk("\xFE".force_encoding('US-ASCII').."\xFF".force_encoding('US-ASCII'))
            begin
              walk('é'.b..'é')
            rescue Encoding::CompatibilityError => error
              puts error.class, error.message
            end

            high = 'a'.tr('^x', 'é')
            puts high.ascii_only?
            walk('a'..high)
            result = (high..'a').each do |value|
              show_value(value)
              break :ended
            end
            puts result

            ['99-zz', 'zz-99', 'zz99zz99', '99zz99zz', '<<koala>>', '***', '９９', 'Ρ', 'ͅ', '𞤢',
             "\x7F", "\x7F".b, "\xFF\xFF".b, "\xF4\x8F\xBF\xBF", "\xFE", '', "\x80a", "a\x80"].each do |value|
              value.ascii_only?
              show_value(value.succ)
            end
            """, """
            97,121,57,57
            UTF-8
            true
            true
            97,122,48,48
            UTF-8
            true
            true
            97,122,48,49
            UTF-8
            true
            true
            true
            122,122
            UTF-8
            true
            true
            true
            true
            true
            true

            UTF-8
            true
            true
            true
            206,161
            UTF-8
            false
            true
            206,163
            UTF-8
            false
            true
            206,164
            UTF-8
            false
            true
            206,165
            UTF-8
            false
            true
            true
            195,169
            UTF-8
            false
            true
            195,170
            UTF-8
            false
            true
            true
            239,188,152
            UTF-8
            false
            true
            239,188,153
            UTF-8
            false
            true
            true
            253
            ASCII-8BIT
            false
            true
            254
            ASCII-8BIT
            false
            true
            255
            ASCII-8BIT
            false
            true
            true
            254
            UTF-8
            false
            false
            true
            254
            US-ASCII
            false
            false
            true
            Encoding::CompatibilityError
            incompatible character encodings: ASCII-8BIT and UTF-8
            true
            true
            233
            UTF-8
            false
            false
            ended
            57,57,45,97,97,97
            UTF-8
            true
            true
            122,122,45,49,48,48
            UTF-8
            true
            true
            97,97,97,48,48,97,97,48,48
            UTF-8
            true
            true
            49,48,48,97,97,48,48,97,97
            UTF-8
            true
            true
            60,60,107,111,97,108,98,62,62
            UTF-8
            true
            true
            42,42,43
            UTF-8
            true
            true
            239,188,145,239,188,144,239,188,144
            UTF-8
            false
            true
            206,163
            UTF-8
            false
            true
            205,134
            UTF-8
            false
            true
            240,158,164,163
            UTF-8
            false
            true
            1,0
            UTF-8
            true
            true
            128
            ASCII-8BIT
            true
            true
            1,0,0
            ASCII-8BIT
            true
            true
            1,240,144,128,128
            UTF-8
            false
            true
            1,254
            UTF-8
            false
            false

            UTF-8
            true
            true
            128,98
            UTF-8
            false
            false
            98,128
            UTF-8
            false
            false
            """ + "\n"),
        ("live", """
            module WalkTrace
              def succ
                puts :current_succ, self
                super
              end
              private :succ
            end
            class String
              prepend WalkTrace
            end

            $start = 'aa'
            finish = 'ad'
            class << $start
              def <=>(other)
                puts :construct, other
                false
              end
              private :<=>
              def succ
                raise 'start singleton succ ran'
              end
            end
            class << finish
              def succ
                puts :end_succ, self
                $start.replace('ab')
                super
              end
              private :succ
            end
            range = ($start..finish)
            result = range.each do |value|
              puts :yield, value, value.equal?($start), value.equal?(finish)
              if value == 'ab'
                finish.replace('ac')
                value.replace('other')
              end
            end
            puts result.equal?(range), $start, finish

            first = 'da'
            last = 'dd'
            range = (first...last)
            last = range.end
            result = range.each do |value|
              puts :exclusive_yield, value
              last.replace('db')
            end
            puts result.equal?(range)

            result = ('zz'..).each do |value|
              puts :endless_yield, value
              break :endless_exit if value == 'aab'
            end
            puts result
            """, """
            construct
            ad
            end_succ
            ad
            current_succ
            ad
            current_succ
            ab
            yield
            ab
            false
            false
            yield
            ac
            false
            false
            true
            ab
            ac
            current_succ
            dd
            current_succ
            da
            exclusive_yield
            da
            true
            current_succ
            zz
            endless_yield
            zz
            current_succ
            aaa
            endless_yield
            aaa
            current_succ
            aab
            endless_yield
            aab
            endless_exit
            """ + "\n"),
        ("coercion", """
            class RangeLeftDuck
              def <=>(other)
                puts :construct_duck
                0
              end
              def to_str
                puts :start_to_str
                $duck_start
              end
              private :to_str
            end

            class RangeRightDuck
              def to_str
                puts :end_to_str
                $duck_start.replace('ba')
                'bc'
              end
              private :to_str
            end

            class NilRightDuck
              def to_str
                puts :nil_to_str
                nil
              end
            end

            $duck_start = 'aa'
            range = (RangeLeftDuck.new..RangeRightDuck.new)
            puts range.each.size.nil?
            range.each { |item| puts :coerced, item }

            begin
              (RangeLeftDuck.new..Object.new).each { |item| puts :unexpected, item }
            rescue TypeError => error
              puts error.class, error.message
            end

            begin
              (RangeLeftDuck.new..NilRightDuck.new).each { |item| puts :unexpected, item }
            rescue TypeError => error
              puts error.class, error.message
            end

            class NextRangeDuck
              def to_str
                puts :next_to_str
                $next_value
              end
              private :to_str
            end

            class String
              def succ
                puts :succ, self
                if self == 'aa'
                  NextRangeDuck.new
                else
                  'ac'
                end
              end
              private :succ
            end

            $next_value = 'unused'
            range = ('aa'..'ab')
            range.each do |item|
              puts :yield, item
              $next_value.replace('ab')
            end
            result = range.each do |item|
              puts :break_yield, item
              break :before_conversion
            end
            puts result

            $next_value = nil
            begin
              range.each { |item| puts :yield, item }
            rescue TypeError => error
              puts error.class, error.message
            end
            """, """
            construct_duck
            true
            start_to_str
            end_to_str
            coerced
            ba
            coerced
            bb
            coerced
            bc
            construct_duck
            start_to_str
            TypeError
            no implicit conversion of Object into String
            construct_duck
            start_to_str
            nil_to_str
            TypeError
            can't convert NilRightDuck to String (NilRightDuck#to_str gives NilClass)
            succ
            ab
            succ
            aa
            yield
            aa
            next_to_str
            yield
            ab
            succ
            ab
            succ
            aa
            break_yield
            aa
            before_conversion
            succ
            ab
            succ
            aa
            yield
            aa
            next_to_str
            TypeError
            can't convert NextRangeDuck to String (NextRangeDuck#to_str gives NilClass)
            """ + "\n"),
        ("symbols", """
            module SymbolWalkTrace
              def succ
                puts :name_succ, self
                super
              end
              private :succ
            end
            class String
              prepend SymbolWalkTrace
            end

            range = (:aa..:ac)
            enumerator = range.each
            puts enumerator.size.nil?
            enumerator.each { |item| puts item.class, item, item.equal?(:ab) }
            (:aa...:ac).each { |item| puts :exclusive, item }
            (:é..:ë).each { |item| puts :utf8, item, item.equal?(:ê) }
            (:x..:z).each { |item| puts :byte, item }

            result = (:z..).each do |item|
              puts :open, item
              break :exit if item.equal?(:ab)
            end
            puts result

            result = (:'009'..).each do |item|
              puts :digit, item, item.equal?(:'010')
              break :digits_done if item.equal?(:'010')
            end
            puts result
            """, """
            true
            name_succ
            ac
            name_succ
            aa
            Symbol
            aa
            false
            name_succ
            ab
            Symbol
            ab
            true
            Symbol
            ac
            false
            name_succ
            ac
            name_succ
            aa
            exclusive
            aa
            name_succ
            ab
            exclusive
            ab
            name_succ
            ë
            name_succ
            é
            utf8
            é
            false
            name_succ
            ê
            utf8
            ê
            true
            utf8
            ë
            false
            byte
            x
            byte
            y
            byte
            z
            name_succ
            z
            open
            z
            name_succ
            aa
            open
            aa
            name_succ
            ab
            open
            ab
            exit
            digit
            009
            false
            digit
            010
            true
            digits_done
            """ + "\n"),
        ("decimal", """
            class RangeDecimalProxy
              def <=(last)
                puts :proxy_bound, last
                nil
              end
              private :<=
              def to_int
                puts :proxy_format
                -7
              end
              private :to_int
            end
            class Integer
              def <=(last)
                puts :inclusive_bound, self, last
                nil
              end
              private :<=
              def <(last)
                puts :exclusive_bound, self, last
                false
              end
              private :<
              def succ
                puts :numeric_succ, self
                RangeDecimalProxy.new
              end
              private :succ
            end

            count = 0
            range = ('4611686018427387904'..'4611686018427387907')
            result = range.each do |item|
              puts :yield, item, item.encoding.name
              count = count + 1
              break :done if count == 2
            end
            puts result
            ('4611686018427387904'...'4611686018427387907').each { |item| puts :unexpected, item }
            ('009'..'011').each { |item| puts :small_decimal, item }
            """, """
            inclusive_bound
            4611686018427387904
            4611686018427387907
            yield
            4611686018427387904
            US-ASCII
            numeric_succ
            4611686018427387904
            proxy_bound
            4611686018427387907
            proxy_format
            yield
            -0000000000000000007
            US-ASCII
            done
            exclusive_bound
            4611686018427387904
            4611686018427387907
            small_decimal
            009
            small_decimal
            010
            small_decimal
            011
            """ + "\n"),
    ];
}
