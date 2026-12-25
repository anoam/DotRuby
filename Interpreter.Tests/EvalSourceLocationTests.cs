using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EvalSourceLocationTests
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
    public void PreparedFileRetainsItsDisplayNameAndRelativeBase(bool json)
    {
        var directory = Directory.CreateTempSubdirectory("dotruby-eval-location");
        try
        {
            var path = Path.Combine(directory.FullName, "source.rb");
            File.WriteAllText(path, """
                puts __FILE__
                puts __LINE__
                puts require_relative('neighbor')
                puts $neighbor_value
                """);
            File.WriteAllText(Path.Combine(directory.FullName, "neighbor.rb"), "$neighbor_value = 123");

            using var output = new StringWriter { NewLine = "\n" };
            var runtime = new RubyInterpreter(output);
            using var script = json ? runtime.PrepareFileJson(path) : runtime.PrepareFile(path);
            script.Execute();

            Assert.Equal($"{path}\n2\ntrue\n123\n", output.ToString());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("argument-order", """
            class EvalNameHook
              def to_str
                puts :name_first
                "eval-input.rb"
              end
              private :to_str
            end
            class EvalLineHook
              def to_int
                puts :line_second
                -2
              end
              private :to_int
            end
            puts eval("[__FILE__,\n__LINE__]", nil, EvalNameHook.new, EvalLineHook.new).inspect
            begin
              eval("2", Object.new, EvalNameHook.new, EvalLineHook.new)
            rescue TypeError => error
              puts error.class
            end
            begin
              eval("(", nil, 'eval-error.rb', 25)
            rescue SyntaxError => error
              puts [error.class, error.message.include?("eval-error.rb:25")].inspect
            end
            begin
              eval("2", nil, nil, EvalLineHook.new)
            rescue TypeError => error
              puts error.class
            end
            """, """
            name_first
            line_second
            ["eval-input.rb", -1]
            name_first
            line_second
            TypeError
            [SyntaxError, true]
            TypeError
            """ + "\n"),
        ("binary-filename", """
            class EvalNulFilenameLine
              def to_int
                puts :line_converted
                5
              end
              private :to_int
            end

            name = "broken\xff.rb".b
            puts eval("[__FILE__.bytes, __FILE__.encoding.name]", nil, name).inspect
            [nil, Object.new].each do |context|
              begin
                eval("0", context, "bad\x00.rb", EvalNulFilenameLine.new)
              rescue ArgumentError, TypeError => error
                puts [error.class, error.message, error.message.encoding.name].inspect
              end
            end
            """, """
            [[98, 114, 111, 107, 101, 110, 255, 46, 114, 98], "ASCII-8BIT"]
            line_converted
            [ArgumentError, "string contains null byte", "ASCII-8BIT"]
            line_converted
            [TypeError, "wrong argument type Object (expected binding)", "ASCII-8BIT"]
            """ + "\n"),
        ("default-name-bytes", """
            ["ascii.rb", "é.rb", "bin\xff.rb".b].each do |filename|
              value = eval(%q[eval(%q[[__FILE__, __LINE__]])], nil, filename, 42)
              puts [value[0].bytes, value[0].encoding.name, value[1]].inspect
            end
            """, """
            [[40, 101, 118, 97, 108, 32, 97, 116, 32, 97, 115, 99, 105, 105, 46, 114, 98, 58, 52, 50, 41], "ASCII-8BIT", 1]
            [[40, 101, 118, 97, 108, 32, 97, 116, 32, 195, 169, 46, 114, 98, 58, 52, 50, 41], "UTF-8", 1]
            [[40, 101, 118, 97, 108, 32, 97, 116, 32, 98, 105, 110, 255, 46, 114, 98, 58, 52, 50, 41], "ASCII-8BIT", 1]
            """ + "\n"),
        ("filename-snapshot", """
            class EvalFilenameState
              def initialize(source)
                @source = source
              end

              def to_str
                puts :filename
                @source.replace("[$file_argument.replace('changed-after-compile.rb'), __FILE__, __LINE__][1..2]")
                $file_argument
              end

              private :to_str
            end

            class EvalLineState
              def to_int
                puts :line
                $file_argument.replace("changed-before-compile.rb")
                74
              end

              private :to_int
            end

            $file_argument = String.new("before.rb")
            source = String.new("0")
            puts eval(source, nil, EvalFilenameState.new(source), EvalLineState.new).inspect
            puts $file_argument

            begin
              eval("require_relative 'eval-neighbor'", nil, "(eval at artificial.rb:2)")
            rescue LoadError => error
              puts error.message
            end
            ["from.rb".b, "from.rb".force_encoding("US-ASCII"), "é.rb", ""].each do |name|
              file = eval("[__FILE__, __FILE__, __LINE__]", nil, name, 12)
              puts [file[0], file[0].encoding.name, file[0].frozen?,
                    file[0].equal?(name), file[0].equal?(file[1]), file[2]].inspect
            end
            """, """
            filename
            line
            ["changed-before-compile.rb", 74]
            changed-after-compile.rb
            cannot infer basepath
            ["from.rb", "ASCII-8BIT", false, false, false, 12]
            ["from.rb", "US-ASCII", false, false, false, 12]
            ["é.rb", "UTF-8", false, false, false, 12]
            ["", "UTF-8", false, false, false, 12]
            """ + "\n"),
        ("line-bounds", """
            [-2147483648, -2, 0, 2147483647, 2147483648].each do |line|
              begin
                puts [line, eval("[__LINE__,\n__LINE__]", nil, "range.rb", line)].inspect
              rescue RangeError => error
                puts [line, error.class, error.message].inspect
              end
            end
            [-2.9, 2.9, 2 ** 80, Float::NAN, Float::INFINITY, nil].each do |line|
              begin
                puts [line, binding.eval("__LINE__", "number.rb", line)].inspect
              rescue TypeError, RangeError => error
                puts [error.class, error.message, error.message.encoding.name].inspect
              end
            end
            """, """
            [-2147483648, [-2147483648, -2147483647]]
            [-2, [-2, -1]]
            [0, [0, 1]]
            [2147483647, [2147483647, -2147483648]]
            [2147483648, RangeError, "integer 2147483648 too big to convert to `int'"]
            [-2.9, -2]
            [2.9, 2]
            [RangeError, "bignum too big to convert into `long'", "ASCII-8BIT"]
            [RangeError, "float NaN out of range of integer", "ASCII-8BIT"]
            [RangeError, "float Inf out of range of integer", "ASCII-8BIT"]
            [TypeError, "no implicit conversion from nil to integer", "ASCII-8BIT"]
            """ + "\n"),
        ("retained-location", """
            begin
              root = binding
              name = "saved.rb"
              closure = root.eval("archive_local = 4\r\n-> { [archive_local, __FILE__, __LINE__, eval('__FILE__')] }", name, -2)
              name.replace("changed.rb")
              root.local_variable_set(:archive_local, 11)
              first = closure.call
              first[1].replace("changed-inside.rb")
              second = closure.call
              puts first.inspect
              puts second.inspect
              puts root.eval('eval("[__FILE__, __LINE__, archive_local]")', "reader.rb", 6).inspect
            rescue ArgumentError => error
              puts error.class
            end
            """, """
            [11, "changed-inside.rb", -1, "(eval at saved.rb:-1)"]
            [11, "saved.rb", -1, "(eval at saved.rb:-1)"]
            ["(eval at reader.rb:6)", 1, 11]
            """ + "\n"),
        ("selector-lines", """
            begin
              source = <<'CODE'
            puts Kernel.send(:eval, 'puts __FILE__; Kernel')
              .send(:eval, '__FILE__')
            frame = binding
            frame.eval('puts __FILE__; frame')
              .eval('__FILE__')
            puts Kernel
              .public_send(:eval, '[__FILE__, __LINE__]')
            name = "é"
            puts eval("[\r\n__FILE__,\r\n__LINE__,\r\nname\r\n]").inspect
            CODE
              eval(source, nil, "outer.rb", 90)
            rescue ArgumentError => error
              puts error.class
            end
            """, """
            (eval at outer.rb:90)
            (eval at outer.rb:91)
            (eval at outer.rb:93)
            (eval at outer.rb:96)
            1
            ["(eval at outer.rb:98)", 3, "é"]
            """ + "\n"),
        ("syntax-coordinates", """
            ["(", "\n(", "(\n", "\n(\n", "(\r\n", "[\n1\n"].each do |source|
              begin
                eval(source, nil, "bad-src.rb", 40)
              rescue SyntaxError => error
                puts [error.class, error.message.split(":")[0..1]].inspect
              end
            end
            ["é.rb", "raw\xFF.rb".b, "ascii.rb".force_encoding("US-ASCII"), ""].each do |filename|
              begin
                eval("# lead\r\n1 + * 2", nil, filename, -2)
              rescue SyntaxError => error
                prefix = filename.bytes.length + 4
                value = error.message
                puts [error.class, value.byteslice(0, prefix).bytes, value.encoding.name].inspect
              rescue ArgumentError => error
                puts error.class
              end
            end
            """, """
            [SyntaxError, ["bad-src.rb", "40"]]
            [SyntaxError, ["bad-src.rb", "41"]]
            [SyntaxError, ["bad-src.rb", "40"]]
            [SyntaxError, ["bad-src.rb", "41"]]
            [SyntaxError, ["bad-src.rb", "40"]]
            [SyntaxError, ["bad-src.rb", "41"]]
            [SyntaxError, [195, 169, 46, 114, 98, 58, 45, 49, 58], "UTF-8"]
            [SyntaxError, [114, 97, 119, 255, 46, 114, 98, 58, 45, 49, 58], "UTF-8"]
            [SyntaxError, [97, 115, 99, 105, 105, 46, 114, 98, 58, 45, 49, 58], "UTF-8"]
            [SyntaxError, [58, 45, 49, 58], "UTF-8"]
            """ + "\n"),
    ];
}
