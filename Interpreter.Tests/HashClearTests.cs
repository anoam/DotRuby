using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashClearTests
{
    public static IEnumerable<object[]> OracleCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        {
            yield return ["basic", basic, "738ea907772f3bdb9419dfaf5a834c5a826c5c12a152d31531effd0e15d4e703", json, optimize];
            yield return ["arity", arity, "940c6d3dbc09d57444da122207c8d89455daf78baa36150dc43b6e2144d28164", json, optimize];
            yield return ["bypass", bypass, "a17fcf0a2f50e2d495e4f90ce263410edc183add6c62699a2facbccf60410f74", json, optimize];
            yield return ["dispatch", dispatch, "0bff3e4e1a92a499f45d07f5cdc46d5260f19132046ab0c415ebe7d547964246", json, optimize];
            yield return ["downstream", downstream, "5bc5a1365161e2ed428ccadf96f13284a16e5281d2c25b5cafc10bc9933966ca", json, optimize];
        }
    }
    [Theory]
    [MemberData(nameof(OracleCases))]
    public void MatchesPinnedNativeClear(string name, string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, source, json);
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private const string basic = """
        h={a:nil,b:false,c:7};alias_h=h;r=h.clear{raise 'unused'};r[:proof]=17;puts alias_h[:proof],h.length;h.clear;puts h.length,h.size,h.empty?,h.keys,h.values,h.to_a
        h={};puts h.clear.empty?;100.times{|i|h[i]=i};h.delete(12);h.delete(33);h.clear;puts h.length,h.empty?;h[:b]=2;h[:a]=1;h[:b]=3;puts h.keys,h.values
        v=[];h={a:v,self:nil};h[:self]=h;h.clear;v << 7;puts v,h.empty?
        """ + "\n";
    private const string arity = """
        h={a:1};begin;h.clear(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
        begin;h.clear(1,2);rescue ArgumentError=>e;puts e.message;end
        begin;h.clear(a:1);rescue ArgumentError=>e;puts e.message;end
        puts h.length;puts h.clear(**{}).empty?
        """ + "\n";
    private const string bypass = """
        h={'abc'=>nil,a:1}
        class << h
         def [];raise 'get';end
         def default;raise 'default';end
         def default_proc;raise 'proc';end
         def each;raise 'each';end
         def delete(k);raise 'delete';end
         def keys;raise 'keys';end
         def values;raise 'values';end
         def to_a;raise 'to_a';end
         def length;raise 'length';end
        end
        class String
         def hash;raise 'hash';end
         def eql?(o);raise 'eql';end
         def ==(o);raise 'equal';end
        end
        puts h.clear.empty?
        """ + "\n";
    private const string dispatch = """
        module ClearPrefix
         def clear;puts 'prefix';super;end
        end
        class Hash;prepend ClearPrefix;end
        h={a:1};puts h.clear.empty?
        class Hash
         private :clear
         def hidden_clear;clear;end
        end
        h={a:1};puts h.hidden_clear.empty?;begin;h.clear;rescue NoMethodError;puts 'private';end
        class << h;def clear;29;end;end
        puts h.clear
        """ + "\n";
    private const string downstream = """
        h={a:nil,b:false,c:7};h.delete(:b);h.clear;puts h.keys,h.values,h.length,h.size,h.empty?
        puts((h in {}),(h in {a:}))
        case h;in {**rest};puts rest.length;end
        def keywords(a:17,**kw);puts a,kw.length;end
        keywords(**h);h[:a]=23;keywords(**h)
        """ + "\n";

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedClearUsesCurrentDefinitionAndVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "$h={a:1}", json);
        using var prepared = runtime.PrepareBytecode("begin;puts $h.clear;rescue NoMethodError;puts 'private';end", useJson: json);
        prepared.Execute();
        Run(runtime, "class Hash;def clear;23;end;end", json);prepared.Execute();
        Run(runtime, "class Hash;private :clear;end", json);prepared.Execute();
        Run(runtime, "class << $h;def clear;29;end;end", json);prepared.Execute();
        Assert.Equal("{}\n23\nprivate\n29\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ClearDuringFindNeverResurrectsCandidatesOrVisitsReinsertions(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        // Deliberate M6 live-entry/captured-bound policy, not native physical slots.
        Run(runtime, """
            [false,true].each do |replace|
             [:get,:member,:fetch,:delete,:set].each do |op|
              $h={before:1,'abc'=>17,after:3};$q='abc';$replace=replace
              class << $q
               def eql?(other)
                $h.clear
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
            $h={'abc'=>17};$q='abc'
            class << $q;def eql?(other);$h.clear;$h[:effect]=7;raise 'eql failure';end;end
            begin;$h[$q];rescue RuntimeError=>e;puts e.message;end
            puts $h.length,$h[:effect];$h.clear;puts $h.length
            """, json);
        Assert.Equal("\n0\n\nfalse\n0\n\n31\n0\n\n31\n0\n\n29\n1\n29\n" +
            "\n1\n23\nfalse\n1\n23\n31\n1\n23\n31\n1\n23\n23\n2\n23\neql failure\n1\n7\n0\n", output.ToString());
        var hash = Reference(Globals(runtime)["$h"]!);
        Assert.Equal(0, Field(hash, "traversalDepth"));
        Assert.Empty((IList)Field(hash, "entries"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClearReleasesPayloadsImmediatelyAndDefersCompactionUntilLastTraversal(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, "$a=[];$b=[];$h={a:$a,b:$b,c:nil};$h.delete(:c)", json);
        var globals = Globals(runtime);var hash = Reference(globals["$h"]!);
        var storage = (IList)Field(hash, "entries");
        var oldEntries = storage.Cast<object>().ToArray();
        IEnumerator Iterator() => ((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).GetEnumerator();
        var first = Iterator();var second = Iterator();
        Assert.True(first.MoveNext());Assert.True(second.MoveNext());var yielded=first.Current;
        Run(runtime, "$h.clear;$h.clear;$h[:new]=[]", json);
        Assert.Equal(4, storage.Count);
        Assert.Equal(1, hash.GetType().GetProperty("Count")!.GetValue(hash));
        foreach (var entry in oldEntries)
        {
            Assert.False((bool)entry.GetType().GetProperty("IsLive")!.GetValue(entry)!);
            foreach (var property in new[] { "Key", "Value" })
            {
                var value = entry.GetType().GetProperty(property)!.GetValue(entry)!;
                Assert.True((bool)value.GetType().GetProperty("IsUnset")!.GetValue(value)!);
            }
        }
        Assert.Same(Reference(globals["$a"]!), Reference(yielded.GetType().GetField("Item2")!.GetValue(yielded)!));
        Assert.False(first.MoveNext());((IDisposable)first).Dispose();
        Assert.Equal(1, Field(hash, "traversalDepth"));
        Run(runtime, "$h.clear", json);
        Assert.Equal(4, storage.Count);
        ((IDisposable)second).Dispose();
        Assert.Equal(0, Field(hash, "traversalDepth"));Assert.Empty(storage);
        Run(runtime, "100.times{|i|$h[i]=[]};$h.clear", json);Assert.Empty(storage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClearPreservesMetadataKeywordFlagAndStringStateForHostSubclass(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, "class ClearHash < Hash;end;$type=ClearHash;$h={};$seed='abc';$value='é'", json);
        var globals=Globals(runtime);var original=Reference(globals["$h"]!);
        var constructor=original.GetType().GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
            .Single(value=>value.GetParameters().Length==3);
        var callback=original.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic)
            .Single(field=>field.FieldType==constructor.GetParameters()[1].ParameterType).GetValue(original);
        var hash=constructor.Invoke([Reference(globals["$type"]!),callback,true]);globals["$h"]=Wrap(hash);
        Run(runtime, "$h[$seed]=$value;class << $h;def mark;@mark=17;end;end;$h.mark;$key=$h.keys[0]", json);
        var key=Reference(globals["$key"]!);var value=Reference(globals["$value"]!);
        var keyFields=key.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic);
        var valueFields=value.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic);
        var range=key.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
        range.SetValue(key,Enum.Parse(range.FieldType,"Unknown"));range.SetValue(value,Enum.Parse(range.FieldType,"Unknown"));
        var keyBefore=keyFields.Select(f=>f.GetValue(key)).ToArray();var valueBefore=valueFields.Select(f=>f.GetValue(value)).ToArray();
        var meta=typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic);
        var metaBefore=meta.Select(f=>f.GetValue(hash)).ToArray();var nominal=((RubyObject)hash).Class;
        Run(runtime,"$result=$h.clear",json);
        Assert.Same(hash,Reference(globals["$result"]!));Assert.Equal(metaBefore,meta.Select(f=>f.GetValue(hash)).ToArray());Assert.Same(nominal,((RubyObject)hash).Class);
        Assert.True((bool)hash.GetType().GetProperty("IsKeywordArguments")!.GetValue(hash)!);
        Assert.Equal(keyBefore,keyFields.Select(f=>f.GetValue(key)).ToArray());Assert.Equal(valueBefore,valueFields.Select(f=>f.GetValue(value)).ToArray());
        Run(runtime,"$h.mark;$h[:new]=23;$h.clear",json);
        Assert.Empty((IList)Field(hash,"entries"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LargeClearedHashRetainsDeclaredLogicalEmptyQueryCachePolicy(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        Run(runtime,"$h={};20.times{|i|$h[i]=i};$h.clear;$q='é'",json);
        var query=Reference(Globals(runtime)["$q"]!);var range=query.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
        range.SetValue(query,Enum.Parse(range.FieldType,"Unknown"));
        Run(runtime,"$h[$q];$h.key?($q);$h.fetch($q,nil)",json);
        Assert.Equal("Unknown",range.GetValue(query)!.ToString());
        Run(runtime,"$h.delete($q)",json);Assert.Equal("Valid",range.GetValue(query)!.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EntryConsumersCanClearTheirSourceWithoutIteratorInvalidation(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, """
            class ClearConsumerKey < String
             def eql?(other)
              if $armed
               $armed=false;$source.clear
              end
              false
             end
            end
            $type=ClearConsumerKey;$seed='abc'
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
        using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();
    }
    private static object Field(object value,string name)=>value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(value)!;
    private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static object Wrap(object value)=>typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyValue")!.GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[value])!;
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;
    }
}
