using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashShiftTests
{
    public static IEnumerable<object[]> OracleCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        {
            yield return ["basic", basic, "7e950f5e80457fb322b5b7643c956b9b52f6b449decf6fb13c14e7a441793024", json, optimize];
            yield return ["arity", arity, "01bde5c704f2d7ac32d2bded20a950e95ad56341f7fd9110c27d2e788e9ba041", json, optimize];
            yield return ["bypass", bypass, "866f5bca93ac70e97db7f2b128728b7a04128176f25c90cdf086dd10d554be21", json, optimize];
            yield return ["dispatch", dispatch, "01c5a0fc6dca57fd238360ea8af87e82cc4f561facb7ce2c0891540da7df2fab", json, optimize];
            yield return ["downstream", downstream, "1eae99103099fc407cfc8a3cffc2a462142ae3845b14413412d415243b5799d2", json, optimize];
        }
    }

    [Theory]
    [MemberData(nameof(OracleCases))]
    public void MatchesPinnedNativeShift(string name, string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, source, json);
        Assert.Equal(expected, Digest(output.ToString()));
    }

    private const string basic = """
        h={a:nil,b:false,c:7};puts h.shift,h.length,h.shift,h.size,h.shift,h.empty?,h.shift
        h={a:1,b:2,c:3};h.delete(:a);h[:a]=4;puts h.shift,h.keys,h.values;h.clear;h[:new]=9;puts h.shift,h.empty?
        h={};40.times{|i|h[i]=i};20.times{h.shift};h[0]=71;puts h.shift,h.length,h.keys,h.values
        v=[];h={nil=>nil,false=>false,1=>v};puts h.shift,h.shift;p=h.shift;p[1] << 13;puts v,p.length; p << 17;puts p.length
        h={};h[:self]=h;p=h.shift;puts p[1]==h,h.empty?
        """ + "\n";

    private const string arity = """
        h={a:1};begin;h.shift(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
        begin;h.shift(1,2);rescue ArgumentError=>e;puts e.message;end
        begin;h.shift(a:1);rescue ArgumentError=>e;puts e.message;end
        puts h.length,h.shift(**{}){raise 'unused'},h.shift{break 19}
        """ + "\n";

    private const string bypass = """
        h={'abc'=>nil,b:false}
        class << h
         def [];raise 'get';end
         def default(key=nil);raise 'default';end
         def default_proc;raise 'default_proc';end
         def delete(key);raise 'delete';end
         def each;raise 'each';end
         def keys;raise 'keys';end
         def to_a;raise 'to_a';end
        end
        class String
         def hash;raise 'hash';end
         def eql?(other);raise 'eql';end
         def ==(other);raise 'equal';end
        end
        puts h.shift{raise 'block'},h.shift,h.shift,h.length
        """ + "\n";

    private const string dispatch = """
        module ShiftPrefix
         def shift;puts 'prefix';super;end
        end
        class Hash;prepend ShiftPrefix;end
        h={a:17};puts h.shift,h.shift
        class Hash
         private :shift
         def hidden_shift;shift;end
        end
        h={b:23};puts h.hidden_shift;begin;h.shift;rescue NoMethodError;puts 'private';end
        class << h;def shift;29;end;end
        puts h.shift
        """ + "\n";

    private const string downstream = """
        h={a:nil,b:false,c:7};h.shift;puts h.keys,h.values,h.length,h.size,h.empty?
        puts((h in {b:false,c:7}),(h in {a:}))
        case h;in {b:,**rest};puts b,rest.keys,rest.values;end
        def kw(b:17,**rest);puts b,rest.keys,rest.values;end
        kw(**h);h.shift;kw(**h);h.shift;kw(**h)
        """ + "\n";

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedShiftObservesLateDefinitionsAndVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "$h={a:1}", json);
        using var prepared = runtime.PrepareBytecode("begin;puts $h.shift;rescue NoMethodError;puts 'private';end", useJson: json);
        prepared.Execute();
        Run(runtime, "class Hash;def shift;23;end;end", json);prepared.Execute();
        Run(runtime, "class Hash;private :shift;end", json);prepared.Execute();
        Run(runtime, "class << $h;def shift;29;end;end", json);prepared.Execute();
        Assert.Equal("0d8fc534a75be3507941ce06312f52cd300c2dbc4ddffe06e28d4d8e47cdd112", Digest(output.ToString()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShiftReleasesSlotsAndReturnsExactReferencesInFreshMutableBasePair(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        Run(runtime,"class ShiftHash < Hash;end;$type=ShiftHash;$key='é';$value=[];$h={}",json);
        var globals=Globals(runtime);var original=Reference(globals["$h"]!);
        var constructor=original.GetType().GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single(c=>c.GetParameters().Length==3);
        var callback=original.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic).Single(f=>f.FieldType==constructor.GetParameters()[1].ParameterType).GetValue(original);
        var hash=constructor.Invoke([Reference(globals["$type"]!),callback,true]);globals["$h"]=Wrap(hash);
        Run(runtime,"$h[$key]=$value;$h[:b]=2;$h[:c]=3;$h.delete(:b);class << $h;def marker;@mark=17;end;end;$h.marker",json);
        var hashClass=((RubyObject)hash).Class;
        var slots=(IList)Field(hash,"entries");var first=slots[0]!;
        var storedKey=Reference(first.GetType().GetProperty("Key")!.GetValue(first)!);
        var keyFields=storedKey.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic);
        var keyBefore=keyFields.Select(f=>f.GetValue(storedKey)).ToArray();
        var keyword=hash.GetType().GetProperty("IsKeywordArguments")!;keyword.SetValue(hash,true);
        var metadata=typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic).Where(f=>f.Name.Contains("instance")||f.Name.Contains("singleton")).ToArray();
        var metaBefore=metadata.Select(f=>f.GetValue(hash)).ToArray();
        Run(runtime,"$pair=$h.shift;$pair2=$h.shift",json);
        var pair=Reference(globals["$pair"]!);var pair2=Reference(globals["$pair2"]!);
        Assert.NotSame(pair,pair2);Assert.Equal("Array",((RubyObject)pair).Class!.Name);
        Assert.False((bool)pair.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(pair)!);
        var buffer=(Array)Field(pair,"buffer");
        Assert.Same(storedKey,Reference(buffer.GetValue(0)!));Assert.Same(Reference(globals["$value"]!),Reference(buffer.GetValue(1)!));
        foreach(var name in new[]{"Key","Value"})AssertUnset(first.GetType().GetProperty(name)!.GetValue(first)!);
        Assert.Empty(slots);Assert.Equal(0,hash.GetType().GetProperty("Count")!.GetValue(hash));
        Assert.Same(hashClass,((RubyObject)hash).Class);Assert.Equal(metaBefore,metadata.Select(f=>f.GetValue(hash)).ToArray());Assert.True((bool)keyword.GetValue(hash)!);
        Assert.Equal(keyBefore,keyFields.Select(f=>f.GetValue(storedKey)).ToArray());
        Run(runtime,"$pair << 23;$pair[1] << 29;$h.clear;$h[:new]=31;$result=$h.shift",json);
        Assert.Equal(3,pair.GetType().GetProperty("Count")!.GetValue(pair));
        Assert.Equal(1,Reference(globals["$value"]!).GetType().GetProperty("Count")!.GetValue(Reference(globals["$value"]!)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShiftDuringEntriesTraversalKeepsBoundAndReleasesPayloads(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        Run(runtime,"$a=[];$b=[];$h={a:$a,b:$b,c:3}",json);
        var globals=Globals(runtime);var hash=Reference(globals["$h"]!);var slots=(IList)Field(hash,"entries");var first=slots[0]!;
        var iterator=((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).GetEnumerator();
        Assert.True(iterator.MoveNext());var saved=iterator.Current;
        Run(runtime,"$h.shift;$h.shift;$h[:new]=4",json);
        AssertUnset(first.GetType().GetProperty("Key")!.GetValue(first)!);AssertUnset(first.GetType().GetProperty("Value")!.GetValue(first)!);
        Assert.Same(Reference(globals["$a"]!),Reference(saved.GetType().GetField("Item2")!.GetValue(saved)!));
        Assert.True(iterator.MoveNext());Assert.False(iterator.MoveNext());((IDisposable)iterator).Dispose();
        Assert.Equal(0,Field(hash,"traversalDepth"));
        Run(runtime,"300.times{|i|$h[i]=i;$h.shift}",json);Assert.InRange(slots.Count,2,33);
        Run(runtime,"$h.shift;$h.shift",json);Assert.Empty(slots);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ShiftInsideEqualityCannotResurrectCandidateOrRemoveReinsertedEntry(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        // Native stale AR/ST slots and generic iteration guards are outside the
        // managed initial-bound/live-entry contract inherited from delete/clear.
        Run(runtime,"""
            [:get,:member,:fetch,:delete,:set].each do |op|
             $h={before:1,'abc'=>17,after:3};$q='abc';$armed=true
             class << $q
              def eql?(other)
               if $armed
                $armed=false;$h.shift;$h.shift;$h['abc']=23
               end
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
            $h={'abc'=>17};class << $q;def eql?(other);$h.shift;raise 'eql';end;end
            begin;$h[$q];rescue RuntimeError=>e;puts e.message;end
            puts $h.empty?;$h[:after]=37;puts $h.shift
            """,json);
        Assert.Equal("\n2\n23\nfalse\n2\n23\n31\n2\n23\n31\n2\n23\n23\n3\n23\neql\ntrue\nafter\n37\n",output.ToString());
        var hash=Reference(Globals(runtime)["$h"]!);Assert.Equal(0,Field(hash,"traversalDepth"));Assert.Empty((IList)Field(hash,"entries"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyShiftBypassesDefaultsAndPreservesQueryCachePolicy(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        Run(runtime,"$h={};20.times{|i|$h[i]=i};20.times{$h.shift};$q='é';class << $h;def default(k=nil);raise 'default';end;def default_proc;raise 'proc';end;end",json);
        var query=Reference(Globals(runtime)["$q"]!);var range=query.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
        range.SetValue(query,Enum.Parse(range.FieldType,"Unknown"));
        Run(runtime,"$h.shift;begin;$h[$q];rescue RuntimeError;end;$h.key?($q);$h.fetch($q,nil)",json);Assert.Equal("Unknown",range.GetValue(query)!.ToString());
        Run(runtime,"$h.delete($q)",json);Assert.Equal("Valid",range.GetValue(query)!.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EntryConsumersCanShiftTheirSourceWithoutIteratorInvalidation(bool json)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output);
        Run(runtime,"""
            class ShiftConsumerKey < String
             def eql?(other)
              if $armed;$armed=false;$source.shift;$source.shift;$source.shift;end
              false
             end
            end
            $type=ShiftConsumerKey;$seed='abc'
            def copy_keys(**kw);kw;end
            def forwarded(**kw);copy_keys(**kw);end
            """,json);
        var globals=Globals(runtime);var seed=Reference(globals["$seed"]!);var tag=seed.GetType().GetProperty("Encoding")!.GetValue(seed)!;
        var constructor=seed.GetType().GetConstructor(BindingFlags.Instance|BindingFlags.NonPublic,null,[typeof(RubyClass),tag.GetType(),typeof(byte[])],null)!;
        foreach(var mode in new[]{"merge","keywords","forward","pattern"})
        {
            foreach(var name in new[]{"$first","$second"})globals[name]=Wrap(constructor.Invoke([Reference(globals["$type"]!),tag,Encoding.UTF8.GetBytes("abc")]));
            Run(runtime,"$armed=false;$source={$first=>1,$second=>2,later:3};$armed=true",json);
            Run(runtime,mode switch {"merge"=>"$result={**$source}","keywords"=>"$result=copy_keys(**$source)","forward"=>"$result=forwarded(**$source)",_=>"case $source;in {**rest};$result=rest;end"},json);
            Run(runtime,"puts $result.values,$source.length",json);
        }
        // Raw native: r9m1-developer/copy-callbacks.stdout.
        Assert.Equal("1\n2\n0\n" + string.Concat(Enumerable.Repeat("1\n2\n3\n3\n",3)),output.ToString());
    }

    private static object Wrap(object value)=>typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyValue")!.GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[value])!;
    private static void Run(RubyInterpreter runtime,string source,bool json){using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
    private static object Field(object value,string name)=>value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(value)!;
    private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static void AssertUnset(object value)=>Assert.True((bool)value.GetType().GetProperty("IsUnset")!.GetValue(value)!);
    private static string Digest(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private sealed class IdentityOptimizer:IPlanOptimizer{public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
