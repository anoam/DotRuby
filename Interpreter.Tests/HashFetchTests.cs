using System.Reflection;
using System.Collections;
using System.Text;
using System.Security.Cryptography;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashFetchTests
{
    private const string super_initialize="""
        class IndexError
         def initialize(*args)
          puts 'index hook'
          begin;key;rescue ArgumentError=>e;puts e.message;end
          begin;receiver;rescue ArgumentError=>e;puts e.message;end
          super('hook:'+args[0].to_s)
         end
        end
        e=KeyError.new('m',key:1,receiver:2);puts e.message,e.key,e.receiver
        begin;KeyError.new('n',unknown:1);rescue ArgumentError=>e;puts e.message;end
        class KeyError;def initialize(*args,**kw);raise 'key hook';end;end
        begin;{}.fetch(:missing);rescue KeyError=>e;puts e.message,e.key,e.receiver.length;end
        """+"\n";
    public static IEnumerable<object[]> Cases()
    {
        foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) yield return ["super-initialize",super_initialize,"88f21d6b40a3dcca42c5d4b7db046257af65110d30d80b8fb7e21c58d4305727",json,optimize];
        foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) yield return ["basic", basic, "8b99e1db2a5719dcd6e2ca46387f53de370121ed6214de693c2da28535fe715b", json, optimize];
        foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) yield return ["arity", arity, "81ddf4673f4ff81ea131cffe41de3ab4637581235f115e2fb67c4406b57dc041", json, optimize];
        foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) yield return ["bypass", bypass, "54e2461ba83952f5f883b131f8394e08a7d4366ad98852339ef669711cd4ce8c", json, optimize];
        foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) yield return ["callbacks", callbacks, "9c277b4632bc3172398e1251d8c927bd9528b4ab9dcf352a51dcdb7c1b284624", json, optimize];
        foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) yield return ["warnings", warnings, "5074763fc209cb0de5f310571c03e5f89bdf54b50063cf2423355b76b371eb1a", json, optimize];
        foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) yield return ["warning-retained", warning_retained, "557f39222e87b0c9d950d5d6b19bcd643240a26b39b7ff0a44a350ae50bd16c2", json, optimize];
        foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) yield return ["errors", errors, "dd544c5b4d28ad38b1b7ce5ed60566abbd5bd57743c9bacea3ab1216b413bd33", json, optimize];
        foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) yield return ["constructor", constructor, "dac65b9232178b1abc3a082ed74d41a934d0572253f37e45262bb5e7cf9aa570", json, optimize];
        foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) yield return ["reinitialize", reinitialize, "24529e42f9660d9b4e13ec7c6ad5fcbb08b91ed0633d62c221f8b230b387c53f", json, optimize];
        foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) yield return ["dispatch", dispatch, "039597fe1345c2c6f6a4fbc8b43753a1f73e0499a568a9c3580941921581ecd7", json, optimize];
        foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) yield return ["partitions", partitions, "dcc2d2abdabdcc0bf5c2e4476d2ea110f67c95d28d12459125d5246ea96199f9", json, optimize];
    }
    [Theory]
    [MemberData(nameof(Cases))]
    public void NativeFetch(string name,string source,string expected,bool json,bool optimize)
    {
        using var output=new StringWriter { NewLine="\n" };
        var runtime=new RubyInterpreter(output,optimize ? new IdentityOptimizer() : null);
        Run(runtime,source,json);
        Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private const string basic = """
        h={a:nil,b:false,c:7};puts h.fetch(:a){raise 'nil'},h.fetch(:b){raise 'false'},h.fetch(:c){raise 'hit'}
        puts h.fetch(:missing,17),h.fetch(:missing){|key|key},{}.fetch(nil){|key|key},{}.fetch(false){|key|key}
        puts({}.fetch(1){break 19},{}.fetch(1){next 23})
        s='x';h={a:s};h.fetch(:a) << '!';puts s
        d=[];r=h.fetch(:missing,d);r << 7;puts d.length
        key=[];{}.fetch(key){|q|q << 9};puts key[0]
        h={};puts h.fetch(:new){|q|h[q]=31;h.fetch(q)},h[:new]
        begin;h.fetch(:fail){h[:side]=37;raise 'block failure'};rescue RuntimeError=>e;puts e.message;end;puts h[:side]
        h[nil]=nil;h[false]=false;h[9223372036854775808]=41;puts h.fetch(nil),h.fetch(false),h.fetch(9223372036854775808)
        """ + "\n";
    private const string arity = """
        h={};begin;h.fetch;rescue ArgumentError=>e;puts e.message;end
        begin;h.fetch(1,2,3){raise 'block'};rescue ArgumentError=>e;puts e.message;end
        begin;h.fetch(**{});rescue ArgumentError=>e;puts e.message;end
        puts h.fetch(a:1){|k|k[:a]}
        class ConvertFetch;def to_int;raise 'int';end;def to_str;raise 'str';end;def to_hash;raise 'hash';end;end
        puts h.fetch(ConvertFetch.new,17)
        """ + "\n";
    private const string bypass = """
        h={a:nil,'abc'=>false};class << h
         def [];raise 'get';end
         def key?(key);raise 'key';end
         def default;raise 'default';end
         def default_proc;raise 'proc';end
         def each;raise 'each';end
         def keys;raise 'keys';end
         def length;raise 'length';end
         def inspect;raise 'receiver inspect';end
        end
        class String;def hash;raise 'hash';end;def eql?(q);raise 'eql';end;def ==(q);raise 'equal';end;end
        puts h.fetch(:a),h.fetch('abc'),h.fetch(:missing,19),h.fetch(:missing){23}
        """ + "\n";
    private const string callbacks = """
        $h={'abc'=>nil};$q='abc';$inside=false;$calls=0
        class << $q
         def hash;raise 'hash';end
         def eql?(stored)
          $calls+=1;puts stored=='abc'
          if !$inside;$inside=true;puts $h.fetch($q);$h['abc']=false;$h[:side]=7;end
          9
         end
         private :eql?
        end
        puts $h.fetch($q){raise 'block'},$h[:side],$calls
        class << $q;def eql?(s);nil;end;end
        puts $h.fetch($q,17),$h.fetch($q){|q|q << '!';q},$q
        $q='abc';class << $q;def eql?(s);$h[:effect]=19;raise 'eql error';end;end
        begin;$h.fetch($q,7);rescue RuntimeError=>e;puts e.message;end;puts $h[:effect]
        $h={};12.times{|i|$h[i]=i};$h['abc']=31;$q='abc';$grew=false
        class << $q;def eql?(s);if !$grew;$grew=true;20.times{|i|$h[i]=i};$h['abc']=false;end;true;end;end
        puts $h.fetch($q),$h[19]
        """ + "\n";
    private const string warnings = """
        module Warning
         class << self
          def warn(m)
           puts 'warn',m.class,m.encoding.name,m.include?("warning: block supersedes default value argument\n")
           $h[:a]=false if $mode==1
           $q << '!' if $mode==2
           raise 'warn error' if $mode==3
          end
          private :warn
         end
        end
        [0,1,2,3].each do |mode|
         $mode=mode;$h={'abc'=>7,a:nil};$q='abc'
         begin;puts $h.fetch($q,17){|q|puts 'block';q};rescue RuntimeError=>e;puts e.message;end
         puts $h[:a],$q
        end
        $mode=0;puts $h.fetch(:a,9){raise 'hit block'}
        begin;$h.fetch(1,2,3){raise 'block'};rescue ArgumentError=>e;puts e.message;end
        """ + "\n";
    private const string warning_retained = """
        module Kernel;def warn(*a);raise 'kernel warn';end;end
        module BelowFetchWarning;def warn(*a);raise 'included warn';end;end
        module Warning;include BelowFetchWarning;end
        puts({a:7}.fetch(:a,17){raise 'block'})
        SavedWarning=Warning;Warning=Object.new
        module BeforeFetchWarning;def warn(m);puts 'prepend',m.include?("warning: block supersedes default value argument\n");end;private :warn;end
        module SavedWarning;prepend BeforeFetchWarning;end
        puts({a:11}.fetch(:a,17){raise 'block'})
        """ + "\n";
    private const string errors = """
        [nil,false,1,:missing,'abc',[],{}].each do |q|
         h={};begin;h.fetch(q);rescue KeyError=>e;puts e.class,e.message,e.key==q,e.receiver==h;end
        end
        q='x';h={};begin;h.fetch(q);rescue IndexError=>e;e.key << '!';e.receiver[:side]=7;puts q,h[:side],e.class;end
        ['a'*62,'a'*63,'a'*64,'a'*65,'a'*66,'a'*100,'é'*70].each do |q|
         class << q;def inspect;self;end;end
         begin;{}.fetch(q);rescue KeyError=>e;puts e.message;end
        end
        q=Object.new;class << q;def inspect;puts 'inspect';'custom';end;private :inspect;end
        begin;{}.fetch(q);rescue KeyError=>e;puts e.message;end
        q=Object.new;class << q;def inspect;puts 'inspect';17;end;end
        begin;{}.fetch(q);rescue KeyError=>e;puts e.message;end
        q=Object.new;class << q;def inspect;puts 'inspect fail';raise 'inspector';end;end
        begin;{}.fetch(q);rescue KeyError=>e;puts e.class,e.key==q;end
        q=Object.new;class << q;def inspect;nil;end;end
        begin;{}.fetch(q);rescue KeyError=>e;puts e.message;end
        q=Object.new;class << q;def inspect;'😀'*70;end;end
        begin;{}.fetch(q);rescue KeyError=>e;puts e.message,e.message.encoding.name;end
        begin;{}.fetch(:missing);rescue KeyError=>e;puts e.message.encoding.name;end
        """ + "\n";
    private const string constructor = """
        [KeyError.new,KeyError.new(nil),KeyError.new('message')].each do |e|
         puts e.class,e.message
         begin;e.key;rescue ArgumentError=>x;puts x.message;end
         begin;e.receiver;rescue ArgumentError=>x;puts x.message;end
        end
        r=[];k=[];e=KeyError.new('m',receiver:r,key:k);e.key << 7;e.receiver << 11;puts e.message,k[0],r[0]
        e=KeyError.new(receiver:nil,key:false);puts e.message,e.receiver,e.key
        class ChildFetchError < KeyError;def initialize(*a,**kw);super;end;end
        e=ChildFetchError.new('child',receiver:r,key:k);puts e.class,e.message,e.key[0],e.receiver[0]
        begin;KeyError.new(1,2);rescue ArgumentError=>e;puts e.message;end
        begin;KeyError.new(unknown:1);rescue ArgumentError=>e;puts e.message;end
        begin;KeyError.new.key(1);rescue ArgumentError=>e;puts e.message;end
        begin;KeyError.new.receiver(1);rescue ArgumentError=>e;puts e.message;end
        """ + "\n";
    private const string reinitialize = """
        h={};begin;h.fetch(:missing);rescue KeyError=>e
         m=e.message;m << '!';puts e.message,e.to_s
         class << e;def reset(*a,**kw);initialize(*a,**kw);end;end
         e.reset('new');puts e.message,e.key,e.receiver==h
         e.reset(nil,key:nil,receiver:false);puts e.message,e.key,e.receiver
         e.reset;puts e.message,e.key,e.receiver
        end
        s='original';e=KeyError.new(s);s << '!';puts e.message
        e=RuntimeError.new('normal');puts e.message
        """ + "\n";
    private const string dispatch = """
        module FetchPrefix;def fetch(*args);puts 'prefix';super;end;end
        class Hash;prepend FetchPrefix;end
        h={a:7};puts h.fetch(:a),h.fetch(:b,11),h.fetch(:b){17}
        class Hash;private :fetch;def hidden_fetch(q);fetch(q,23);end;end
        puts h.hidden_fetch(:b)
        begin;h.fetch(:a);rescue NoMethodError;puts 'private';end
        class << h;def fetch(q);31;end;end;puts h.fetch(:a)
        """ + "\n";
    private const string partitions = """
        sources=['ab','ab'.b,'ab'.force_encoding('US-ASCII'),"a\xFFb","aéb",'a'.tr('^x','é'),'bb'.tr('a-e',"\u{D7FF}-\u{E002}"),"\xFF","\xFF".b,"\xFF".force_encoding('US-ASCII'),'',''.b]
        sources[3].slice!(-2);sources[4].slice!(1)
        queries=['ab','ab'.b,'ab'.force_encoding('US-ASCII'),"é","é".b,"\xED\xA0\x80\xED\xA0\x80","\xFF","\xFF".b,"\xFF".force_encoding('US-ASCII'),'',''.b]
        sources.each{|s|h={s=>nil};queries.each{|q|puts h.fetch(q,false)};puts h.fetch(s,false)}
        """ + "\n";
    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void PreparedLateLookup(bool json,bool optimize)
    {
        using var output=new StringWriter { NewLine="\n" };
        var runtime=new RubyInterpreter(output,optimize ? new IdentityOptimizer() : null);
        Run(runtime,"$h={a:nil}",json);
        using var query=runtime.PrepareBytecode("begin;puts $h.fetch(:a);rescue NoMethodError;puts 'private';end",useJson:json);
        query.Execute();
        Run(runtime,"class Hash;def fetch(q);37;end;end",json);query.Execute();
        Run(runtime,"class Hash;private :fetch;end",json);query.Execute();
        Run(runtime,"class << $h;def fetch(q);47;end;end",json);query.Execute();
        Assert.Equal("\n37\nprivate\n47\n",output.ToString());
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void HostReferencesMetadataAndQueryCache(bool json,bool optimize)
    {
        var runtime=new RubyInterpreter(TextWriter.Null,optimize ? new IdentityOptimizer() : null);
        Run(runtime,"class FetchHash < Hash;end;$type=FetchHash;$seed={};$key='abc';$value=[];$default=[]",json);
        var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Reference(object v)=>v.GetType().GetProperty("Reference")!.GetValue(v)!;
        object Wrap(object v)=>typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyValue")!.GetMethod("op_Implicit",BindingFlags.Public|BindingFlags.Static)!.Invoke(null,[v])!;
        var seed=Reference(globals["$seed"]!);
        var constructor=seed.GetType().GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single(c=>c.GetParameters().Length==3);
        var callback=seed.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic).Single(f=>f.FieldType==constructor.GetParameters()[1].ParameterType).GetValue(seed);
        var hash=constructor.Invoke([Reference(globals["$type"]!),callback,true]);globals["$h"]=Wrap(hash);
        Run(runtime,"class << $h;def mark;@mark=17;end;def marker;@mark;end;end;$h.mark;$h[:a]=nil;$h[:b]=false;$h[$key]=$value",json);
        var entries=Entries(hash);
        var fields=Fields(hash).ToArray();var before=fields.Select(pair=>pair.Field.GetValue(pair.Owner)).ToArray();
        Run(runtime,"$result=$h.fetch('abc');$fallback=$h.fetch(:missing,$default);$yield=$h.fetch(:missing){|key|$value};raise 'marker' if $h.marker!=17;raise 'class' if $h.class!=FetchHash;raise 'nil' if $h.fetch(:a)!=nil;raise 'false' if $h.fetch(:b)!=false",json);
        Assert.Same(Reference(globals["$value"]!),Reference(globals["$result"]!));
        Assert.Same(Reference(globals["$default"]!),Reference(globals["$fallback"]!));
        Assert.Same(Reference(globals["$value"]!),Reference(globals["$yield"]!));
        Assert.Equal(before,fields.Select(pair=>pair.Field.GetValue(pair.Owner)).ToArray());Assert.Equal(entries,Entries(hash));
        Assert.True((bool)hash.GetType().GetProperty("IsKeywordArguments")!.GetValue(hash)!);
        Run(runtime,"$empty={};$query='abc';$query << 'def';$snapshot=$query.b;$query.length",json);
        var query=Reference(globals["$query"]!);var range=query.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
        range.SetValue(query,Enum.Parse(range.FieldType,"Unknown"));
        var queryFields=Fields(query).ToArray();var queryBefore=queryFields.Select(pair=>pair.Field.GetValue(pair.Owner)).ToArray();
        Run(runtime,"$empty.fetch($query,false);$empty.fetch($query){false}",json);
        Assert.Equal(queryBefore,queryFields.Select(pair=>pair.Field.GetValue(pair.Owner)).ToArray());
        Run(runtime,"$h.fetch($query,false)",json);Assert.Equal("SevenBit",range.GetValue(query)!.ToString());
        Run(runtime,"$query << '!';raise 'snapshot' if $snapshot!='abcdef'.b",json);
        Run(runtime,"begin;$h.fetch($key << '!');rescue KeyError=>e;$error=e;end",json);
        var error=(RubyException)Reference(globals["$error"]!);
        var read=typeof(RubyObject).GetMethod("ReadInstanceVariable",BindingFlags.Instance|BindingFlags.NonPublic)!;
        Assert.Same(Reference(globals["$key"]!),Reference(read.Invoke(error,["key"])!));
        Assert.Same(hash,Reference(read.Invoke(error,["receiver"])!));
        var originalMessage=error.Message;Run(runtime,"$error.message << '!';class << $error;def reset(m);initialize(m);end;end",json);
        Assert.Equal(originalMessage+"!",error.Message);
        Run(runtime,"$error.reset('new')",json);Assert.Equal("new",error.Message);
    }
    private static object[] Entries(object hash)=>((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).Cast<object>().ToArray();
    private static IEnumerable<(object Owner,FieldInfo Field)> Fields(object value)
    {
        for(var type=value.GetType();type is not null;type=type.BaseType)
            foreach(var field in type.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))yield return (value,field);
    }

    private static void Run(RubyInterpreter runtime,string source,bool json) { using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute(); }
    private sealed class IdentityOptimizer:IPlanOptimizer {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
