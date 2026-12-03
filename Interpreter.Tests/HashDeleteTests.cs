using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashDeleteTests
{
    public static IEnumerable<object[]> OracleCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        {
            yield return ["basic", basic, "cb3b7d34d5b17da70812e1bcd593ef39b77c167708dc7e006e0b8a03dbda0fb1", json, optimize];
            yield return ["arity", arity, "643bbaf19b1d6fb0eb67041c6bffbc82381c5b4e14a599ba2b0572ec40bc98ba", json, optimize];
            yield return ["bypass", bypass, "7f89dc0075845ab2219c88a886657556c4c663e9064f3d88468ed292572f2048", json, optimize];
            yield return ["dispatch", dispatch, "dae0b8b3644f1645bfb81412a78bb5ee14871c0a76ecfe3a7392c828a988ab4d", json, optimize];
            yield return ["partitions", partitions, "397f327a9fdaeaaab352ed0c022efd1beea7fd9d72648ef149dddc601db962b5", json, optimize];
            yield return ["callbacks", callbacks, "62fe8a94c22cd28b8eb7b3fcb617bd37329d359582a5fbc28306879b7ee78231", json, optimize];
        }
    }

    [Theory]
    [MemberData(nameof(OracleCases))]
    public void MatchesPinnedNativeDelete(string name, string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, source, json);
        Assert.Equal(expected, Digest(output.ToString()));
    }

    private const string basic = """
        h={a:nil,b:false,c:7};puts h.delete(:a){raise 'unused'},h.delete(:b){break 99},h.delete(:c),h.delete(:missing),h.length,h.empty?
        h={a:1,b:2,c:3};puts h.delete(:b);h[:b]=4;puts h.keys,h.values,h.to_a
        v=[];h={a:v};puts h.delete(:a)==v;v << 7;puts v
        q='absent';h={};puts h.delete(q){|key|key << '!';h[:side]=9;next key};puts q,h[:side]
        puts h.delete(:missing){break 31};puts h.delete(:missing){|key|h[:nested]=h.delete(:side);h[:nested]}
        begin;h.delete(:bad){h[:effect]=17;raise 'fallback'};rescue RuntimeError=>e;puts e.message;end;puts h[:effect]
        h={nil=>nil,false=>false,1=>9,9223372036854775808=>11};puts h.delete(nil){raise 'nil'},h.delete(false){raise 'false'},h.delete(1),h.delete(9223372036854775808),h.empty?
        k=Object.new;h={k=>19};puts h.delete(Object.new),h.delete(k),h.empty?
        """ + "\n";

    private const string arity = """
        h={a:1};begin;h.delete;rescue ArgumentError=>e;puts e.message;end
        begin;h.delete(:a,:b){raise 'block'};rescue ArgumentError=>e;puts e.message;end
        begin;h.delete(**{});rescue ArgumentError=>e;puts e.message;end
        puts h.delete(a:1),h[:a]
        """ + "\n";

    private const string bypass = """
        h={a:nil,'abc'=>false}
        class << h
         def [];raise 'get';end
         def default;raise 'default';end
         def default_proc;raise 'default_proc';end
         def each;raise 'each';end
         def key?(q);raise 'key';end
         def keys;raise 'keys';end
         def values;raise 'values';end
        end
        class String
         def hash;raise 'hash';end
         def eql?(other);raise 'eql';end
         def ==(other);raise 'equal';end
        end
        class ConvertDelete
         def to_str;raise 'to_str';end
         def to_hash;raise 'to_hash';end
         def to_int;raise 'to_int';end
        end
        puts h.delete(:a){raise 'nil'},h.delete('abc'){raise 'false'},h.delete('missing'),h.delete(ConvertDelete.new),h.length
        """ + "\n";

    private const string dispatch = """
        module DeletePrefix
         def delete(key);puts 'prefix';super;end
        end
        class Hash;prepend DeletePrefix;end
        h={a:17};puts h.delete(:a),h.delete(:absent){next 19}
        class Hash
         private :delete
         def hidden_delete(key);delete(key);end
        end
        h={a:23};puts h.hidden_delete(:a);begin;h.delete(:absent);rescue NoMethodError;puts 'private';end
        class << h;def delete(key);29;end;end
        puts h.delete(:a)
        """ + "\n";

    private const string partitions = """
        sources=['ab','ab'.b,'ab'.force_encoding('US-ASCII'),"a\xFFb","aéb",'a'.tr('^x','é'),'bb'.tr('a-e',"\u{D7FF}-\u{E002}"),"\xFF","\xFF".b,"\xFF".force_encoding('US-ASCII'),'',''.b]
        sources[3].slice!(-2);sources[4].slice!(1)
        queries=['ab','ab'.b,'ab'.force_encoding('US-ASCII'),"é","é".b,"\xED\xA0\x80\xED\xA0\x80","\xED\xA0\x80\xED\xA0\x80".b,"\xFF","\xFF".b,"\xFF".force_encoding('US-ASCII'),'',''.b]
        sources.each do |s|
         queries.each do |q|
          h={s=>false};puts h.delete(q){17},h.length
          many={};12.times{|i|many[i]=i};many[s]=nil;puts many.delete(q){19},many.length
         end
        end
        """ + "\n";

    private const string callbacks = """
        $h={before:1,'abc'=>nil,after:3};$q='abc';$calls=0;$inside=false
        class << $q
         def eql?(other)
          $calls+=1;puts other=='abc'
          if !$inside
           $inside=true;puts $h.key?($q);$h['abc']=false;$h.delete(:before);$h.delete(:after);$h[:side]=9
          end
          7
         end
         private :eql?
        end
        puts $h.delete($q){raise 'missing'},$h.length,$h[:side],$calls,$h.keys
        $h={'abc'=>17};class << $q;def eql?(other);nil;end;end
        puts $h.delete($q){19},$h.length
        class << $q;def eql?(other);$h[:effect]=23;raise 'eql failure';end;end
        begin;$h.delete($q);rescue RuntimeError=>e;puts e.message;end;puts $h['abc'],$h[:effect]
        $h={};12.times{|i|$h[i]=i};$h['abc']=nil;$grew=false
        class << $q
         def eql?(other)
          if !$grew;$grew=true;20.times{|i|$h[i]=i};$h['abc']=false;$h.delete(0);end
          true
         end
        end
        puts $h.delete($q),$h.length,$h[19]
        """ + "\n";

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedDeleteObservesLateDefinitionsAndVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "$h={a:1}", json);
        using var prepared = runtime.PrepareBytecode("begin;puts $h.delete(:a){19};rescue NoMethodError;puts 'private';end", useJson: json);
        prepared.Execute();
        Run(runtime, "class Hash;def delete(key);23;end;end", json);prepared.Execute();
        Run(runtime, "class Hash;private :delete;end", json);prepared.Execute();
        Run(runtime, "class << $h;def delete(key);29;end;end", json);prepared.Execute();
        Assert.Equal("4786d9168606d1185a7f05740840ff1db47a025a57312fbd944e167c0b92eb61", Digest(output.ToString()));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DeletedComparisonCandidatesNeverResurrectOrRemoveReplacement(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        // Native AR/ST stale-slot and double-decrement behavior is intentionally
        // bounded out. The managed initial-bound/live-entry policy is explicit.
        Run(runtime, """
            [false,true].each do |replace|
             [:get,:member,:fetch,:delete,:set].each do |op|
              $h={before:1,'abc'=>17,after:3};$q='abc';$replace=replace
              class << $q
               def eql?(other)
                $h.delete('abc');$h.delete(:before);$h.delete(:after)
                if $replace;$h['abc']=23;end
                true
               end
              end
              case op
              when :get;puts $h[$q]
              when :member;puts $h.key?($q)
              when :fetch;puts $h.fetch($q,31)
              when :delete;puts $h.delete($q){31}
              when :set;$h[$q]=29;puts $h['abc']
              end
              puts $h.length,$h['abc']
             end
            end
            """, json);
        Assert.Equal("\n0\n\nfalse\n0\n\n31\n0\n\n31\n0\n\n29\n1\n29\n" +
            "\n1\n23\nfalse\n1\n23\n31\n1\n23\n31\n1\n23\n23\n2\n23\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EntriesTraversalSurvivesDeletionAndDisposalAndReleasesReferences(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, "$a=[];$b=[];$c=[];$h={a:$a,b:$b,c:$c}", json);
        var globals = Globals(runtime);var hash = Reference(globals["$h"]!);
        var storage = (IList)hash.GetType().GetField("entries", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(hash)!;
        var deleted = storage[1]!;
        var iterator = ((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).GetEnumerator();
        Assert.True(iterator.MoveNext());var firstPair = iterator.Current;
        Run(runtime, "$h.delete(:a);$h.delete(:b);$h[:b]=$b;$h[:d]=[]", json);
        Assert.True(iterator.MoveNext());
        Assert.Same(Reference(globals["$c"]!), Reference(iterator.Current.GetType().GetField("Item2")!.GetValue(iterator.Current)!));
        Assert.False(iterator.MoveNext());((IDisposable)iterator).Dispose();
        Assert.Same(Reference(globals["$a"]!), Reference(firstPair.GetType().GetField("Item2")!.GetValue(firstPair)!));
        foreach (var property in new[] { "Key", "Value" })
            Assert.True((bool)deleted.GetType().GetProperty(property)!.GetValue(deleted)!.GetType().GetProperty("IsUnset")!.GetValue(deleted.GetType().GetProperty(property)!.GetValue(deleted)!)!);
        Assert.Equal(0, hash.GetType().GetField("traversalDepth", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(hash));
        // Early disposal releases the guard; idle tombstones are bounded.
        iterator=((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).GetEnumerator();Assert.True(iterator.MoveNext());((IDisposable)iterator).Dispose();
        Run(runtime, "300.times{|i|$h[i]=[];$h.delete(i)}", json);
        Assert.InRange(storage.Count, 3, 37);
        Run(runtime, "$h.delete(:b);$h.delete(:c);$h.delete(:d)", json);
        Assert.Empty(storage);
        Assert.Equal(0, hash.GetType().GetProperty("Count")!.GetValue(hash));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeleteHashesFreshAndRetainedEmptyUnlikeLogicalEmptyGet(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, "$h={};$q='é';$many={};20.times{|i|$many[i]=i};20.times{|i|$many.delete(i)}", json);
        var globals=Globals(runtime);var query=Reference(globals["$q"]!);
        var range=query.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
        foreach(var receiver in new[]{"$h","$many"})
        {
            range.SetValue(query,Enum.Parse(range.FieldType,"Unknown"));
            Run(runtime, receiver+"[$q]", json);Assert.Equal("Unknown",range.GetValue(query)!.ToString());
            Run(runtime, receiver+".delete($q)", json);Assert.Equal("Valid",range.GetValue(query)!.ToString());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemovedEntriesStayAbsentFromReadersKeywordsAndPatterns(bool json)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output);
        Run(runtime,"""
            h={a:nil,b:false,c:7};h.delete(:b);puts h.keys,h.values,h.length,h.size,h.empty?
            puts((h in {a:nil,c:7}),(h in {b:}))
            case h;in {a:,**rest};puts a,rest.keys,rest.values;end
            def keywords(a:17,**kw);puts a,kw.keys,kw.values;end
            keywords(**h);h.delete(:a);keywords(**h)
            """,json);
        Assert.Equal("a\nc\n\n7\n2\n2\nfalse\ntrue\nfalse\n\nc\n7\n\nc\n7\n17\nc\n7\n",output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EntryConsumersCanDeleteTheirSourceWithoutIteratorInvalidation(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, """
            class DeleteConsumerKey < String
             def eql?(other)
              if $armed
               $armed=false;$source.delete($first);$source.delete($second);$source.delete(:later)
              end
              false
             end
            end
            $type=DeleteConsumerKey;$seed='abc'
            def copy_keys(**kw);kw;end
            def forwarded(**kw);copy_keys(**kw);end
            """, json);
        var globals=Globals(runtime);var seed=Reference(globals["$seed"]!);
        var tag=seed.GetType().GetProperty("Encoding")!.GetValue(seed)!;
        var constructor=seed.GetType().GetConstructor(BindingFlags.Instance|BindingFlags.NonPublic,null,
            [typeof(RubyClass),tag.GetType(),typeof(byte[])],null)!;
        foreach(var mode in new[]{"merge","keywords","forward","pattern"})
        {
            foreach(var name in new[]{"$first","$second"})
            {
                var key=constructor.Invoke([Reference(globals["$type"]!),tag,Encoding.UTF8.GetBytes("abc")]);
                globals[name]=typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyValue")!
                    .GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[key]);
            }
            Run(runtime,"$armed=false;$source={$first=>1,$second=>2,later:3};$armed=true",json);
            Run(runtime,mode switch
            {
                "merge"=>"$result={**$source}",
                "keywords"=>"$result=copy_keys(**$source)",
                "forward"=>"$result=forwarded(**$source)",
                _=>"case $source;in {**rest};$result=rest;end"
            },json);
            Run(runtime,"puts $result.values,$source.length",json);
        }
        // Pinned r9m1 copy-callbacks.rb: ordinary literal merge still runs
        // equality; native keyword/pattern copies preserve entries without it.
        // Raw native: r9m1-developer/copy-callbacks.stdout.
        Assert.Equal("1\n2\n0\n" + string.Concat(Enumerable.Repeat("1\n2\n3\n3\n",3)),output.ToString());
    }

    private static void Run(RubyInterpreter runtime, string source, bool json)
    {
        using var script = runtime.PrepareBytecode(source, useJson: json);script.Execute();
    }
    private static IDictionary Globals(RubyInterpreter runtime) => (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
