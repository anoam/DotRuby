using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArraySortByTests
{
    public static IEnumerable<object[]> Cases()
    {
        const string case_basic = """
            [[],[3],[nil],[false],[3,1,2],['ccc','a','bb'],[2.5,1,1.5],[9223372036854775808,2,-9223372036854775809]].each do |a|
             puts 'case';r=a.sort_by {|x|x};puts r.class,r.length,r,r.equal?(a),a
             puts a.sort_by! {|x|x};puts a
            end
            begin;[].sort_by(1);rescue ArgumentError=>e;puts e.class,e.message;end
            begin;[].sort_by!(1);rescue ArgumentError=>e;puts e.class,e.message;end
            [0.0/0.0,nil,false,'x'].each {|v|begin;puts [v,1].sort_by {|x|x};rescue ArgumentError,NoMethodError=>e;puts e.class,e.message if v==nil;end}
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["basic", case_basic, "bfa86482274d7758bcb9c975550c1402fd9a58c33e012362a8cc6b37c4817759", json, optimize];
        const string case_captured_guard = """
            first=true
            r=[3,1,2].sort_by do |x|
             if first
             first=false
             class Integer
             def <=>(o);puts 'override';o-self;end
             end
             end
             x
            end
            puts r
            puts [3,1,2].sort_by {|x|x}
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["captured-guard", case_captured_guard, "7c7864f7757c8baf408649e3fd97105cce82fb7ab450307ee92ff881faf43e53", json, optimize];
        const string case_controls = """
            puts([3,2,1].sort_by {|x|break 77})
            puts([3,2,1].sort_by! {|x|break 78})
            puts([3,2,1].sort_by {|x|next 0-x})
            c=0;puts([3,2,1].sort_by! {|x|c+=1;redo if c==1;x});puts c
            def sorted_return;a=[3,2,1];a.sort_by! {|x|return 88};end
            puts sorted_return
            puts catch(:done) {[3,2,1].sort_by! {|x|throw :done,99}}
            a=[3,2,1];begin;a.sort_by! {|x|raise 'key error'};rescue RuntimeError=>e;puts e.message;end;puts a
            class Ensured
             include Enumerable
             def each;begin;yield 3;yield 2;ensure;puts 'each ensure';end;end
            end
            puts(Ensured.new.sort_by {|x|break 101})
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["controls", case_controls, "4b0c7a7abad31ed8b8f0819cc617e9ce284adcb50f8de2e26b812500c37cb8d7", json, optimize];
        const string case_default_edges = """
            class ArchDefaultEdges
             def size;1;end
             private :size
             def respond_to_missing?(name,priv);puts name;puts priv;42;end
             private :respond_to_missing?
            end
            a=ArchDefaultEdges.new
            puts a.respond_to?(:size)
            puts a.respond_to?(:size,false)
            puts a.respond_to?(:size,nil)
            puts a.respond_to?(:size,7)
            puts a.respond_to?("arch_unknown_edges")
            puts a.respond_to?("arch_unknown_edges",false)
            puts a.respond_to?("arch_unknown_edges",nil)
            puts a.respond_to?("arch_unknown_edges",7)
            puts a.respond_to?("UTF_8",true)
            puts a.respond_to?("US_ASCII",true)
            begin;puts a.respond_to?("\xff");rescue EncodingError=>e;puts e.message;end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["default-edges", case_default_edges, "062278122bd57b9d9fdfb94dfad7e7517f17a9ef28e1dd5cb2d3152ac7b89d3e", json, optimize];
        const string case_freeze = """
            $a=[3,1,2];a=$a;host_freeze_for_sort_by;e=a.sort_by!;puts e.size
            begin;a.sort_by! {|x|puts 'wrong block';x};rescue FrozenError=>e;puts e.class;end
            $a=[3,1,2];begin;$a.sort_by! {|x|host_freeze_for_sort_by;x};rescue FrozenError=>e;puts e.class;end;puts $a
            class ConvertedFreeze
             def to_ary;host_freeze_for_sort_by;[7,8];end
            end
            class Array
             def sort_by;ConvertedFreeze.new;end
            end
            $a=[3,1,2];puts $a.sort_by! {|x|x};puts true
            class Array
             def sort_by;host_freeze_for_sort_by;ConvertedFreeze.new;end
            end
            $a=[3,1,2];begin;$a.sort_by! {|x|x};rescue FrozenError=>e;puts e.class;end;puts $a
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["freeze", case_freeze, "3395003b01223234e678bc968812e24cfd3f45566e25f85fbacf876bdb1eadc7", json, optimize];
        const string case_generic = """
            class GenericKey
             def initialize(n,i);@n=n;@i=i;end
             def key;@n;end
             def id;@i;end
             def <=>(o);$trace<<"#{@i}:#{o.id}";@n<=>o.key;end
             private :<=>
            end
            [0,1,2,3,16,17,32,79,129].each do |n|
             a=[];i=0;n.times {a<<GenericKey.new((i+2)%3,i);i+=1};$trace=[]
             r=a.sort_by {|x|x};ids=[];r.each {|x|ids<<x.id};puts n,$trace.join(','),ids.join(',')
            end
            class MissingKey < BasicObject
             def method_missing(n,o);$trace<<n;0;end
             private :method_missing
            end
            $trace=[];a=MissingKey.new;b=MissingKey.new;r=[a,b].sort_by {|x|x};puts r[0].equal?(a),r[1].equal?(b),$trace
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["generic", case_generic, "74efd27a7342b03ad8e536f3996653f79ea86fb8846674b7a2e37c2772874419", json, optimize];
        const string case_guards = """
            class Integer
             def <=>(o);puts 'integer override';o-self;end
            end
            puts [3,1,2].sort_by {|x|x}
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["guards", case_guards, "f5846ad66e481f5ce7e0fe3b113cbd7ea8ea376c170a4f6dbd81f97f42032b15", json, optimize];
        const string case_identifier_metadata = """
            class ArchIdentifierRaw
             def respond_to_missing?(name,priv);42;end
             private :respond_to_missing?
            end
            a=ArchIdentifierRaw.new
            puts a.respond_to?("arch_later_sym",true)
            if false;:arch_later_sym;end
            puts a.respond_to?("arch_later_def",true)
            if false;def arch_later_def;0;end;end
            puts a.respond_to?("arch_later_local",true)
            if false;arch_later_local=0;end
            puts a.respond_to?("arch_later_call",true)
            if false;arch_later_call;end
            puts a.respond_to?("arch_ordinary_string",true)
            if false;"arch_ordinary_string";end
            s=:"arch_dynamic_#{42}"
            puts a.respond_to?(s,true)
            puts a.respond_to?("arch_dynamic_42",true)
            puts a.respond_to?(s,true)
            puts a.respond_to?("arch_dynamic_42",true)
            puts a.respond_to?(:sort_by,true)
            puts a.respond_to?("sort_by",true)
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["identifier-metadata", case_identifier_metadata, "7352a339f3c2f5528b80c851b2bd5dccc4e1db8f60cbece0c8b7c25889680595", json, optimize];
        const string case_keyword_arity = """
            class ByKeywordArity
             def one(a,flag:);raise 'body';end
             def many(a,b,x:,y:,z:3);raise 'body';end
             def rest(a,*r,x:,y:);raise 'body';end
            end
            k=ByKeywordArity.new
            begin;k.one(1,2);rescue ArgumentError=>e;puts e.message;end
            begin;k.one;rescue ArgumentError=>e;puts e.message;end
            begin;k.many(1);rescue ArgumentError=>e;puts e.message;end
            begin;k.many(1,2,3,x:1,y:2);rescue ArgumentError=>e;puts e.message;end
            begin;k.rest;rescue ArgumentError=>e;puts e.message;end
            begin;k.rest(x:1,y:2);rescue ArgumentError=>e;puts e.message;end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["keyword-arity", case_keyword_arity, "fb8afc2a610521ba0fe8e964b480742dbe3c41ca47e47f4f65acc6615251ce4b", json, optimize];
        const string case_keyword_ranges = """
            class ByKeywordRanges
             def range(a=1,b=2,x:,y:);raise 'body';end
             def post(a=1,b,x:);raise 'body';end
             def fixed(a,x:);raise 'body';end
            end
            k=ByKeywordRanges.new
            begin;k.range(1,2,3);rescue ArgumentError=>e;puts e.message;end
            begin;k.post;rescue ArgumentError=>e;puts e.message;end
            begin;k.fixed(1,2,x:1);rescue ArgumentError=>e;puts e.message;end
            kw={x:1};begin;k.fixed(1,2,**kw);rescue ArgumentError=>e;puts e.message;end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["keyword-ranges", case_keyword_ranges, "de7e2c20ad041e6d4acdb950487f6aef4f8b72f9b577fab6aaeb5df33cc7a9ca", json, optimize];
        const string case_live = """
            ['grow','clear','replace','recurse','error'].each do |action|
             a=[3,2,1];count=0
             begin
             r=a.sort_by! do |x|
             puts "key#{x}";count+=1
             if count==1
             if action=='grow';a<<0
             elsif action=='clear';a.clear
             elsif action=='replace';a.replace([9,8])
             elsif action=='recurse';puts a.sort_by {|v|v}
             elsif action=='error';a<<0;raise 'stop'
             end
             end
             x
             end
             puts r.equal?(a),r
             rescue RuntimeError=>e;puts e.message
             end
             puts 'source',a
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["live", case_live, "e23651335743e670018e18bc15fc3331be221424544fe706b9cabc9c0ec8fa26", json, optimize];
        const string case_name_conversion = """
            class ArchNameReceiver
             def respond_to_missing?(name,priv);puts name;puts priv;42;end
             private :respond_to_missing?
            end
            class ArchNamePrivate
             def to_str;puts 100;"size";end
             private :to_str
            end
            class ArchNameUnseen
             def to_str;puts 101;"arch_name_conversion_unseen";end
             private :to_str
            end
            class ArchNameNil
             def to_str;puts 102;nil;end
             private :to_str
            end
            class ArchNameWrong
             def to_str;puts 103;42;end
             private :to_str
            end
            class ArchNameMM
             def method_missing(n);puts n;"size";end
             private :method_missing
            end
            class ArchNameGate
             def respond_to?(n,p);puts n;puts p;false;end
             def to_str;puts 104;"size";end
             private :to_str
            end
            class ArchNameRtmFalse < ArchNameMM
             def respond_to_missing?(n,p);puts n;puts p;false;end
             private :respond_to_missing?
            end
            class ArchNameRtmTrue < ArchNameMM
             def respond_to_missing?(n,p);puts n;puts p;true;end
             private :respond_to_missing?
            end
            a=ArchNameReceiver.new
            [ArchNamePrivate.new,ArchNameUnseen.new,ArchNameNil.new,ArchNameWrong.new,ArchNameMM.new,ArchNameGate.new,ArchNameRtmFalse.new,ArchNameRtmTrue.new].each do |name|
             begin;puts a.respond_to?(name,true);rescue TypeError;puts 900;end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["name-conversion", case_name_conversion, "8f186046c3053f0e0a32d473bd86e954e5e545c558b889011bbb994109d89d1d", json, optimize];
        const string case_override = """
            class Array
             def sort_by;puts 'sort_by override';yield;yield 3,4;[8,7];end
             private :sort_by
             def replace(v);raise 'replace override';end
            end
            a=[3,2,1];r=a.sort_by! {|x|puts 'key',x;0};puts r.equal?(a),a
            class Conversion
             def to_ary;puts 'to_ary';[6,5];end
             private :to_ary
            end
            class Array
             def sort_by;Conversion.new;end
            end
            a=[3,2,1];puts a.sort_by! {|x|x}
            class Conversion
             def to_ary;nil;end
            end
            begin;[3,2,1].sort_by! {|x|x};rescue TypeError=>e;puts e.message;end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["override", case_override, "c3368072119b137722ecbbf92f9e2f64c25f4e245538f94bd6242528b282e6b0", json, optimize];
        const string case_packed = """
            class Packed
             include Enumerable
             def each;yield;yield 3;yield 2,4;yield [1,5];99;end
             private :each
            end
            trace=[];r=Packed.new.sort_by {|x|trace<<x;if x==nil;0;elsif x.class==Array;x[0];else;x;end};puts trace,r
            h={a:3,b:1,c:2};puts h.sort_by {|k,v|v}
            class << h
             def size;raise 'wrong size';end
            end
            puts h.sort_by {|k,v|v}
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["packed", case_packed, "ebc3a1c3123c8b24a0dab1f1d3cb4e9d0e12b6041efd9665e4bcc9134fd7bf75", json, optimize];
        const string case_keyword_yield = """
            def accept_sort_entry(positional = :missing, k: :missing)
              puts positional.class, k
            end

            $keyword = {k: 'keyword'}
            $positional = {k: 'positional'}
            class KeywordSortEntries
              include Enumerable
              def each
                $later = -> { yield **{} }
                yield **$keyword
                yield **{}
                yield nil
                yield $positional, **{}
                yield :pair, **$keyword
              end
              private :each
            end

            seen = []
            keys = [4, 2, 1, 3, 0]
            result = KeywordSortEntries.new.sort_by do |entry|
              accept_sort_entry(entry) if seen.empty?
              seen.concat([entry])
              keys[seen.size - 1]
            end
            puts seen[1].nil?, seen[2].nil?, seen[3].equal?($positional)
            puts result.size, result[0].equal?(seen[4]), result[0][0]
            accept_sort_entry(result[0][1])
            puts result[1].nil?, result[2].nil?, result[3].equal?($positional)
            accept_sort_entry(result[4])
            puts result[4].equal?(seen[0]), result[4].equal?($keyword), result[4][:k].equal?($keyword[:k])
            begin
              $later.call
            rescue RuntimeError => error
              puts seen[-1].nil?, error.message
            end

            array = []
            class << array
              def each
                yield **{}
                yield **$keyword
              end
              private :each
            end
            returned = array.sort_by! do |entry|
              puts entry.class
              entry.nil? ? 1 : 0
            end
            puts returned.equal?(array), array[1].nil?
            accept_sort_entry(array[0])
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["yielded-keyword-arguments", case_keyword_yield, "d0b0f7e0ac8842c42482f655ec0bec061b8ca00cd617634a2d2a3f80856fb40b", json, optimize];
        const string case_respond_defaults = """
            class ArchRespondRaw
             def initialize(v);@v=v;end
             def respond_to_missing?(name,priv);puts name;puts priv;@v;end
             private :respond_to_missing?
            end
            class ArchRespondSuper < ArchRespondRaw
             def respond_to?(name,priv);v=super;puts v;v;end
            end
            a=ArchRespondRaw.new(42);puts "answer0"
            puts a.respond_to?(:size,true)
            puts a.respond_to?("size",true)
            puts a.respond_to?(:arch_known_static,true)
            puts a.respond_to?("arch_known_static",true)
            puts a.respond_to?("arch_unseen_0_xx",true)
            puts a.respond_to?("arch_unseen_0_xx",true)
            a=ArchRespondSuper.new(42);puts a.respond_to?(:size,true)
            a=ArchRespondRaw.new(nil);puts "answer1"
            puts a.respond_to?(:size,true)
            puts a.respond_to?("size",true)
            puts a.respond_to?(:arch_known_static,true)
            puts a.respond_to?("arch_known_static",true)
            puts a.respond_to?("arch_unseen_1_xx",true)
            puts a.respond_to?("arch_unseen_1_xx",true)
            a=ArchRespondSuper.new(nil);puts a.respond_to?(:size,true)
            a=ArchRespondRaw.new(false);puts "answer2"
            puts a.respond_to?(:size,true)
            puts a.respond_to?("size",true)
            puts a.respond_to?(:arch_known_static,true)
            puts a.respond_to?("arch_known_static",true)
            puts a.respond_to?("arch_unseen_2_xx",true)
            puts a.respond_to?("arch_unseen_2_xx",true)
            a=ArchRespondSuper.new(false);puts a.respond_to?(:size,true)
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["respond-defaults", case_respond_defaults, "fdf96dead74c06dbdaf979f346055a5e83699159d25fafacffeebe382881b31c", json, optimize];
        const string case_retained_fulltail = """
            $once=false
            class ArchRetainedKey
             def initialize(n);@n=n;end
             def n;@n;end
             def <=>(other)
              if $once==false
               $once=true;i=0;while i<16;$retained.call([100+i,100+i]);i=i+1;end
              end
              @n<=>other.n
             end
            end
            a=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72,73,74,75,76,77,78,79,80,81,82,83,84,85,86,87,88,89,90,91,92,93,94,95,96,97,98,99,100,101,102,103,104,105,106,107,108,109,110,111,112,113,114,115,116,117,118,119,120,121,122,123,124,125,126,127,128,129,130,131,132,133,134,135,136,137,138,139,140,141,142,143,144,145,146,147,148,149,150,151,152,153,154,155,156,157,158,159,160,161,162,163,164,165,166,167,168,169,170,171,172,173,174,175,176,177,178,179,180,181,182,183,184,185,186,187,188,189,190,191,192,193,194,195,196,197,198,199]
            class << a
             def each
              $retained=->(x){yield x};i=0;while i<16;yield [16-i,i];i=i+1;end
             end
            end
            r=a.sort_by{|x|puts x[1];ArchRetainedKey.new(x[0])};puts 999;r.each{|x|puts x[1]}
            begin;$retained.call([200,200]);rescue RuntimeError=>e;puts e.message;end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["retained-fulltail", case_retained_fulltail, "441f0bd5f65298b92a000797893d4deed3446b65427faaef6452f8ff2f09a7f6", json, optimize];
        const string case_retained = """
            class Retained
             include Enumerable
             def each;[3,1,2].each {|x|yield x};$saved=->(x) {yield x};end
            end
            r=Retained.new.sort_by {|x|puts 'key',x;x};puts r
            begin;$saved.call(4);rescue RuntimeError=>e;puts e.message;end
            class ReenterKey
             def initialize(n);@n=n;end
             def key;@n;end
             def <=>(o);puts 'cmp';$saved.call(7);@n<=>o.key;end
            end
            begin;Retained.new.sort_by {|x|puts 'key',x;ReenterKey.new(x)};rescue RuntimeError=>e;puts e.message;end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["retained", case_retained, "dc54818b71b0aa2e00e2d27b6aca4986edece2b61430b9e707851b0cfa6a8e98", json, optimize];
        const string case_size_arity = """
            class ArchArity0;include Enumerable;def each;yield 1;end;def respond_to?();puts 900;true;end;private :respond_to?;def size;puts 901;:sized;end;private :size;end
            puts 0;begin;puts ArchArity0.new.sort_by.size;rescue ArgumentError=>e;puts e.message;end
            class ArchArity1;include Enumerable;def each;yield 1;end;def respond_to?(a,b,c);puts 900;true;end;private :respond_to?;def size;puts 901;:sized;end;private :size;end
            puts 1;begin;puts ArchArity1.new.sort_by.size;rescue ArgumentError=>e;puts e.message;end
            class ArchArity2;include Enumerable;def each;yield 1;end;def respond_to?(a=1);puts 900;true;end;private :respond_to?;def size;puts 901;:sized;end;private :size;end
            puts 2;begin;puts ArchArity2.new.sort_by.size;rescue ArgumentError=>e;puts e.message;end
            class ArchArity3;include Enumerable;def each;yield 1;end;def respond_to?(a,*b);puts 900;true;end;private :respond_to?;def size;puts 901;:sized;end;private :size;end
            puts 3;begin;puts ArchArity3.new.sort_by.size;rescue ArgumentError=>e;puts e.message;end
            class ArchArity4;include Enumerable;def each;yield 1;end;def respond_to?(a,flag: 1);puts 900;true;end;private :respond_to?;def size;puts 901;:sized;end;private :size;end
            puts 4;begin;puts ArchArity4.new.sort_by.size;rescue ArgumentError=>e;puts e.message;end
            class ArchArity5;include Enumerable;def each;yield 1;end;def respond_to?(a,flag:);puts 900;true;end;private :respond_to?;def size;puts 901;:sized;end;private :size;end
            puts 5;begin;puts ArchArity5.new.sort_by.size;rescue ArgumentError=>e;puts e.message;end
            class ArchArity6;include Enumerable;def each;yield 1;end;def respond_to?(*a,**b);puts 900;true;end;private :respond_to?;def size;puts 901;:sized;end;private :size;end
            puts 6;begin;puts ArchArity6.new.sort_by.size;rescue ArgumentError=>e;puts e.message;end
            class ArchArity7;include Enumerable;def each;yield 1;end;def respond_to?(a,b=1);puts 900;true;end;private :respond_to?;def size;puts 901;:sized;end;private :size;end
            puts 7;begin;puts ArchArity7.new.sort_by.size;rescue ArgumentError=>e;puts e.message;end
            class ArchMmDefault;include Enumerable;def each;yield 1;end;def method_missing(n);puts n;super;end;private :method_missing;end
            puts ArchMmDefault.new.sort_by.size
            class ArchMmTrue < ArchMmDefault;def respond_to_missing?(n,p);puts p;true;end;private :respond_to_missing?;end
            begin;puts ArchMmTrue.new.sort_by.size;rescue NoMethodError;puts 903;end
            class ArchMmNo < ArchMmDefault;def respond_to_missing?(n,p);puts p;false;end;private :respond_to_missing?;end
            puts ArchMmNo.new.sort_by.size
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["size-arity", case_size_arity, "52f9c285cb39df1617c0486c91da21453079da99a636df3b7aba6a0f86884960", json, optimize];
        const string case_size_errors = """
            class SizeErrors
             include Enumerable
             def each;end
             def method_missing(n);puts 'missing';raise NoMethodError,'custom missing';end
             private :method_missing
            end
            s=SizeErrors.new;e=s.sort_by;puts e.size
            class SizeErrors
             def respond_to_missing?(n,p);true;end
            end
            begin;puts e.size;rescue NoMethodError=>e;puts e.message;end
            class SizeErrors
             def respond_to?(n,p);true;end
            end
            begin;puts s.sort_by.size;rescue NoMethodError=>e;puts e.message;end
            class SizeErrors
             def respond_to?(a,b,c);raise 'unreachable';end
            end
            begin;puts s.sort_by.size;rescue ArgumentError=>e;puts e.message;end
            class SizeErrors
             def respond_to?;puts 'unreachable';end
            end
            begin;puts s.sort_by.size;rescue ArgumentError=>e;puts e.message;end
            class SizeErrors
             def respond_to?(n);puts 'one',n;true;end
             def size;42;end
            end
            puts s.sort_by.size
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["size-errors", case_size_errors, "dd2c82ba94b8cfe809dd0e05d754bade450f9b8ce162ebf2c6699bc5b97eaa85", json, optimize];
        const string case_size_hooks = """
            class SizeHooks
             include Enumerable
             def each;yield 1;end
             def method_missing(n);puts 'missing',n;17;end
             private :method_missing
            end
            s=SizeHooks.new;e=s.sort_by;puts e.size
            class SizeHooks
             def respond_to_missing?(n,p);puts 'rtm',n,p;false;end
             private :respond_to_missing?
            end
            puts e.size
            class SizeHooks
             def respond_to_missing?(n,p);puts 'rtm true',n,p;true;end
            end
            puts e.size
            class SizeHooks
             def respond_to?(n,p);puts 'rt',n,p;false;end
            end
            puts e.size
            class SizeHooks
             def respond_to?(n,p);puts 'rt super';super;end
            end
            puts e.size
            class SizeHooks
             def respond_to_missing?(n,p);puts 'rtm super';super;end
            end
            puts e.size
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["size-hooks", case_size_hooks, "33a9877f5ad1c10a0754284c12670ddf9493f2eaa67d683510b54a1f595a63aa", json, optimize];
        const string case_size = """
            class Sized
             include Enumerable
             def each;yield 3;yield 1;yield 2;end
            end
            s=Sized.new;e=s.sort_by;puts e.class,e.size,e.each.equal?(e)
            class Sized
             def size;puts 'size';'raw';end
             private :size
            end
            puts e.size;puts e.each {|v|v}
            c=e.each(7);puts c.size
            class Sized
             def size;[9];end
            end
            puts e.size
            class Array
             def size;puts 'array size';'raw';end
            end
            a=[3,1,2];puts a.sort_by.size,a.sort_by!.size
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["size", case_size, "e81a40f5b2073ca6047a1660734dd488a1dc8d363e5b8da091ef19e603a1be32", json, optimize];
        const string case_uniform = """
            class UniformItem
             def initialize(k,i);@k=k;@i=i;end
             def key;@k;end
             def id;@i;end
            end
            a=[];i=0;[].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '0-equal',ids.join(',')
            a=[];i=0;[].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '0-mod',ids.join(',')
            a=[];i=0;[].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '0-mixed',ids.join(',')
            a=[];i=0;[].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '0-reverse',ids.join(',')
            a=[];i=0;[].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '0-organ',ids.join(',')
            a=[];i=0;[].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '0-killer',ids.join(',')
            a=[];i=0;[0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '1-equal',ids.join(',')
            a=[];i=0;[2].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '1-mod',ids.join(',')
            a=[];i=0;[2].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '1-mixed',ids.join(',')
            a=[];i=0;[1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '1-reverse',ids.join(',')
            a=[];i=0;[0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '1-organ',ids.join(',')
            a=[];i=0;[0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '1-killer',ids.join(',')
            a=[];i=0;[0,0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '2-equal',ids.join(',')
            a=[];i=0;[2,3].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '2-mod',ids.join(',')
            a=[];i=0;[2,3.0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '2-mixed',ids.join(',')
            a=[];i=0;[2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '2-reverse',ids.join(',')
            a=[];i=0;[0,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '2-organ',ids.join(',')
            a=[];i=0;[1,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '2-killer',ids.join(',')
            a=[];i=0;[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '15-equal',ids.join(',')
            a=[];i=0;[2,3,4,0,1,2,3,4,0,1,2,3,4,0,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '15-mod',ids.join(',')
            a=[];i=0;[2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '15-mixed',ids.join(',')
            a=[];i=0;[15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '15-reverse',ids.join(',')
            a=[];i=0;[0,1,2,3,4,5,6,7,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '15-organ',ids.join(',')
            a=[];i=0;[1,3,5,7,9,11,13,0,2,4,6,8,10,12,14].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '15-killer',ids.join(',')
            a=[];i=0;[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '16-equal',ids.join(',')
            a=[];i=0;[2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '16-mod',ids.join(',')
            a=[];i=0;[2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '16-mixed',ids.join(',')
            a=[];i=0;[16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '16-reverse',ids.join(',')
            a=[];i=0;[0,1,2,3,4,5,6,7,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '16-organ',ids.join(',')
            a=[];i=0;[1,3,5,7,9,11,13,15,1,3,5,7,9,11,13,15].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '16-killer',ids.join(',')
            a=[];i=0;[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '17-equal',ids.join(',')
            a=[];i=0;[2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '17-mod',ids.join(',')
            a=[];i=0;[2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '17-mixed',ids.join(',')
            a=[];i=0;[17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '17-reverse',ids.join(',')
            a=[];i=0;[0,1,2,3,4,5,6,7,8,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '17-organ',ids.join(',')
            a=[];i=0;[1,3,5,7,9,11,13,15,0,2,4,6,8,10,12,14,16].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '17-killer',ids.join(',')
            a=[];i=0;[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '31-equal',ids.join(',')
            a=[];i=0;[2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '31-mod',ids.join(',')
            a=[];i=0;[2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '31-mixed',ids.join(',')
            a=[];i=0;[31,30,29,28,27,26,25,24,23,22,21,20,19,18,17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '31-reverse',ids.join(',')
            a=[];i=0;[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '31-organ',ids.join(',')
            a=[];i=0;[1,3,5,7,9,11,13,15,17,19,21,23,25,27,29,0,2,4,6,8,10,12,14,16,18,20,22,24,26,28,30].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '31-killer',ids.join(',')
            a=[];i=0;[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '32-equal',ids.join(',')
            a=[];i=0;[2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '32-mod',ids.join(',')
            a=[];i=0;[2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '32-mixed',ids.join(',')
            a=[];i=0;[32,31,30,29,28,27,26,25,24,23,22,21,20,19,18,17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '32-reverse',ids.join(',')
            a=[];i=0;[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '32-organ',ids.join(',')
            a=[];i=0;[1,3,5,7,9,11,13,15,17,19,21,23,25,27,29,31,1,3,5,7,9,11,13,15,17,19,21,23,25,27,29,31].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '32-killer',ids.join(',')
            a=[];i=0;[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '33-equal',ids.join(',')
            a=[];i=0;[2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '33-mod',ids.join(',')
            a=[];i=0;[2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '33-mixed',ids.join(',')
            a=[];i=0;[33,32,31,30,29,28,27,26,25,24,23,22,21,20,19,18,17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '33-reverse',ids.join(',')
            a=[];i=0;[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '33-organ',ids.join(',')
            a=[];i=0;[1,3,5,7,9,11,13,15,17,19,21,23,25,27,29,31,0,2,4,6,8,10,12,14,16,18,20,22,24,26,28,30,32].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '33-killer',ids.join(',')
            a=[];i=0;[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '65-equal',ids.join(',')
            a=[];i=0;[2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '65-mod',ids.join(',')
            a=[];i=0;[2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '65-mixed',ids.join(',')
            a=[];i=0;[65,64,63,62,61,60,59,58,57,56,55,54,53,52,51,50,49,48,47,46,45,44,43,42,41,40,39,38,37,36,35,34,33,32,31,30,29,28,27,26,25,24,23,22,21,20,19,18,17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '65-reverse',ids.join(',')
            a=[];i=0;[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,32,31,30,29,28,27,26,25,24,23,22,21,20,19,18,17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '65-organ',ids.join(',')
            a=[];i=0;[1,3,5,7,9,11,13,15,17,19,21,23,25,27,29,31,33,35,37,39,41,43,45,47,49,51,53,55,57,59,61,63,0,2,4,6,8,10,12,14,16,18,20,22,24,26,28,30,32,34,36,38,40,42,44,46,48,50,52,54,56,58,60,62,64].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '65-killer',ids.join(',')
            a=[];i=0;[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '129-equal',ids.join(',')
            a=[];i=0;[2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '129-mod',ids.join(',')
            a=[];i=0;[2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '129-mixed',ids.join(',')
            a=[];i=0;[129,128,127,126,125,124,123,122,121,120,119,118,117,116,115,114,113,112,111,110,109,108,107,106,105,104,103,102,101,100,99,98,97,96,95,94,93,92,91,90,89,88,87,86,85,84,83,82,81,80,79,78,77,76,75,74,73,72,71,70,69,68,67,66,65,64,63,62,61,60,59,58,57,56,55,54,53,52,51,50,49,48,47,46,45,44,43,42,41,40,39,38,37,36,35,34,33,32,31,30,29,28,27,26,25,24,23,22,21,20,19,18,17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '129-reverse',ids.join(',')
            a=[];i=0;[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,64,63,62,61,60,59,58,57,56,55,54,53,52,51,50,49,48,47,46,45,44,43,42,41,40,39,38,37,36,35,34,33,32,31,30,29,28,27,26,25,24,23,22,21,20,19,18,17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '129-organ',ids.join(',')
            a=[];i=0;[1,3,5,7,9,11,13,15,17,19,21,23,25,27,29,31,33,35,37,39,41,43,45,47,49,51,53,55,57,59,61,63,65,67,69,71,73,75,77,79,81,83,85,87,89,91,93,95,97,99,101,103,105,107,109,111,113,115,117,119,121,123,125,127,0,2,4,6,8,10,12,14,16,18,20,22,24,26,28,30,32,34,36,38,40,42,44,46,48,50,52,54,56,58,60,62,64,66,68,70,72,74,76,78,80,82,84,86,88,90,92,94,96,98,100,102,104,106,108,110,112,114,116,118,120,122,124,126,128].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '129-killer',ids.join(',')
            a=[];i=0;[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '257-equal',ids.join(',')
            a=[];i=0;[2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '257-mod',ids.join(',')
            a=[];i=0;[2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '257-mixed',ids.join(',')
            a=[];i=0;[257,256,255,254,253,252,251,250,249,248,247,246,245,244,243,242,241,240,239,238,237,236,235,234,233,232,231,230,229,228,227,226,225,224,223,222,221,220,219,218,217,216,215,214,213,212,211,210,209,208,207,206,205,204,203,202,201,200,199,198,197,196,195,194,193,192,191,190,189,188,187,186,185,184,183,182,181,180,179,178,177,176,175,174,173,172,171,170,169,168,167,166,165,164,163,162,161,160,159,158,157,156,155,154,153,152,151,150,149,148,147,146,145,144,143,142,141,140,139,138,137,136,135,134,133,132,131,130,129,128,127,126,125,124,123,122,121,120,119,118,117,116,115,114,113,112,111,110,109,108,107,106,105,104,103,102,101,100,99,98,97,96,95,94,93,92,91,90,89,88,87,86,85,84,83,82,81,80,79,78,77,76,75,74,73,72,71,70,69,68,67,66,65,64,63,62,61,60,59,58,57,56,55,54,53,52,51,50,49,48,47,46,45,44,43,42,41,40,39,38,37,36,35,34,33,32,31,30,29,28,27,26,25,24,23,22,21,20,19,18,17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '257-reverse',ids.join(',')
            a=[];i=0;[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72,73,74,75,76,77,78,79,80,81,82,83,84,85,86,87,88,89,90,91,92,93,94,95,96,97,98,99,100,101,102,103,104,105,106,107,108,109,110,111,112,113,114,115,116,117,118,119,120,121,122,123,124,125,126,127,128,128,127,126,125,124,123,122,121,120,119,118,117,116,115,114,113,112,111,110,109,108,107,106,105,104,103,102,101,100,99,98,97,96,95,94,93,92,91,90,89,88,87,86,85,84,83,82,81,80,79,78,77,76,75,74,73,72,71,70,69,68,67,66,65,64,63,62,61,60,59,58,57,56,55,54,53,52,51,50,49,48,47,46,45,44,43,42,41,40,39,38,37,36,35,34,33,32,31,30,29,28,27,26,25,24,23,22,21,20,19,18,17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '257-organ',ids.join(',')
            a=[];i=0;[1,3,5,7,9,11,13,15,17,19,21,23,25,27,29,31,33,35,37,39,41,43,45,47,49,51,53,55,57,59,61,63,65,67,69,71,73,75,77,79,81,83,85,87,89,91,93,95,97,99,101,103,105,107,109,111,113,115,117,119,121,123,125,127,129,131,133,135,137,139,141,143,145,147,149,151,153,155,157,159,161,163,165,167,169,171,173,175,177,179,181,183,185,187,189,191,193,195,197,199,201,203,205,207,209,211,213,215,217,219,221,223,225,227,229,231,233,235,237,239,241,243,245,247,249,251,253,255,0,2,4,6,8,10,12,14,16,18,20,22,24,26,28,30,32,34,36,38,40,42,44,46,48,50,52,54,56,58,60,62,64,66,68,70,72,74,76,78,80,82,84,86,88,90,92,94,96,98,100,102,104,106,108,110,112,114,116,118,120,122,124,126,128,130,132,134,136,138,140,142,144,146,148,150,152,154,156,158,160,162,164,166,168,170,172,174,176,178,180,182,184,186,188,190,192,194,196,198,200,202,204,206,208,210,212,214,216,218,220,222,224,226,228,230,232,234,236,238,240,242,244,246,248,250,252,254,256].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '257-killer',ids.join(',')
            a=[];i=0;[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '1025-equal',ids.join(',')
            a=[];i=0;[2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1,2,3,4,0,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '1025-mod',ids.join(',')
            a=[];i=0;[2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1,2.0,3,4.0,0,1.0,2,3.0,4,0.0,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '1025-mixed',ids.join(',')
            a=[];i=0;[1025,1024,1023,1022,1021,1020,1019,1018,1017,1016,1015,1014,1013,1012,1011,1010,1009,1008,1007,1006,1005,1004,1003,1002,1001,1000,999,998,997,996,995,994,993,992,991,990,989,988,987,986,985,984,983,982,981,980,979,978,977,976,975,974,973,972,971,970,969,968,967,966,965,964,963,962,961,960,959,958,957,956,955,954,953,952,951,950,949,948,947,946,945,944,943,942,941,940,939,938,937,936,935,934,933,932,931,930,929,928,927,926,925,924,923,922,921,920,919,918,917,916,915,914,913,912,911,910,909,908,907,906,905,904,903,902,901,900,899,898,897,896,895,894,893,892,891,890,889,888,887,886,885,884,883,882,881,880,879,878,877,876,875,874,873,872,871,870,869,868,867,866,865,864,863,862,861,860,859,858,857,856,855,854,853,852,851,850,849,848,847,846,845,844,843,842,841,840,839,838,837,836,835,834,833,832,831,830,829,828,827,826,825,824,823,822,821,820,819,818,817,816,815,814,813,812,811,810,809,808,807,806,805,804,803,802,801,800,799,798,797,796,795,794,793,792,791,790,789,788,787,786,785,784,783,782,781,780,779,778,777,776,775,774,773,772,771,770,769,768,767,766,765,764,763,762,761,760,759,758,757,756,755,754,753,752,751,750,749,748,747,746,745,744,743,742,741,740,739,738,737,736,735,734,733,732,731,730,729,728,727,726,725,724,723,722,721,720,719,718,717,716,715,714,713,712,711,710,709,708,707,706,705,704,703,702,701,700,699,698,697,696,695,694,693,692,691,690,689,688,687,686,685,684,683,682,681,680,679,678,677,676,675,674,673,672,671,670,669,668,667,666,665,664,663,662,661,660,659,658,657,656,655,654,653,652,651,650,649,648,647,646,645,644,643,642,641,640,639,638,637,636,635,634,633,632,631,630,629,628,627,626,625,624,623,622,621,620,619,618,617,616,615,614,613,612,611,610,609,608,607,606,605,604,603,602,601,600,599,598,597,596,595,594,593,592,591,590,589,588,587,586,585,584,583,582,581,580,579,578,577,576,575,574,573,572,571,570,569,568,567,566,565,564,563,562,561,560,559,558,557,556,555,554,553,552,551,550,549,548,547,546,545,544,543,542,541,540,539,538,537,536,535,534,533,532,531,530,529,528,527,526,525,524,523,522,521,520,519,518,517,516,515,514,513,512,511,510,509,508,507,506,505,504,503,502,501,500,499,498,497,496,495,494,493,492,491,490,489,488,487,486,485,484,483,482,481,480,479,478,477,476,475,474,473,472,471,470,469,468,467,466,465,464,463,462,461,460,459,458,457,456,455,454,453,452,451,450,449,448,447,446,445,444,443,442,441,440,439,438,437,436,435,434,433,432,431,430,429,428,427,426,425,424,423,422,421,420,419,418,417,416,415,414,413,412,411,410,409,408,407,406,405,404,403,402,401,400,399,398,397,396,395,394,393,392,391,390,389,388,387,386,385,384,383,382,381,380,379,378,377,376,375,374,373,372,371,370,369,368,367,366,365,364,363,362,361,360,359,358,357,356,355,354,353,352,351,350,349,348,347,346,345,344,343,342,341,340,339,338,337,336,335,334,333,332,331,330,329,328,327,326,325,324,323,322,321,320,319,318,317,316,315,314,313,312,311,310,309,308,307,306,305,304,303,302,301,300,299,298,297,296,295,294,293,292,291,290,289,288,287,286,285,284,283,282,281,280,279,278,277,276,275,274,273,272,271,270,269,268,267,266,265,264,263,262,261,260,259,258,257,256,255,254,253,252,251,250,249,248,247,246,245,244,243,242,241,240,239,238,237,236,235,234,233,232,231,230,229,228,227,226,225,224,223,222,221,220,219,218,217,216,215,214,213,212,211,210,209,208,207,206,205,204,203,202,201,200,199,198,197,196,195,194,193,192,191,190,189,188,187,186,185,184,183,182,181,180,179,178,177,176,175,174,173,172,171,170,169,168,167,166,165,164,163,162,161,160,159,158,157,156,155,154,153,152,151,150,149,148,147,146,145,144,143,142,141,140,139,138,137,136,135,134,133,132,131,130,129,128,127,126,125,124,123,122,121,120,119,118,117,116,115,114,113,112,111,110,109,108,107,106,105,104,103,102,101,100,99,98,97,96,95,94,93,92,91,90,89,88,87,86,85,84,83,82,81,80,79,78,77,76,75,74,73,72,71,70,69,68,67,66,65,64,63,62,61,60,59,58,57,56,55,54,53,52,51,50,49,48,47,46,45,44,43,42,41,40,39,38,37,36,35,34,33,32,31,30,29,28,27,26,25,24,23,22,21,20,19,18,17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '1025-reverse',ids.join(',')
            a=[];i=0;[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72,73,74,75,76,77,78,79,80,81,82,83,84,85,86,87,88,89,90,91,92,93,94,95,96,97,98,99,100,101,102,103,104,105,106,107,108,109,110,111,112,113,114,115,116,117,118,119,120,121,122,123,124,125,126,127,128,129,130,131,132,133,134,135,136,137,138,139,140,141,142,143,144,145,146,147,148,149,150,151,152,153,154,155,156,157,158,159,160,161,162,163,164,165,166,167,168,169,170,171,172,173,174,175,176,177,178,179,180,181,182,183,184,185,186,187,188,189,190,191,192,193,194,195,196,197,198,199,200,201,202,203,204,205,206,207,208,209,210,211,212,213,214,215,216,217,218,219,220,221,222,223,224,225,226,227,228,229,230,231,232,233,234,235,236,237,238,239,240,241,242,243,244,245,246,247,248,249,250,251,252,253,254,255,256,257,258,259,260,261,262,263,264,265,266,267,268,269,270,271,272,273,274,275,276,277,278,279,280,281,282,283,284,285,286,287,288,289,290,291,292,293,294,295,296,297,298,299,300,301,302,303,304,305,306,307,308,309,310,311,312,313,314,315,316,317,318,319,320,321,322,323,324,325,326,327,328,329,330,331,332,333,334,335,336,337,338,339,340,341,342,343,344,345,346,347,348,349,350,351,352,353,354,355,356,357,358,359,360,361,362,363,364,365,366,367,368,369,370,371,372,373,374,375,376,377,378,379,380,381,382,383,384,385,386,387,388,389,390,391,392,393,394,395,396,397,398,399,400,401,402,403,404,405,406,407,408,409,410,411,412,413,414,415,416,417,418,419,420,421,422,423,424,425,426,427,428,429,430,431,432,433,434,435,436,437,438,439,440,441,442,443,444,445,446,447,448,449,450,451,452,453,454,455,456,457,458,459,460,461,462,463,464,465,466,467,468,469,470,471,472,473,474,475,476,477,478,479,480,481,482,483,484,485,486,487,488,489,490,491,492,493,494,495,496,497,498,499,500,501,502,503,504,505,506,507,508,509,510,511,512,512,511,510,509,508,507,506,505,504,503,502,501,500,499,498,497,496,495,494,493,492,491,490,489,488,487,486,485,484,483,482,481,480,479,478,477,476,475,474,473,472,471,470,469,468,467,466,465,464,463,462,461,460,459,458,457,456,455,454,453,452,451,450,449,448,447,446,445,444,443,442,441,440,439,438,437,436,435,434,433,432,431,430,429,428,427,426,425,424,423,422,421,420,419,418,417,416,415,414,413,412,411,410,409,408,407,406,405,404,403,402,401,400,399,398,397,396,395,394,393,392,391,390,389,388,387,386,385,384,383,382,381,380,379,378,377,376,375,374,373,372,371,370,369,368,367,366,365,364,363,362,361,360,359,358,357,356,355,354,353,352,351,350,349,348,347,346,345,344,343,342,341,340,339,338,337,336,335,334,333,332,331,330,329,328,327,326,325,324,323,322,321,320,319,318,317,316,315,314,313,312,311,310,309,308,307,306,305,304,303,302,301,300,299,298,297,296,295,294,293,292,291,290,289,288,287,286,285,284,283,282,281,280,279,278,277,276,275,274,273,272,271,270,269,268,267,266,265,264,263,262,261,260,259,258,257,256,255,254,253,252,251,250,249,248,247,246,245,244,243,242,241,240,239,238,237,236,235,234,233,232,231,230,229,228,227,226,225,224,223,222,221,220,219,218,217,216,215,214,213,212,211,210,209,208,207,206,205,204,203,202,201,200,199,198,197,196,195,194,193,192,191,190,189,188,187,186,185,184,183,182,181,180,179,178,177,176,175,174,173,172,171,170,169,168,167,166,165,164,163,162,161,160,159,158,157,156,155,154,153,152,151,150,149,148,147,146,145,144,143,142,141,140,139,138,137,136,135,134,133,132,131,130,129,128,127,126,125,124,123,122,121,120,119,118,117,116,115,114,113,112,111,110,109,108,107,106,105,104,103,102,101,100,99,98,97,96,95,94,93,92,91,90,89,88,87,86,85,84,83,82,81,80,79,78,77,76,75,74,73,72,71,70,69,68,67,66,65,64,63,62,61,60,59,58,57,56,55,54,53,52,51,50,49,48,47,46,45,44,43,42,41,40,39,38,37,36,35,34,33,32,31,30,29,28,27,26,25,24,23,22,21,20,19,18,17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '1025-organ',ids.join(',')
            a=[];i=0;[1,3,5,7,9,11,13,15,17,19,21,23,25,27,29,31,33,35,37,39,41,43,45,47,49,51,53,55,57,59,61,63,65,67,69,71,73,75,77,79,81,83,85,87,89,91,93,95,97,99,101,103,105,107,109,111,113,115,117,119,121,123,125,127,129,131,133,135,137,139,141,143,145,147,149,151,153,155,157,159,161,163,165,167,169,171,173,175,177,179,181,183,185,187,189,191,193,195,197,199,201,203,205,207,209,211,213,215,217,219,221,223,225,227,229,231,233,235,237,239,241,243,245,247,249,251,253,255,257,259,261,263,265,267,269,271,273,275,277,279,281,283,285,287,289,291,293,295,297,299,301,303,305,307,309,311,313,315,317,319,321,323,325,327,329,331,333,335,337,339,341,343,345,347,349,351,353,355,357,359,361,363,365,367,369,371,373,375,377,379,381,383,385,387,389,391,393,395,397,399,401,403,405,407,409,411,413,415,417,419,421,423,425,427,429,431,433,435,437,439,441,443,445,447,449,451,453,455,457,459,461,463,465,467,469,471,473,475,477,479,481,483,485,487,489,491,493,495,497,499,501,503,505,507,509,511,513,515,517,519,521,523,525,527,529,531,533,535,537,539,541,543,545,547,549,551,553,555,557,559,561,563,565,567,569,571,573,575,577,579,581,583,585,587,589,591,593,595,597,599,601,603,605,607,609,611,613,615,617,619,621,623,625,627,629,631,633,635,637,639,641,643,645,647,649,651,653,655,657,659,661,663,665,667,669,671,673,675,677,679,681,683,685,687,689,691,693,695,697,699,701,703,705,707,709,711,713,715,717,719,721,723,725,727,729,731,733,735,737,739,741,743,745,747,749,751,753,755,757,759,761,763,765,767,769,771,773,775,777,779,781,783,785,787,789,791,793,795,797,799,801,803,805,807,809,811,813,815,817,819,821,823,825,827,829,831,833,835,837,839,841,843,845,847,849,851,853,855,857,859,861,863,865,867,869,871,873,875,877,879,881,883,885,887,889,891,893,895,897,899,901,903,905,907,909,911,913,915,917,919,921,923,925,927,929,931,933,935,937,939,941,943,945,947,949,951,953,955,957,959,961,963,965,967,969,971,973,975,977,979,981,983,985,987,989,991,993,995,997,999,1001,1003,1005,1007,1009,1011,1013,1015,1017,1019,1021,1023,0,2,4,6,8,10,12,14,16,18,20,22,24,26,28,30,32,34,36,38,40,42,44,46,48,50,52,54,56,58,60,62,64,66,68,70,72,74,76,78,80,82,84,86,88,90,92,94,96,98,100,102,104,106,108,110,112,114,116,118,120,122,124,126,128,130,132,134,136,138,140,142,144,146,148,150,152,154,156,158,160,162,164,166,168,170,172,174,176,178,180,182,184,186,188,190,192,194,196,198,200,202,204,206,208,210,212,214,216,218,220,222,224,226,228,230,232,234,236,238,240,242,244,246,248,250,252,254,256,258,260,262,264,266,268,270,272,274,276,278,280,282,284,286,288,290,292,294,296,298,300,302,304,306,308,310,312,314,316,318,320,322,324,326,328,330,332,334,336,338,340,342,344,346,348,350,352,354,356,358,360,362,364,366,368,370,372,374,376,378,380,382,384,386,388,390,392,394,396,398,400,402,404,406,408,410,412,414,416,418,420,422,424,426,428,430,432,434,436,438,440,442,444,446,448,450,452,454,456,458,460,462,464,466,468,470,472,474,476,478,480,482,484,486,488,490,492,494,496,498,500,502,504,506,508,510,512,514,516,518,520,522,524,526,528,530,532,534,536,538,540,542,544,546,548,550,552,554,556,558,560,562,564,566,568,570,572,574,576,578,580,582,584,586,588,590,592,594,596,598,600,602,604,606,608,610,612,614,616,618,620,622,624,626,628,630,632,634,636,638,640,642,644,646,648,650,652,654,656,658,660,662,664,666,668,670,672,674,676,678,680,682,684,686,688,690,692,694,696,698,700,702,704,706,708,710,712,714,716,718,720,722,724,726,728,730,732,734,736,738,740,742,744,746,748,750,752,754,756,758,760,762,764,766,768,770,772,774,776,778,780,782,784,786,788,790,792,794,796,798,800,802,804,806,808,810,812,814,816,818,820,822,824,826,828,830,832,834,836,838,840,842,844,846,848,850,852,854,856,858,860,862,864,866,868,870,872,874,876,878,880,882,884,886,888,890,892,894,896,898,900,902,904,906,908,910,912,914,916,918,920,922,924,926,928,930,932,934,936,938,940,942,944,946,948,950,952,954,956,958,960,962,964,966,968,970,972,974,976,978,980,982,984,986,988,990,992,994,996,998,1000,1002,1004,1006,1008,1010,1012,1014,1016,1018,1020,1022,1024].each {|k|a<<UniformItem.new(k,i);i+=1};r=a.sort_by {|x|x.key};ids=[];r.each {|x|ids<<x.id};puts '1025-killer',ids.join(',')
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["uniform", case_uniform, "d1ae14aebc78fa1f1b84f6102f5c6ee6970f64dd973bfe9f93d0a49ad07a6e27", json, optimize];
    }
    [Theory]
    [MemberData(nameof(Cases))]
    public void Native(string name, string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        if (name == "freeze") InstallFreeze(runtime);
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    [ThreadStatic] private static RubyInterpreter? freezeRuntime;
    private static T FreezeCallback<T>(T receiver, ReadOnlySpan<T> arguments)
    {
        foreach (var name in new[] { "$a" })
        {
            var target = Reference(Globals(freezeRuntime!)[name]!);
            target.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, true);
        }
        return receiver;
    }
    private static void InstallFreeze(RubyInterpreter runtime)
    {
        freezeRuntime = runtime;
        var objectClass = typeof(RubyInterpreter).GetField("objectClass", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        var define = objectClass.GetType().GetMethod("DefineMethod", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var assembly = typeof(RubyInterpreter).Assembly;
        var callback = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArraySortByTests).GetMethod(nameof(FreezeCallback), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass, ["host_freeze_for_sort_by", Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, callback], null)]);
    }
    private static IDictionary Globals(RubyInterpreter runtime) => (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BorrowedStorageSubclassAndReentryMetadata(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        void Run(string text) { using var code = runtime.PrepareBytecode(text, useJson: json); code.Execute(); }
        Run("class BySub < Array;end;$sub=BySub;$seed=[3,1,2]");
        var globals = Globals(runtime);
        var type = Reference(globals["$seed"]!).GetType();
        var buffer = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var owns = type.GetField("ownsBuffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var ctor = type.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Single();
        var value = globals["$seed"]!.GetType();
        var wrap = value.GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var count in new[] { 0, 1, 3 })
        {
            Run("$seed=[3,1,2]");
            var borrowed = (Array)buffer.GetValue(Reference(globals["$seed"]!))!;
            var before = borrowed.Cast<object>().ToArray();
            var target = ctor.Invoke([Reference(globals["$sub"]!), borrowed]);
            type.GetProperty("Count")!.SetValue(target, count);
            globals["$a"] = wrap.Invoke(null, [target]);
            Run("$r=$a.sort_by;$e=$a.sort_by!");
            Assert.Same(borrowed, buffer.GetValue(target));
            Assert.False((bool)owns.GetValue(target)!);
            Run("$r=$a.sort_by {|x|x}");
            Assert.Same(borrowed, buffer.GetValue(target));
            Assert.NotSame(target, Reference(globals["$r"]!));
            Run("$out=$a.sort_by! {|x|x}");
            Assert.Same(target, Reference(globals["$out"]!));
            Assert.NotSame(borrowed, buffer.GetValue(target));
            Assert.Equal(before, borrowed.Cast<object>().ToArray());
            Run("$class=$a.class");
            Assert.Same(Reference(globals["$sub"]!), Reference(globals["$class"]!));
            frozen.SetValue(target, true);
            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Select(f => (f, f.GetValue(target))).ToArray();
            Run("$enum=$a.sort_by!");
            Assert.Throws<RubyRaisedException>(() => Run("$a.sort_by! {|x|x}"));
            foreach (var (field, old) in fields) Assert.Equal(old, field.GetValue(target));
        }
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ParseTimeIdentifiersSurviveOptimizerRemovingSkippedExpressions(bool json)
    {
        var row = Cases().First(c => (string)c[0] == "identifier-metadata");
        using var output = new StringWriter { NewLine = "\n" };
        var optimizer = new RemoveSkippedIdentifiers();
        var runtime = new RubyInterpreter(output, optimizer);
        using var code = runtime.PrepareBytecode((string)row[1], useJson: json);
        code.Execute();
        Assert.True(optimizer.Removed >= 4);
        Assert.Equal((string)row[2], Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private sealed class RemoveSkippedIdentifiers : IPlanOptimizer
    {
        public int Removed { get; private set; }
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan)
        {
            if (plan.Body is not ExecutionPlan.Statements statements) return plan;
            Removed = statements.Body.Count(item => item is ExecutionPlan.Conditional);
            return plan with { Body = statements with { Body = statements.Body.Where(item => item is not ExecutionPlan.Conditional).ToArray() } };
        }
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
