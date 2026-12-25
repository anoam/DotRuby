using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RequireLoadPathTests
{
    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var directory = Directory.CreateTempSubdirectory("dotruby-require-path");
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "m29-feature.rb"),
                "$m29_body = ($m29_body || 0) + 1\n");
            File.WriteAllText(Path.Combine(directory.FullName, "m29-self.rb"),
                "puts [:cycle, require('m29-self.rb')].inspect\n");
            var path = directory.FullName.Replace("\\", "/").Replace("'", "\\'");
            var output = NumericNativeCases.Run(source, json, optimize, optimizeExits,
                runtime => runtime.Execute($"$m29_dir = '{path}'"));
            Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("complete-expansion", """
            class M29ConvertedDir
              def to_path
                puts :to_path
                self
              end
              def to_str
                puts :to_str
                $m29_converted
              end
              private :to_path
              private :to_str
            end
            class M29BadDir
              def to_path
                7
              end
            end
            native_dir = String.new($m29_dir)
            $m29_converted = String.new($m29_dir)
            $-I << native_dir << M29ConvertedDir.new << M29BadDir.new
            puts [$-I.equal?($LOAD_PATH), $:.equal?($LOAD_PATH)].inspect
            begin
              require('m29-feature')
            rescue TypeError => error
              puts [error.message, error.message.encoding.name].inspect
            end
            puts [native_dir.frozen?, $m29_converted.frozen?, $m29_body].inspect
            $:.pop
            puts [require('m29-feature'), $m29_body].inspect
            puts [require('m29-feature'), $m29_body].inspect
            """, """
            [true, true]
            to_path
            to_str
            ["no implicit conversion of Integer into String", "ASCII-8BIT"]
            [true, false, nil]
            to_path
            to_str
            to_path
            to_str
            [true, 1]
            to_path
            to_str
            [false, 1]
            """ + "\n"),
        ("reentry-and-live-growth", """
            class M29ReentrantDir
              def to_path
                puts :load_directory
                unless @entered
                  @entered = true
                  $LOAD_PATH << String.new($m29_dir)
                  puts [:inner, require('m29-feature')].inspect
                end
                $m29_dir
              end
            end
            $LOAD_PATH << M29ReentrantDir.new
            puts [:outer, require('m29-feature'), $-I[-1].frozen?].inspect
            puts [:repeat, require('m29-feature'), $m29_body].inspect
            """, """
            load_directory
            load_directory
            load_directory
            [:inner, true]
            load_directory
            [:outer, false, true]
            load_directory
            [:repeat, false, 1]
            """ + "\n"),
        ("feature-index-and-cycle", """
            class M29CountingDir
              def to_path
                puts :load_directory
                $m29_dir
              end
            end
            $LOAD_PATH << M29CountingDir.new
            $LOADED_FEATURES << ($m29_dir + '/m29-missing.rb')
            puts [:indexed, require('m29-missing')].inspect
            puts [:first, Kernel.require('m29-self.rb')].inspect
            puts [:repeat, Kernel.require('m29-self.rb')].inspect
            """, """
            load_directory
            [:indexed, false]
            load_directory
            load_directory
            load_directory
            [:cycle, false]
            [:first, true]
            load_directory
            [:repeat, false]
            """ + "\n"),
        ("null-byte-and-error-block", """
            class TypeError
              def initialize(message)
                puts [message, message.encoding.name, yield].inspect
                super(message)
              end
            end
            class M29NilDir
              def to_path
                nil
              end
            end
            invalid = String.new("bad\0directory")
            $LOAD_PATH << invalid << M29NilDir.new
            begin
              require('m29-feature')
            rescue ArgumentError => error
              puts [error.message, error.message.encoding.name, invalid.frozen?].inspect
            end
            $LOAD_PATH.delete(invalid)
            begin
              Kernel.require('m29-feature') { :require_block }
            rescue TypeError => error
              puts error.class
            end
            $LOAD_PATH.pop
            $LOAD_PATH << $m29_dir
            puts [require('m29-feature'), $m29_body].inspect
            """, """
            ["path name contains null byte", "ASCII-8BIT", true]
            ["no implicit conversion of nil into String", "ASCII-8BIT", :require_block]
            TypeError
            [true, 1]
            """ + "\n"),
        ("recursive-coercion-recovers", """
            class M29RecursiveRequest
              def to_path
                require(self)
              end
            end
            begin
              require(M29RecursiveRequest.new)
            rescue SystemStackError => error
              puts error.class
            end
            $LOAD_PATH << M29RecursiveRequest.new
            begin
              require('m29-feature')
            rescue SystemStackError => error
              puts error.class
            end
            $LOAD_PATH.pop
            $LOAD_PATH << $m29_dir
            puts [require('m29-feature'), $m29_body].inspect
            """, """
            SystemStackError
            SystemStackError
            [true, 1]
            """ + "\n")
    ];
}
