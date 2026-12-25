using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class KernelLoadTests
{
    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var directory = Directory.CreateTempSubdirectory("dotruby-load");
        try
        {
            foreach (var (filename, code) in Files)
                File.WriteAllText(Path.Combine(directory.FullName, filename), code);

            var path = directory.FullName.Replace("\\", "/").Replace("'", "\\'");
            var output = NumericNativeCases.Run(source, json, optimize, optimizeExits,
                runtime => runtime.Execute($"$m30_dir = '{path}'"));
            Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static readonly (string Filename, string Source)[] Files =
    [
        ("m30-repeat.rb", """
            slot = (slot || 0) + 1
            $m30_runs = ($m30_runs || 0) + 1
            raise 'first load' if $m30_runs == 1
            puts [slot, M30_TOP, defined?(caller_local), self.equal?($m30_main)].inspect
            """),
        ("m30-source", """
            puts [__FILE__.start_with?("/"), __LINE__, require_relative('m30-neighbor')].inspect
            """),
        ("m30-neighbor.rb", """
            $m30_neighbor_runs = ($m30_neighbor_runs || 0) + 1
            """),
        ("m30-recursive.rb", """
            if $m30_recursive
              begin
                load(__FILE__)
              ensure
                $m30_unwound = true
              end
            else
              $m30_recursive_runs = ($m30_recursive_runs || 0) + 1
            end
            """)
    ];

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("repeat-lexical-context", """
            M30_TOP = :top
            $m30_main = self
            class M30Caller
              M30_TOP = :caller
              def run
                caller_local = :caller_local
                $LOAD_PATH << $m30_dir
                before = $LOADED_FEATURES.length
                begin
                  load('m30-repeat.rb')
                rescue RuntimeError => failure
                  puts failure.message
                end
                puts Kernel.load('m30-repeat.rb', nil)
                puts load('m30-repeat.rb', false)
                puts [caller_local, $m30_runs, $LOADED_FEATURES.length == before].inspect
              end
            end
            M30Caller.new.run
            """, """
            first load
            [1, :top, nil, true]
            true
            [1, :top, nil, true]
            true
            [:caller_local, 3, true]
            """ + "\n"),
        ("exact-name-and-current-search", """
            class M30LiveDirectory
              def to_path
                puts :path_callback
                $m30_request << '-source'
                $m30_dir
              end
              private :to_path
            end
            $m30_request = String.new('m30')
            $LOAD_PATH << M30LiveDirectory.new
            puts load($m30_request)
            $LOAD_PATH.pop
            puts [$m30_request, $m30_neighbor_runs].inspect
            puts load($m30_dir + '/m30-source')
            puts [:load_neighbor, load($m30_dir + '/m30-neighbor.rb')].inspect
            puts [:require_neighbor, require($m30_dir + '/m30-neighbor.rb'), $m30_neighbor_runs].inspect
            begin
              load($m30_dir + '/m30-neighbor')
            rescue LoadError => failure
              puts [failure.class, failure.path.end_with?('/m30-neighbor')].inspect
            end
            """, """
            path_callback
            [true, 1, true]
            true
            ["m30-source", 1]
            [true, 1, false]
            true
            [:load_neighbor, true]
            [:require_neighbor, false, 2]
            [LoadError, true]
            """ + "\n"),
        ("entrypoints-and-arity", """
            puts [respond_to?(:load), respond_to?(:load, true), Kernel.respond_to?(:load)].inspect
            begin
              public_send(:load, 'm30-missing')
            rescue NoMethodError => failure
              puts [failure.name, failure.receiver.equal?(self), failure.message.start_with?('private method')].inspect
            end
            class ArgumentError
              def initialize(message)
                puts [message, message.encoding.name, yield].inspect
                super(message)
              end
            end
            begin
              Kernel.load { :kernel_block }
            rescue ArgumentError => failure
              puts failure.class
            end
            begin
              load('m30-missing', nil, false) { :private_block }
            rescue ArgumentError => failure
              puts failure.class
            end
            puts [Kernel.public_send(:load, $m30_dir + '/m30-neighbor.rb'), $m30_neighbor_runs].inspect
            """, """
            [false, true, true]
            [:load, true, true]
            ["wrong number of arguments (given 0, expected 1..2)", "ASCII-8BIT", :kernel_block]
            ArgumentError
            ["wrong number of arguments (given 3, expected 1..2)", "ASCII-8BIT", :private_block]
            ArgumentError
            [true, 1]
            """ + "\n"),
        ("missing-path-bytes", """
            class M30Filename
              def initialize(name)
                @name = name
              end
              def to_path
                @name
              end
              private :to_path
            end
            class LoadError
              def initialize(message)
                puts [path, message.encoding.name, yield].inspect
                super(message)
              end
            end
            ["m30-no-ascii".force_encoding('US-ASCII'), 'm30-no-é', "m30-no-\xff".b].each do |filename|
              begin
                load(M30Filename.new(filename)) { :load_block }
              rescue LoadError => failure
                puts [failure.path.equal?(filename), filename.encoding.name, filename.frozen?,
                      failure.message.end_with?(filename)].inspect
              end
            end
            begin
              load("m30-no\0file")
            rescue ArgumentError => failure
              puts [failure.message, failure.message.encoding.name].inspect
            end
            """, """
            [nil, "ASCII-8BIT", :load_block]
            [true, "US-ASCII", false, true]
            [nil, "UTF-8", :load_block]
            [true, "UTF-8", false, true]
            [nil, "ASCII-8BIT", :load_block]
            [true, "ASCII-8BIT", false, true]
            ["string contains null byte", "ASCII-8BIT"]
            """ + "\n"),
        ("recursive-file-unwinds", """
            before = $LOADED_FEATURES.length
            filename = $m30_dir + '/m30-recursive.rb'
            $m30_recursive = true
            begin
              load(filename)
            rescue SystemStackError => failure
              puts [failure.class, $m30_unwound, $LOADED_FEATURES.length == before].inspect
            end
            $m30_recursive = false
            puts [load(filename), $m30_recursive_runs, $LOADED_FEATURES.length == before].inspect
            """, """
            [SystemStackError, true, true]
            [true, 1, true]
            """ + "\n")
    ];
}
