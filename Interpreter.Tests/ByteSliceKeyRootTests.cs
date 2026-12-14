using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ByteSliceKeyRootTests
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
        ("preexisting-root", """
            class String
              def with_metadata
                @mark = true
                self
              end
            end
            def frozen_key(value)
              { value.with_metadata => 1 }.keys[0]
            end
            def trace(label, value, root)
              observed = frozen_key(value)
              puts label, observed.equal?(root), observed.equal?(frozen_key(value))
            end
            s = "z" * 1200
            root = frozen_key(s)
            trace("source", s, root)
            trace("full byte slice", s.byteslice(0,1200), root)
            trace("partial suffix", s.byteslice(100,1100), root)
            trace("partial prefix", s.byteslice(0,1100), root)
            trace("binary", s.b, root)
            binary = s.b
            binary.force_encoding("UTF-8")
            trace("restored binary", binary, root)
            copy = ""
            copy.replace(s)
            trace("replace", copy, root)
            """, """
            source
            true
            true
            full byte slice
            true
            true
            partial suffix
            false
            false
            partial prefix
            false
            true
            binary
            false
            false
            restored binary
            true
            true
            replace
            true
            true
            """ + "\n"),
        ("roots", """
            class String
              def mark
                @mark = 42
                self
              end
              def marked
                @mark
              end
            end
            def key(s)
              {s => 1}.keys[0]
            end
            def repeated(s)
              key(s.mark).equal?(key(s))
            end
            [615, 616].each do |n|
              s = ('x' * n).mark
              k = key(s)
              puts [n, k.equal?(key(s)), k.equal?(key(('x' * n).mark)), k.marked, s.marked].inspect
            end
            s = 'z' * 1200
            full = s.byteslice(0..-1)
            k = key(s.mark)
            puts [k.equal?(key(full.mark)), full.equal?(s), full.equal?(k)].inspect
            suffix = s.byteslice(-616, 800)
            puts [repeated(suffix), repeated(suffix.byteslice(0..-1)), repeated(''.replace(suffix))].inspect
            puts [repeated(s.byteslice(0, 616)), repeated(s.byteslice(1, 616)), repeated(s.byteslice(0, 615))].inspect
            suffix.setbyte(0, 97)
            full << '!'
            s.setbyte(1199, 98)
            puts [repeated(suffix), suffix.getbyte(0), suffix.getbyte(-1), full.bytesize, full.getbyte(1199)].inspect
            puts [k.getbyte(-1), s.getbyte(-1), k.equal?(key(s)), repeated(s), k.bytesize].inspect
            single = 'v' * 616
            class << single
              def only_here
                7
              end
            end
            first = key(single)
            puts [first.equal?(key(single)), first.equal?(key('v' * 616)), single.only_here].inspect
            begin
              first.only_here
            rescue NoMethodError
              puts :stripped
            end
            bare = 'b' * 616
            puts key(bare).equal?(key('b' * 616))
            """, """
            [615, false, false, nil, 42]
            [616, true, false, nil, 42]
            [true, false, false]
            [false, false, false]
            [true, true, false]
            [true, 97, 122, 1201, 122]
            [122, 98, false, true, 1200]
            [true, false, 7]
            stripped
            true
            """ + "\n"),
        ("aliases", """
            class String
              def flagged
                @flag = 1
                self
              end
            end
            def key(s)
              {s => 1}.keys[0]
            end
            x = 'q' * 616
            puts key(x).equal?(key(x.flagged))
            x = 'p' * 616
            full = x.byteslice(0, 616)
            k = key(x.flagged)
            puts k.equal?(key(full)), k.equal?(key(full.flagged))
            s = ('x' * 616 + 'y' * 616).flagged
            k = key(s)
            suffix = s.byteslice(616..-1)
            bare = key(suffix)
            puts bare.equal?(key('y' * 616)), bare.equal?(key(suffix.flagged))
            puts bare.equal?(key(bare.byteslice(0..-1).flagged))
            suffix << '!'
            puts [suffix.bytesize, suffix.getbyte(0), suffix.getbyte(-1), k.getbyte(0), k.getbyte(-1)].inspect
            """, """
            true
            true
            true
            true
            false
            true
            [617, 121, 33, 120, 121]
            """ + "\n"),
        ("partitions", """
            class String
              def flagged
                @mark = true
                self
              end
            end
            def partitions(marker, tail)
              source = ('w' * 620 + marker + tail).flagged
              source.valid_encoding?
              source.slice!(-2)
              root = {source => 1}.keys[0]
              fresh = 'w' * 620 + tail
              [source.byteslice(0..-1).flagged, source.byteslice(0..-1)].each do |view|
                literal = {view => 2, 1=>0, 2=>0, 3=>0, 4=>0, 5=>0, 6=>0, 7=>0, 8=>0}
                assignment = {}
                9.times { |i| assignment[i] = 0 }
                assignment[view] = 3
                puts [view.ascii_only?, root.ascii_only?, literal.keys[0].equal?(root), assignment.keys[-1].equal?(root)].inspect
                puts [literal[view], literal[root], literal[fresh], assignment[view], assignment[root], assignment[fresh]].inspect
              end
            end
            partitions("é", "a")
            partitions("\xFF", "b")
            """, """
            [true, false, true, true]
            [nil, 2, nil, 3, nil, 3]
            [true, false, true, true]
            [nil, 2, nil, 3, nil, 3]
            [true, false, true, true]
            [nil, 2, nil, 3, nil, 3]
            [true, false, true, true]
            [nil, 2, nil, 3, nil, 3]
            """ + "\n"),
    ];
}
