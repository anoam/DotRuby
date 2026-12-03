using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArraySortBangTests
{
    public static IEnumerable<object[]> Cases()
    {
        const string aliases = """
            [78,79,80,129].each do |n|
             ['normal','raise','break','source-write','alias-write','clear','pop','shift','slice!'].each do |mode|
             a=[];i=n;n.times {a<<i;i-=1};calls=0;aliases=[];target=[]
             begin
              a.sort! do |x,y|
               calls+=1
               if calls==1
                aliases<<a[0,n];aliases<<a[1,n-1];aliases<<a[1,3];aliases<<a[1,4]
                aliases<<a.first(4);aliases<<a.last(4);aliases<<a.take(4);aliases<<a.drop(1)
                target.replace(a);aliases<<target
                other=[];other.replace(aliases[3]);aliases<<other
                literal=[0,0,0,0];literal.replace(aliases[3]);aliases<<literal
               end
               if calls==6
                puts 'visible';aliases.each {|v|puts v.join(',')}
                if mode=='raise';raise 'stop'
                elsif mode=='break';break 77
                elsif mode=='source-write';a[0]=900
                elsif mode=='alias-write';aliases[1][0]=901
                elsif mode=='clear';a.clear
                elsif mode=='pop';aliases<<a.pop(4)
                elsif mode=='shift';aliases<<a.shift(4)
                elsif mode=='slice!';aliases<<a.slice!(1,4)
                end
               end
               x<=>y
              end
             rescue RuntimeError=>e;puts e.message
             ensure
              puts n,mode,calls,a.join(',');aliases.each {|v|puts v.join(',')}
             end
             aliases[0][0]=902;puts 'after',a[0],aliases[1][0]
            end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["aliases", aliases, "5f4abfd970c3e83277a0e433657900764a68c448c1b043ae844ebf8d94e6864e", json, optimize];
        const string basic = """
            [[],[3],[nil],[false],[3,1,2],['c','a','b'],[2.5,1,1.5],[:c,:a,:b],[9223372036854775808,2,-9223372036854775809]].each do |a|
             puts 'case';r=a.sort!;puts r.class,r.length,r;puts r.equal?(a);puts a
             puts a.sort! {|x,y|y<=>x}
            end
            begin;[].sort!(1);rescue ArgumentError=>e;puts e.class,e.message;end
            begin;[].sort!(1,2) {|x,y|raise 'block'};rescue ArgumentError=>e;puts e.class,e.message;end
            [nil,false,true,'x',Object.new].each {|v|begin;[1,v].sort!;rescue ArgumentError,NoMethodError=>e;puts e.class;end}
            [0.0/0.0,1.5].each {|v|begin;[v,0.0/0.0].sort!;rescue ArgumentError=>e;puts e.class,e.message;end}
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["basic", basic, "69a267ea712532f20dea6d2291c1f40d0d9ce8aa6bc52f90012ad7d91d538512", json, optimize];
        const string boundary = """
            [2,16,17,77,78,79,80,128,129].each do |n|
             ['normal','raise','break','throw','clear','grow','replace','store','recurse','mutate-raise'].each do |action|
              a=[];i=n;n.times {a<<i;i-=1};calls=0;trace=[]
              puts n,action
              begin
               r=catch(:done) do
                a.sort! do |x,y|
                 trace<<"#{x}:#{y}";calls+=1
                 puts a.join(',') if calls==6
                 if calls==6
                  if action=='raise';raise 'stop'
                  elsif action=='break';break 77
                  elsif action=='throw';throw :done,88
                  elsif action=='clear';a.clear
                  elsif action=='grow';a<<0
                  elsif action=='replace';a.replace([9,8,7])
                  elsif action=='store';a[0]=1000
                  elsif action=='recurse';a.sort! {|l,r|r<=>l}
                  elsif action=='mutate-raise';a<<0;raise 'stop'
                  end
                 end
                 x<=>y
                end
               end
               puts r.equal?(a)
              rescue RuntimeError=>e;puts e.message
              ensure;puts 'ensure',a.join(',')
              end
              puts calls,trace.join(','),a.join(',')
             end
            end
            def bang_return(a)
             calls=0
             a.sort! {|x,y|calls+=1;return 55 if calls==6;x<=>y}
            ensure
             puts 'return ensure',a.join(',')
            end
            [78,79].each {|n|a=[];i=n;n.times {a<<i;i-=1};puts bang_return(a),a.join(',')}
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["boundary", boundary, "576d6b95e7c9ceb20d9a9aa80848572865ccb9030477fd4ac7c4ee7ea15ecaa0", json, optimize];
        const string capacity = """
            [4,8,18,38,78,79].each do |size|
             ['literal','compact','reverse','sort','rotate','plus','multiply','map','select','reject','flatten','min','max','values_at','transpose'].each do |factory|
              [4,8,18,38,78].each do |selected|
               b=[];size.times {b<<0}
               if factory=='literal';target=b
               elsif factory=='compact';target=b.compact
               elsif factory=='reverse';target=b.reverse
               elsif factory=='sort';target=b.sort
               elsif factory=='rotate';target=b.rotate
               elsif factory=='plus';target=b+[]
               elsif factory=='multiply';target=b*1
               elsif factory=='map';target=b.map {|v|v}
               elsif factory=='select';target=b.select {|v|false}
               elsif factory=='reject';target=b.reject {|v|false}
               elsif factory=='flatten';target=[b].flatten
               elsif factory=='min';target=b.min(size)
               elsif factory=='max';target=b.max(size)
               elsif factory=='values_at';target=b.values_at(0..size)
               elsif factory=='transpose';target=[b].transpose
               end
               a=[];i=79;79.times {a<<i;i-=1};calls=0
               a.sort! {|x,y|calls+=1;target.replace(a[0,selected]) if calls==1;x<=>y}
               puts size,factory,selected,target[0],target[-1]
              end
             end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["capacity", capacity, "13d9c6e502f672d1cf92952a018cc7b818ff5e0262b6d4b55a91a456ae86f6f9", json, optimize];
        const string controls = """
            puts([3,2,1].sort! {|x,y|break 77})
            puts([3,2,1].sort! {|x,y|next x<=>y})
            count=0;puts([3,2,1].sort! {|x,y|count+=1;redo if count==1;x<=>y});puts count
            begin;[3,2,1].sort! {|x,y|raise 'sort error'};rescue RuntimeError=>e;puts e.message;end
            def sort_return;[3,2,1].sort! {|x,y|return 88};end
            puts sort_return
            puts catch(:done) {[3,2,1].sort! {|x,y|throw :done,101}}
            [1,2,3,4,5,6].each do |stop|
             trace=[];calls=0;a=[6,5,4,3,2,1]
             begin;a.sort! {|x,y|trace<<"#{x}:#{y}";calls+=1;raise 'stop' if calls==stop;x<=>y};rescue RuntimeError=>e;puts e.message;end
             puts trace.join(','),a
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["controls", controls, "e4189156ae9a7048c5f08ee338772f45ac2a62002ac7d570bf3b389ebcc010dc", json, optimize];
        const string endpoints = """
            [2,78,79,80,129].each do |n|
             ['pop','pop0','pop4','popall','shift','shift0','shift4','shiftall','delete','clear'].each do |mode|
              ['normal','raise','break'].each do |exitmode|
               a=[];i=n;n.times {a<<i;i-=1};calls=0;v=nil
               begin
                a.sort! do |x,y|
                 calls+=1
                 if calls==1
                  if mode=='pop';v=a.pop
                  elsif mode=='pop0';v=a.pop(0)
                  elsif mode=='pop4';v=a.pop(4)
                  elsif mode=='popall';v=a.pop(n)
                  elsif mode=='shift';v=a.shift
                  elsif mode=='shift0';v=a.shift(0)
                  elsif mode=='shift4';v=a.shift(4)
                  elsif mode=='shiftall';v=a.shift(n)
                  elsif mode=='delete';v=a.delete_at(1)
                  elsif mode=='clear';v=a.clear
                  end
                 end
                 if calls==6 || n==2
                  raise 'stop' if exitmode=='raise'
                  break 77 if exitmode=='break'
                 end
                 x<=>y
                end
               rescue RuntimeError=>e;puts e.message
               ensure;puts n,mode,exitmode,calls,a.length,a.join(',');puts v
               end
              end
             end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["endpoints", endpoints, "cdc84b6cc71ab51004d6e3cd2441865350924b7caaea92d84658b8b9dc5169a5", json, optimize];
        const string float_left = """
            class SortConverted
             def <=>(o);puts 'converted cmp';$sortvalue;end
            end
            class SortRight
             def coerce(o);puts 'coerce';[SortConverted.new,self];end
             def <=>(o);puts 'right cmp';$sortvalue;end
             private :coerce
             private :<=>
            end
            class SortInt
             def initialize(n);@n=n;end
             def to_int;puts 'to_int';@n;end
             private :to_int
             def >(o);raise 'wrong >';end
             def <(o);raise 'wrong <';end
            end
            [-1,0,1,-0.9,0.9,1.9,2147483647,2147483648,-2147483649,9223372036854775808,nil,false,'x',SortInt.new(-1),SortInt.new(1),SortInt.new(nil)].each do |v|
             $sortvalue=v
             begin;r=[1.0,SortRight.new].sort!;puts r[0].class;rescue ArgumentError,TypeError,RangeError=>e;puts e.class,e.message;end
            end
            [1.5,2,9223372036854775808].each {|v|puts [1.0,v].sort!}
            class Float
             def <=>(o);puts 'float override';-1;end
            end
            puts [2.0,1.0].sort!
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["float-left", float_left, "7486058c145681e33214c46084b834b93f7b4fa6b50ce10cdbfb4db8b038137f", json, optimize];
        const string freeze_redefine = """
            class BangRedefCmp
             def <=>(o);0;end
            end
            class BangRedefRight
             def coerce(o);host_freeze_for_bang;$redefine.call;[BangRedefCmp.new,self];end
            end
            $redefine=->(){class Float;def <=>(o);raise 'late float guard';end;end}
            $a=[1.0,BangRedefRight.new]
            begin;$a.sort!;rescue FrozenError=>e;puts e.class,e.message=='array frozen during sort';end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["freeze-redefine", freeze_redefine, "d7d78db870ab1314f0bf8279d3b59e5484d0c48d0f601c0ae6be140c2af2c74d", json, optimize];
        const string freeze = """
            [[],[3],[3,1,2]].each do |a|
             $a=a;host_freeze_for_bang
             begin;a.sort! {|x,y|raise 'callback'};rescue FrozenError=>e;puts e.class,e.message;end
             begin;a.sort!(1);rescue ArgumentError=>e;puts e.class,e.message;end
            end
            class BangSign
             def >(o);puts '>';false;end
             def <(o);puts '<';false;end
            end
            class BangCmp
             def <=>(o);host_freeze_for_bang;$value;end
            end
            class BangCoerce
             def coerce(o);host_freeze_for_bang;[BangCmp.new,self];end
            end
            [2,78,79,80].each do |n|
             ['block','generic','float'].each do |kind|
              ['normal','nil','raise','break','sign'].each do |action|
               $a=[];i=n;n.times {$a<<i;i-=1};calls=0;$value=0
               if kind=='generic';$a=[BangCmp.new,BangCmp.new]
               elsif kind=='float';$a=[1.0,BangCoerce.new]
               end
               puts n,kind,action
               begin
                if kind=='block'
                 r=$a.sort! do |x,y|
                  calls+=1
                  if calls==6 || n==2
                   host_freeze_for_bang
                   if action=='nil';next nil
                   elsif action=='raise';raise 'stop'
                   elsif action=='break';break 77
                   elsif action=='sign';next BangSign.new
                   end
                  end
                  x<=>y
                 end
                else
                 $value=nil if action=='nil'
                 $value=BangSign.new if action=='sign'
                 r=$a.sort!
                end
                puts 'result',r.equal?($a)
               rescue FrozenError,ArgumentError,TypeError,RuntimeError=>e
                puts e.class
                puts e.message if kind=='block'
               ensure
                puts 'ensure',$a.length
                puts $a.join(',') if kind=='block'
               end
              end
             end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["freeze", freeze, "ca37d06e76738c3269ed198a2c603314a42583afd92d11631965028830516180", json, optimize];
        const string guards = """
            a='b';b='a'
            class << a
             def <=>(o);puts 'singleton cmp';-1;end
             private :<=>
            end
            puts [a,b].sort!
            class Integer
             def <=>(o);puts 'integer cmp';o-self;end
             private :<=>
            end
            puts [3,1,2].sort!
            class String
             def <=>(o);puts 'string cmp';-1;end
             private :<=>
            end
            puts ['b','a'].sort!
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["guards", guards, "cbf0d54def25ea0fe284591d35323a455b61a5298c22e130b895cf7e286d621c", json, optimize];
        const string noops = """
            [78,79,129].each do |n|
             ['push','unshift','rotate','reverse','compact','fillzero','fillnegative','fillfar','deletebad','slicebad','slicezero','splicezero','select','keep','reject','flatten'].each do |action|
              a=[];i=n;n.times {a<<i;i-=1};calls=0
              begin
               a.sort! do |x,y|
                calls+=1
                if calls==1
                 if action=='push';a.push
                 elsif action=='unshift';a.unshift
                 elsif action=='rotate';a.rotate!(0)
                 elsif action=='reverse';a.pop(n-1);a.reverse!
                 elsif action=='compact';a.compact!
                 elsif action=='fillzero';a.fill(9,0,0)
                 elsif action=='fillnegative';a.fill(9,0,-1)
                 elsif action=='fillfar';a.fill(9,n+2,0)
                 elsif action=='deletebad';a.delete_at(n+1)
                 elsif action=='slicebad';a.slice!(n+1,0)
                 elsif action=='slicezero';a.slice!(0,0)
                 elsif action=='splicezero';a[0,0]=[]
                 elsif action=='select';a.select! {|v|true}
                 elsif action=='keep';a.keep_if {|v|true}
                 elsif action=='reject';a.reject! {|v|false}
                 elsif action=='flatten';a.flatten!
                 end
                end
                raise 'stop' if calls==6
                x<=>y
               end
              rescue RuntimeError=>e;puts e.message
              ensure;puts n,action,calls,a.length,a.join(',')
              end
             end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["noops", noops, "45118b6ff3eac8dd01122164da262133d5b8caf8a7918db29182e1e97f7edae9", json, optimize];
        const string order = """
            class SortItem
             def initialize(k,i);@k=k;@i=i;end
             def key;@k;end
             def id;@i;end
             def <=>(o);$trace<<"#{@i}:#{o.id}";@k<=>o.key;end
             private :<=>
            end
            [0,1,2,3,4,7,8,78,79,128,129].each do |n|
             a=[];i=0;n.times {a<<SortItem.new((i+2)%3,i);i+=1}
             [false,true].each do |block|
              $trace=[]
              if block;r=a.sort! {|x,y|$trace<<"#{x.id}:#{y.id}";x.key<=>y.key};else;r=a.sort!;end
              ids=[];r.each {|x|ids<<x.id};puts n,block,$trace.join(','),ids.join(',')
             end
            end
            [false,true].each do |cycle|
             trace=[];calls=0;r=[0,1,2,3,4,5,6].sort! do |x,y|
             trace<<"#{x}:#{y}";calls+=1
             if cycle;(x-y)%3-1;else;calls%3-1;end
             end
             puts trace.join(','),r
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["order", order, "1375e5c5c402a1de6813cfd185cd923ff8cf4b4973af45822ed932a715e3b182", json, optimize];
        const string patterns = """
            [78,79,129].each do |n|
             a=[];i=n;n.times {a<<i;i-=1};calls=0;r=nil;l=nil;t=nil
             a.sort! do |x,y|
              calls+=1
              if calls==1
               case a
               in [*rest];r=rest
               end
               case a
               in [*left,40,*right];l=left;t=right
               end
              end
              x<=>y
             end
             puts n,r.length,r.join(','),l.length,l.join(','),t.length,t.join(',')
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["patterns", patterns, "716d0f6239a13e9351fb960d183e1eb1ed024259bb9a8f5dcb59281e0974e8c1", json, optimize];
        const string payload = """
            class BangItem
             def initialize(n);@n=n;end
             def id;@n;end
             def change;@n=0;end
             def <=>(o);$a[0].change;@n<=>o.id;end
            end
            $a=[BangItem.new(3),BangItem.new(1),BangItem.new(2)];r=$a.sort!;puts r.equal?($a);$a.each {|v|puts v.id}
            class Array
             def sort;raise 'public sort';end
             def each;raise 'public each';end
            end
            a=[3,1,2];puts a.sort!.equal?(a);puts a
            module BangAbove
             def sort!;puts 'above';super;end
            end
            class Array;prepend BangAbove;end
            puts [3,1,2].sort!
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["payload", payload, "2842ac86e3862756a5ca67997f74fb240f175aa13d99593a25437eb085d12d0f", json, optimize];
        const string post_second_sort = """
            [78,79,129].each do |n|
             a=[];i=n;n.times {a<<i;i-=1};b=nil
             a.sort! {|x,y|b=a[0,n] if b==nil;x<=>y}
             a.reverse!;puts 'reversed',n,b.join(',')
             calls=0;a.sort! {|x,y|calls+=1;puts b.join(',') if calls==6;x<=>y}
             puts 'sorted',a.length,b.length,b.join(',')
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["post-second-sort", post_second_sort, "18d3c24471d29aaaad476aa41b00acb6eb918d390b79764fadf4ad5bf821cfd7", json, optimize];
        const string review_callrest = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def leadrest(a,b,c,d,e,f,g,*rest);rest;end
            def optrest(a=0,b=0,*rest);rest;end
            [4,8,18,38].each do |selected|
            target=leadrest(0,1,2,3,4,5,6,*make(3));a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "lead-prefix7-splat3";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=leadrest(0,1,2,*make(7));a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "lead-prefix3-splat7";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=optrest(1,*make(8),2);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "opt-prefix-splat-tail";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=leadrest(*[0,1,2,3,4,5,6,7,8,9]);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "lead-literal-splat";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=leadrest(*([0,1,2,3,4,5,6,7,8,9]));a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "lead-wrapped-literal-splat";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=leadrest(0,1,2,*[3,4,5,6,7,8,9]);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "lead-fixed-prefix-literal-splat";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=leadrest(0,1,2,*([3,4,5,6,7,8,9]));a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "lead-fixed-prefix-wrapped-literal";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=leadrest(*[*[0,1,2,3,4,5,6,7,8,9]]);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "lead-nestedliteral-splat";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=leadrest(*make(3),*make(7));a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "lead-multiple-splat";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=leadrest(*[0,1,2],*make(7));a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "lead-prefix-literal-runtime";puts selected;puts target[0];puts target[-1]
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-callrest", review_callrest, "a58d264b194dd0f5599939d59ab13a61832c50cf6009905a24dad8fd57926c56", json, optimize];
        const string review_capacity = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[];c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 0;puts "literal";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[].compact;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 0;puts "compact";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[].reverse;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 0;puts "reverse";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[].sort;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 0;puts "sort";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2];c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 3;puts "literal";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2].compact;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 3;puts "compact";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2].reverse;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 3;puts "reverse";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2].sort;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 3;puts "sort";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3];c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 4;puts "literal";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3].compact;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 4;puts "compact";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3].reverse;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 4;puts "reverse";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3].sort;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 4;puts "sort";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7];c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 8;puts "literal";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7].compact;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 8;puts "compact";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7].reverse;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 8;puts "reverse";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7].sort;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 8;puts "sort";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17];c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 18;puts "literal";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17].compact;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 18;puts "compact";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17].reverse;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 18;puts "reverse";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17].sort;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 18;puts "sort";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37];c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 38;puts "literal";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37].compact;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 38;puts "compact";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37].reverse;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 38;puts "reverse";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37].sort;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 38;puts "sort";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72,73,74,75,76,77];c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 78;puts "literal";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72,73,74,75,76,77].compact;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 78;puts "compact";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72,73,74,75,76,77].reverse;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 78;puts "reverse";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72,73,74,75,76,77].sort;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 78;puts "sort";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72,73,74,75,76,77,78];c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 79;puts "literal";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72,73,74,75,76,77,78].compact;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 79;puts "compact";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72,73,74,75,76,77,78].reverse;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 79;puts "reverse";puts selected;puts target[0];puts target[-1]
            end
            [3,4,8,18,38,78].each do |selected|
            a=make(79);target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72,73,74,75,76,77,78].sort;c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts 79;puts "sort";puts selected;puts target[0];puts target[-1]
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-capacity", review_capacity, "7570e7a60920c1f106049c0feda39cded8a07d422d6c0653312e76bea8923848", json, optimize];
        const string review_factories = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            [4,8,18,38,78].each do |selected|
            target="abcdefghijklmnopqr".bytes;a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "bytes";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target="ééééééééé".chars;a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "chars";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target="ééééééééé".codepoints;a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "codepoints";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target="ééééééééé".split("");a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "split-empty";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target="a b c d e f g h i".split;a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "split-spaces";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target="a,b,c,d,e,f,g,h,i".split(",");a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "split-comma";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target={0=>0,1=>1,2=>2,3=>3,4=>4,5=>5,6=>6,7=>7,8=>8,9=>9,10=>10,11=>11,12=>12,13=>13,14=>14,15=>15,16=>16,17=>17}.keys;a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "hash-keys";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target={0=>0,1=>1,2=>2,3=>3,4=>4,5=>5,6=>6,7=>7,8=>8,9=>9,10=>10,11=>11,12=>12,13=>13,14=>14,15=>15,16=>16,17=>17}.values;a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "hash-values";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target={0=>0,1=>1,2=>2,3=>3,4=>4,5=>5,6=>6,7=>7,8=>8,9=>9,10=>10,11=>11,12=>12,13=>13,14=>14,15=>15,16=>16,17=>17}.to_a;a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "hash-to-a";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target={0=>0,1=>1,2=>2,3=>3,4=>4,5=>5,6=>6,7=>7,8=>8,9=>9,10=>10,11=>11,12=>12,13=>13,14=>14,15=>15,16=>16,17=>17}.values_at(0,1,2,3,4,5,6,7,8);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "hash-values-at";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target={0=>0,1=>1,2=>2,3=>3,4=>4,5=>5,6=>6,7=>7,8=>8,9=>9,10=>10,11=>11,12=>12,13=>13,14=>14,15=>15,16=>16,17=>17}.fetch_values(0,1,2,3,4,5,6,7,8);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "hash-fetch-values";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=make(79).min(1);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "min1";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=make(79).min(3);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "min3";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=make(79).min(19);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "min19";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=make(79).min(20);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "min20";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=make(79).max(3);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "max3";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=[[1,2,3,4],[5,6,7,8],[9,10,11,12],[13,14,15,16]].flatten;a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "flatten";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=make(18).flatten;a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "flatten-flat";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=make(18).flatten(0);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "flatten-zero";puts selected;puts target[0];puts target[-1]
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-factories", review_factories, "2eddfe512c1a07da6fc1d3db9fe6f725f4e9455516d2b4eb13ae4763a891ef93", json, optimize];
        const string review_nativegroups = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def dump(a);puts a.length;i=0;while i<a.length;puts a[i];i=i+1;end;end
            [0,1,2,3].each do |mode|
            a=make(79);pre=a[0,4]
            if mode==0;pre.clear;end
            if mode==1;pre.replace([]);end
            if mode==2;pre[0]=903;end
            if mode==3;pre.sort!;end
            saved=nil;a.sort! do |x,y|if saved==nil;saved=a[0,79];end;x<=>y;end
            a.unshift(901);puts mode;dump(a);dump(saved)
            end
            [0,1,2,3,4,5].each do |mode|
            a=make(79);pre=a[0,4]
            if mode==1;a.rotate!(0);end
            if mode==2;a.compact!;end
            if mode==3;a.fill(0,0,0);end
            if mode==4;a.fill(0,0,-1);end
            if mode==5;a.push;end
            a.clear;i=79;while i>0;a<<i;i=i-1;end
            saved=nil;a.sort! do |x,y|if saved==nil;saved=a[0,79];end;x<=>y;end
            a.unshift(901);puts mode;dump(a);dump(saved)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-nativegroups", review_nativegroups, "7b940ba6c5dcd808eaa4cd8a42c6d0e1cd1d5fd1b927166dc45e863eb9b5c4f5", json, optimize];
        const string review_packed = """
            class PackedEntries
            include Enumerable
            def each;yield 1,2,3,4;yield 5,6,7,8;end
            end
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            [0,1,2].each do |mode|
            [4,8,18].each do |selected|
            entry=PackedEntries.new
            if mode==0;target=entry.find{|x|true};end
            if mode==1;target=entry.detect{|x|true};end
            if mode==2;target=entry.minmax{|x,y|x[0]<=>y[0]}[0];end
            a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts mode;puts selected;puts target[0];puts target[-1]
            end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-packed", review_packed, "df4d077a78489e134f33fea5b6652cc6dd106b0c16b430835781c36b0a542a76", json, optimize];
        const string review_patternmutation = """
            class ClearingPattern
            class << self
            def ===(value);$pattern_array.clear;true;end
            end
            end
            class ShrinkingPattern
            class << self
            def ===(value);$pattern_array.replace([901,902]);true;end
            end
            end
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            [78,79].each do |n|
            [0,1].each do |mode|
            $pattern_array=make(n);c=0;r=903
            $pattern_array.sort! do |x,y|
            c=c+1
            if c==1
            if mode==0
            case $pattern_array
            in [ClearingPattern,*rest];r=rest
            end
            else
            case $pattern_array
            in [ShrinkingPattern,*rest];r=rest
            end
            end
            puts $pattern_array.length;puts r==nil;if mode==1;puts r.length;puts r[0];end
            end
            x<=>y
            end
            puts n;puts mode;puts $pattern_array.length
            end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-patternmutation", review_patternmutation, "d554cfc35397fc57d2069c5bba0e232318f42924f94240d2ad8aa521622f0628", json, optimize];
        const string review_postcommit_alias_slice_write = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts n
            r=b[0,4];a[0]=901;head(a);head(b);head(r)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-alias-slice-write", review_postcommit_alias_slice_write, "332904c39463df0a6efe2d89840e8a862218fd0008426423aa480b3657795d93", json, optimize];
        const string review_postcommit_delete_at = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts n
            v=a.delete_at(2);puts v;head(a);head(b);head(off)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-delete-at", review_postcommit_delete_at, "8d118a48e3d0467b1201e0a1056dd784298f365f2dc571c0e7ad902294df2706", json, optimize];
        const string review_postcommit_offset_slice_write = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts n
            r=off[1,4];a[2]=901;head(a);head(b);head(r)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-offset-slice-write", review_postcommit_offset_slice_write, "27a887fa35d0b158c63a0464ea7befdda12e8196e32d40992c8c84dadb8e3472", json, optimize];
        const string review_postcommit_phases = """
            [79,129].each do |n|
             ['pop','shift','shift-write','alias-compact','alias-slice','new-source-slice'].each do |op|
             a=[];n.times{|i|a<<n-i};b=nil;c=0;a.sort!{|x,y|c=c+1;b=a[0,n] if c==1;x<=>y};puts n;puts op
             if op=='pop';a.pop;puts b[-1];puts a.length;end
             if op=='shift';a.shift;puts b[0];puts a[0];end
             if op=='shift-write';a.shift;a[0]=999;puts b[0];puts b[1];end
             if op=='alias-compact';b.compact!;a[0]=999;puts b[0];end
             if op=='alias-slice';d=b[0,n];a[0]=999;puts d[0];end
             if op=='new-source-slice';d=a[0,n];a[0]=999;puts b[0];puts d[0];end
             end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-phases", review_postcommit_phases, "3bb405b3867ebee65e82e5331a7befcaf06a7e382975ce248966de980ed4b4a5", json, optimize];
        const string review_postcommit_pop_count_share = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts n
            r=a.pop(4);head(a);head(b);head(r);a[0]=901;head(b);head(r)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-pop-count-share", review_postcommit_pop_count_share, "5171fb3cddda282d2dd57030ecd72563bf43fb4079b987c6cdc3613b2ed9629c", json, optimize];
        const string review_postcommit_pop_count_small = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts n
            r=a.pop(2);head(a);head(b);head(r);a[0]=901;head(b)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-pop-count-small", review_postcommit_pop_count_small, "f3395e4229a2100e5e8d676b448c57cb6cf2ae2321de0dfb6abbe4ebeef7a387", json, optimize];
        const string review_postcommit_pop_one = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts n
            v=a.pop;puts v;head(a);head(b);a[0]=901;head(b)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-pop-one", review_postcommit_pop_one, "d6aa1e4ab82d63ee93b3d3ba694f7fcc7a3e6d38afa0c28d3af3c0c4a2b52deb", json, optimize];
        const string review_postcommit_reverse = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts n
            a.reverse!;head(a);head(b);head(off)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-reverse", review_postcommit_reverse, "c585f50a7ce75843836a1ed97ce6e5212d31cd9d4d7bc40a064b3714822fcd9a", json, optimize];
        const string review_postcommit_rotate_zero = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts n
            a.rotate!(0);a[0]=901;head(a);head(b)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-rotate-zero", review_postcommit_rotate_zero, "87378003dbebb1253d23b3c8f0467057e5dd849a831c3ae2f3541f65665bab44", json, optimize];
        const string review_postcommit_scalar = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts n
            a[0]=901;a[1]=902;head(a);head(b);head(off);b[2]=903;head(a);head(b);head(off)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-scalar", review_postcommit_scalar, "b976f3ad2a6ae51f32179a5434059cf6832a1fc0ec2aa68300075de54a4823f6", json, optimize];
        const string review_postcommit_shift_count_share = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts n
            r=a.shift(4);head(a);head(b);head(off);head(r);a[0]=901;head(b);head(r)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-shift-count-share", review_postcommit_shift_count_share, "6e8741ded5615d2c72039e229a827bdcab77bb0b4850326263b3b61a199b8e27", json, optimize];
        const string review_postcommit_shift_count_small = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts n
            r=a.shift(2);head(a);head(b);head(off);head(r);a[0]=901;head(b)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-shift-count-small", review_postcommit_shift_count_small, "3ec3764415b7cd8941666c943912bce6181122a61aa551840094a87eb9ff65be", json, optimize];
        const string review_postcommit_shift_one = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts n
            v=a.shift;puts v;head(a);head(b);head(off);a[0]=901;head(b)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-shift-one", review_postcommit_shift_one, "09a9eb8b3ef5f15cedd60bf20adcf9e5943e3496401db704ee3466fd76b5c570", json, optimize];
        const string review_postcommit_slice_then_write = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts n
            r=a[0,4];a[0]=901;head(a);head(b);head(r)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-slice-then-write", review_postcommit_slice_then_write, "d49c0ebd9e04878c47003bd86793116a2890ccff5ea575506f4ca034fada6e18", json, optimize];
        const string review_postcommit_source_write = """
            2.times do
            [78,79,129].each do |n|
             a=[];n.times{|i|a<<n-i};b=nil;off=nil;c=0;a.sort!{|x,y|c=c+1;if c==1;b=a[0,n];off=a[1,n-1];end;x<=>y};puts n;puts b[0];a[0]=999;puts b[0];a[1]=777;puts off[0];b[2]=888;puts a[2];puts off[1]
            end
            
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-source-write", review_postcommit_source_write, "be3a3e3cf5f442ec145e4e956014208faec25d6c2924c84902775656dac0b994", json, optimize];
        const string review_postcommit_spare = """
            [79,129].each do |n|
             a=[];n.times{|i|a<<n-i};b=nil;c=0;a.sort!{|x,y|c=c+1;b=a[0,n] if c==1;x<=>y};a<<123;a[0]=999;puts n;puts b[0];puts a.length;puts b.length
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-spare", review_postcommit_spare, "56d34f759469482be9e0899cd7c4486e6a1a1912d7214c810982bbe666b0cfc6", json, optimize];
        const string review_postcommit_splice = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts n
            a[1,2]=[901,902];head(a);head(b);head(off)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postcommit-splice", review_postcommit_splice, "8a8a13f669ae9dc68c8c35f36d1c566df8a2db60e86adb75df7c02bccb6a98e9", json, optimize];
        const string review_postgroups = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            [79,129].each do |n|
            [0,1,2,3,4,5].each do |mode|
            a=make(n);b=nil
            a.sort! do |x,y|if b==nil;b=a[0,n];end;x<=>y;end
            c=a[0,n]
            if mode==0;c[0]=903;end
            if mode==1;c.clear;end
            if mode==2;c.replace([903]);end
            if mode==3;c.pop(n);end
            if mode==4;c.pop(n);c.sort!;end
            if mode==5;c.sort!{|x,y|y<=>x};end
            a[0]=901
            puts n;puts mode;puts a[0];puts b[0];puts c.length;puts c[0]
            end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postgroups", review_postgroups, "6e574c81a8759c24c35519d7347010a2f64c3294ad18118f1856b850302673a3", json, optimize];
        const string review_postmore = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[2];puts a[-2];puts a[-1];end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts "compact";puts n
            a[1]=nil;a.compact!;head(a);head(b);head(off)
            end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts "delete";puts n
            a.delete(2);head(a);head(b);head(off)
            end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts "delete-if";puts n
            a.delete_if{|x|x==2};head(a);head(b);head(off)
            end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts "keep-if";puts n
            a.keep_if{|x|x!=2};head(a);head(b);head(off)
            end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts "fill";puts n
            a.fill(901,1,2);head(a);head(b);head(off)
            end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts "splice-shrink";puts n
            a[1,2]=[];head(a);head(b);head(off)
            end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts "rotate";puts n
            a.rotate!(1);head(a);head(b);head(off)
            end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts "shift-write-reverse";puts n
            a.shift;a[0]=901;a.reverse!;head(a);head(b);head(off)
            end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts "pop-append";puts n
            a.pop;a<<901;head(a);head(b);head(off)
            end
            [79,129].each do |n|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            puts "shift-append";puts n
            a.shift;a<<901;head(a);head(b);head(off)
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postmore", review_postmore, "7f3572cce6a84d18fb7edde4063a3fa34b95af506fd2a50642096a8dc934aee2", json, optimize];
        const string review_postoffset = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def dump(a);puts a.length;i=0;while i<a.length;puts a[i];i=i+1;end;end
            [79,129].each do |n|
            [0,1,2,3].each do |mode|
            a=make(n);b=nil
            a.sort! do |x,y|if b==nil;b=a[0,n];end;x<=>y;end
            if mode<3;a.shift;end
            if mode==0;a[a.length,0]=[901];end
            if mode==1;a[a.length+1,0]=[901];end
            if mode==2;a.unshift(901);end
            if mode==3;a.unshift(901);end
            puts n;puts mode;dump(a);dump(b)
            a[0]=902;dump(a);dump(b)
            end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postoffset", review_postoffset, "211c61b61c89448c5ef675fac452d481d39903b94fd2ad9bdb63bd119ffc6cce", json, optimize];
        const string review_postspares = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def head(a);puts a.length;puts a[0];puts a[1];puts a[-1];end
            [79,129].each do |n|
            [0,1,2,3,4].each do |mode|
            a=make(n);b=nil;off=nil
            a.sort! do |x,y|
            if b==nil;b=a[0,n];off=a[1,n-1];end;x<=>y
            end
            if mode==1;a.shift;end
            if mode==2;a.pop;end
            if mode==3;a.shift(2);end
            if mode==4;5.times{a.pop};end
            extra=1
            if mode==4;if n==79;extra=11;else;extra=69;end;end
            extra.times{a<<903}
            a[0]=901;a[1]=902
            puts n;puts mode;head(a);head(b);head(off)
            end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-postspares", review_postspares, "67d68da723a1898d692f0fdaaa91a0433bb714649b753bae47f23989373fcd2d", json, optimize];
        const string review_presortsharing = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            [0,1,2,3,4,5,6].each do |mode|
            a=make(79);pre=nil
            if mode==0;pre=a[0,4];end
            if mode==1;pre=[];pre.replace(a);end
            if mode==2;pre=a.first(4);end
            if mode==3;pre=a.take(4);end
            if mode==4;pre=a.drop(75);end
            if mode==5;pre=a.flatten;end
            if mode==6;pre=a.flatten(0);end
            saved=nil
            a.sort! do |x,y|if saved==nil;saved=a[0,79];end;x<=>y;end
            38.times{a.pop};a.shift;a[0]=901
            puts mode;puts a.length;puts a[0];puts saved.length;puts saved[0];puts saved[1]
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-presortsharing", review_presortsharing, "b7d8aafbc5f75e2036ae8d70ad07d610791d966d1acdeb699721a9bc2c2e3bed", json, optimize];
        const string review_superrest = """
            class RestBase
            def collect(a,b,c,d,e,f,g,*rest);rest;end
            end
            class RestExplicit < RestBase
            def collect(*rest);super(*rest);end
            end
            class RestImplicitAll < RestBase
            def collect(*rest);super;end
            end
            class RestImplicitLead < RestBase
            def collect(a,b,c,d,e,f,g,*rest);super;end
            end
            class RestExplicitLead < RestBase
            def collect(a,b,c,d,e,f,g,*rest);super(a,b,c,d,e,f,g,*rest);end
            end
            class RestFixed < RestBase
            def collect(*rest);super(0,1,2,3,4,5,6,7,8,9);end
            end
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            [RestExplicit,RestImplicitAll,RestImplicitLead,RestExplicitLead,RestFixed].each do |klass|
            [4,8,18,38].each do |selected|
            target=klass.new.collect(0,1,2,3,4,5,6,7,8,9);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts klass;puts selected;puts target[0];puts target[-1]
            end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-superrest", review_superrest, "1a8720646252b6b1d8d22d60214752f55ccf2e30f466baf2882e63fdfa524306", json, optimize];
        const string review_vmextend = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            i=1
            [4,8,18,38,78].each do |selected|
            target=[*[1,2,3,4]];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "splat-staticliteral";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=[*[i,2,3,4]];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "splat-dynamicliteral";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=[*[*make(18)]];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "nested-splat";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=[*[1,2,3,4],*[5,6,7,8]];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "splat-two-static";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=[i,0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "dynamic-tail63";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=[i,0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "dynamic-tail64";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,i];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "static64-dynamic";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=[i,0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,i];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "dynamic-static64-dynamic";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=[*[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63]];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "splat-static64";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=[*[i,0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63]];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "splat-dynamic-static64";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38,78].each do |selected|
            target=[*make(18),0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "splat-tail-static64";puts selected;puts target[0];puts target[-1]
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-vmextend", review_vmextend, "bdc12d3747705914eb6c79ac3a25ee755b77771aeece0656229f75f198b03c8f", json, optimize];
        const string review_vmfactories = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def rest(*args);args;end
            i=1
            [4,8,18,38].each do |selected|
            target=[1,2,3,4];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "static";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[i,2,3,4];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "dynamic-local";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[[1],2,3,4];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "nested";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=["a",2,3,4];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "string";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[:a,2,3,4];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "symbol";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[1.0,2,3,4];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "float";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[1+1,2,3,4];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "arithmetic";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[*make(18)];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "splat-only";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[*make(18),1];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "splat-suffix";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[1,*make(18)];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "splat-prefix";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[1,*make(18),2];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "splat-middle";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=rest(1,2,3,4,5,6,7,8,9);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "method-rest";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=rest(*make(18));a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "method-rest-splat";puts selected;puts target[0];puts target[-1]
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-vmfactories", review_vmfactories, "47a1c05962f619bb55363a78332b1ea70a7ccd84e64addfccf7af93c0955de72", json, optimize];
        const string review_vmnested = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            i=1
            [4,8,18].each do |selected|
            target=[*[1,2,3,4]];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "static-depth1";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18].each do |selected|
            target=[*[*[1,2,3,4]]];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "static-depth2";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18].each do |selected|
            target=[*[*[*[1,2,3,4]]]];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "static-depth3";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18].each do |selected|
            target=[*[*[*[*[1,2,3,4]]]]];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "static-depth4";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18].each do |selected|
            target=[*[*[*[*[*[1,2,3,4]]]]]];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "static-depth5";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18].each do |selected|
            target=[*[*[*[*[*[*[1,2,3,4]]]]]]];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "static-depth6";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18].each do |selected|
            target=[0,*[*[1,2,3,4]]];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "nested-static-prefix";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18].each do |selected|
            target=[*[*[1,2,3]],0];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "nested-static-suffix";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18].each do |selected|
            target=[*([*[1,2,3,4]])];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "nested-wrap";puts selected;puts target[0];puts target[-1]
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-vmnested", review_vmnested, "a182a874740a9f4f452b4a3f38cbcc14e5c391975ceae3dff36506c6f0c8c148", json, optimize];
        const string review_vmrest = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            def optrest(a=0,b=0,*rest);rest;end
            def postrest(a,*rest,b,c,d,e,f);rest;end
            def leadrest(a,b,c,d,e,f,g,*rest);rest;end
            def bothrest(a,b=0,c=0,*rest);rest;end
            i=1
            [4,8,18,38].each do |selected|
            target=[*[],i,1,2,3,4,5,6,7];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "empty-splat-prefix";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[i,i,i,i,i,i,i,i,*[],i];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "empty-splat-middle";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[*[]];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "empty-splat-only";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=optrest(0,1,2,3,4,5,6,7,8);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "rest-opt-two";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=postrest(0,1,2,3,4,5,6,7,8,9);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "rest-post-five";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=leadrest(0,1,2,3,4,5,6,7,8,9);a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "rest-required";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=leadrest(*make(10));a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "rest-required-splat";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=bothrest(*make(10));a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "rest-required-opt-splat";puts selected;puts target[0];puts target[-1]
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-vmrest", review_vmrest, "a9f247c0aaacb6a9bc9d9e2ed3779fd1ca5037351d1b068714ce605ed8959f23", json, optimize];
        const string review_vmwrap = """
            def make(n);a=[];i=n;while i>0;a<<i;i=i-1;end;a;end
            i=1
            [4,8,18,38].each do |selected|
            target=[1,*([i,2,3,4])];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "wrap-prefix";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[*([i,2,3]),1];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "wrap-suffix";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[*([i,2,3,4])];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "wrap-only";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[1,*([1,2,3,4])];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "wrap-static-prefix";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[1,*(i=1;[i,2,3,4])];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "wrap-statements-prefix";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[*(i=1;[i,2,3]),1];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "wrap-statements-suffix";puts selected;puts target[0];puts target[-1]
            end
            [4,8,18,38].each do |selected|
            target=[*(i=1;[i,2,3,4])];a=make(79);c=0
            a.sort! do |x,y|
            c=c+1;if c==1;s=a[0,selected];target.replace(s);end;x<=>y
            end
            puts "wrap-only-statements";puts selected;puts target[0];puts target[-1]
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["review-vmwrap", review_vmwrap, "8366ff6cdabeb1ad0ff826ccb2567329f0d2ca360e94dd52243700959b04f29d", json, optimize];
        const string signs = """
            class SortSign
             def initialize(n);@n=n;end
             def >(o);puts '>';@n>0;end
             def <(o);puts '<';@n<0;end
             private :>
             private :<
            end
            [nil,false,true,'bad',:bad,String,Array,Module,Object,{},[],0,9223372036854775808,-9223372036854775809,0.0,SortSign.new(-1),SortSign.new(0),SortSign.new(1)].each do |v|
             begin;puts [3,2,1].sort! {|x,y|v};rescue ArgumentError,TypeError,NoMethodError=>e;puts e.class;end
            end
            class SortMissing < BasicObject
             def method_missing(n,o);$trace<<n;0;end
             private :method_missing
            end
            $trace=[];a=SortMissing.new;b=SortMissing.new;r=[a,b].sort!;puts $trace.join(','),r[0].equal?(a),r[1].equal?(b)
            class SortMissingSign < BasicObject
             def method_missing(n,o);$trace<<n;false;end
             private :method_missing
            end
            $trace=[];puts [3,2,1].sort! {|x,y|SortMissingSign.new};puts $trace.join(',')
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["signs", signs, "45b0977f03d02738ea4a5e5656af3d71a1b335cdef2ecaf0719ce4288f2d462c", json, optimize];
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Native(string name, string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        if (name.StartsWith("freeze")) InstallFreeze(runtime);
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
        var callback = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArraySortBangTests).GetMethod(nameof(FreezeCallback), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass, ["host_freeze_for_bang", Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, callback], null)]);
    }
    private static IDictionary Globals(RubyInterpreter runtime) => (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BorrowedStorageMetadataAndNoopDetachment(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("class BangSub < Array;end;$sub=BangSub");
        var globals = Globals(runtime);
        foreach (var n in new[] { 0, 1, 3, 78, 79, 129 })
        {
            Run($"$seed=[];i={n};{n}.times {{$seed<<i;i-=1}}");
            var type = Reference(globals["$seed"]!).GetType();
            var buffer = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var owned = type.GetField("ownsBuffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var original = (Array)buffer.GetValue(Reference(globals["$seed"]!))!;
            var before = original.Cast<object>().ToArray();
            var array = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!),original]);
            type.GetProperty("Count")!.SetValue(array, n);
            globals["$a"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null,[array]);
            Run("class << $a;def seed;@tag=7;end;def marker;@tag;end;end;$a.seed;$r=$a.sort!;raise 'identity' if !$r.equal?($a) || $a.class!=BangSub || $a.marker!=7");
            Assert.NotSame(original, buffer.GetValue(array));
            Assert.True((bool)owned.GetValue(array)!);
            Assert.Equal(before, original.Cast<object>().ToArray());
            Run($"raise 'count' if $a.length!={n};$a.push(8,9,10,11,12,13,14,15);$a.pop(8);$a.sort!;raise 'count after spare' if $a.length!={n}");
            Assert.Equal(before, original.Cast<object>().ToArray());
        }
        Run("$x=Object.new;$a=[$x];$a.sort!;raise 'shallow' if !$a[0].equal?($x)");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreparedUsesCurrentSortBang(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        using var code = runtime.PrepareBytecode("puts [3,1,2].sort!", useJson: json);
        code.Execute(); Assert.Equal("1\n2\n3\n", output.ToString()); output.GetStringBuilder().Clear();
        using var change = runtime.PrepareBytecode("class Array;def sort!;77;end;end", useJson: json); change.Execute();
        code.Execute(); Assert.Equal("77\n", output.ToString());
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
