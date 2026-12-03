using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class LiteralEmptyInterpolationTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreservesNativeSourceShapesIdentityTagsAndCoderange(bool json, bool optimize)
    {
        const string source = """
            def interpolation_state(s)
             puts s.class,s.b.inspect,s.encoding.name,s.length,s.bytesize,s.valid_encoding?,s.ascii_only?
            end
            ['UTF-8','US-ASCII','BINARY'].each do |enc|
             ['ab','','é',"\xFF","a\xFFb"].each do |initial|
              [false,true].each do |warm|
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'docboundary',enc,warm
               begin
                r="#{s}#{
            =begin ignored
            =endless is not a delimiter
            ; x; ignored
            =end trailing allowed
            ''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'solo',enc,warm
               begin
                r="#{s}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'suffix',enc,warm
               begin
                r="#{s}#{''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'prefix',enc,warm
               begin
                r="#{''}#{s}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'both',enc,warm
               begin
                r="#{''}#{s}#{''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'twoprefix',enc,warm
               begin
                r="#{''}#{''}#{s}#{''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'twotail',enc,warm
               begin
                r="#{s}#{''}#{''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'middle',enc,warm
               begin
                r="#{s}#{''}#{e}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'runtime',enc,warm
               begin
                r="#{s}#{e}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'runtimefold',enc,warm
               begin
                r="#{s}#{e}#{''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'paren',enc,warm
               begin
                r="#{s}#{('')}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'begin',enc,warm
               begin
                r="#{s}#{begin;'';end}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'semi',enc,warm
               begin
                r="#{s}#{;''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'trailsemi',enc,warm
               begin
                r="#{s}#{'';}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'multi',enc,warm
               begin
                r="#{s}#{'';''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'nested',enc,warm
               begin
                r="#{s}#{"#{''}"}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'nestedvar',enc,warm
               begin
                r="#{s}#{"#{e}"}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'adjacent',enc,warm
               begin
                r="#{s}" "#{''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'adjacentbare',enc,warm
               begin
                r="#{s}" ""
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'comment',enc,warm
               begin
                r="#{s}#{# ; é
            ''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'newline',enc,warm
               begin
                r="#{s}#{
            ''
            }"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'space',enc,warm
               begin
                r="#{s}#{  ''  }"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'continued',enc,warm
               begin
                r="#{s}#{\
            ''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'crlf',enc,warm
               begin
                r="#{s}#{# ;
            ''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'embdoc',enc,warm
               begin
                r="#{s}#{
            =begin ; é
            text
            =end
            ''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'pureconcat',enc,warm
               begin
                r="#{s}#{'' ''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'percent',enc,warm
               begin
                r="#{s}#{%q{}}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'unicodebefore',enc,warm
               begin
                r="é#{s}#{''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'lexical',enc,warm
               begin
                r="#{s}x#{''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'literal',enc,warm
               begin
                r="#{s}#{'x'}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'dynamics',enc,warm
               begin
                r="#{s}#{t}#{''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'effect',enc,warm
               begin
                r="#{s}#{trace << 'E';''}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
               s=initial.b.force_encoding(enc);s.slice!(-2) if initial.bytesize==3 && initial.getbyte(1)==255
               if warm;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               e='';t='z';trace='';puts 'ensure',enc,warm
               begin
                r="#{s}#{begin;'';ensure;trace << 'F';end}"
                puts trace;interpolation_state(r);r << 'X';interpolation_state(s);interpolation_state(r)
               rescue Encoding::CompatibilityError=>error;puts error.class,error.message,trace;interpolation_state(s);end
              end
             end
            end
            """;
        AssertOracle(source, "e91d7d5d0f0c3be8e0b82a771707050878ac1a0663f3a6eaf1ed446236911c83", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreservesDynamicEvaluationAndToStringOrder(bool json, bool optimize)
    {
        const string source = """
            class FoldObject
             def initialize;@text='held';@calls=0;end
             def held;@text;end
             def calls;@calls;end
             def to_s;@calls=@calls+1;$trace << 'T';@text;end
             private :to_s
            end
            class FoldEmpty
             def to_s;$trace << 'E';'';end
             private :to_s
            end
            class FoldRaise
             def to_s;$trace << 'R';raise 'stop';end
             private :to_s
            end
            $trace='';o=FoldObject.new;empty='';r="#{o}";puts $trace,o.calls,r.class;r << 'X';puts o.held.inspect,r.inspect
            $trace='';o=FoldObject.new;empty='';r="#{o}#{''}";puts $trace,o.calls,r.class;r << 'X';puts o.held.inspect,r.inspect
            $trace='';o=FoldObject.new;empty='';r="#{''}#{o}";puts $trace,o.calls,r.class;r << 'X';puts o.held.inspect,r.inspect
            $trace='';o=FoldObject.new;empty='';r="#{o}#{empty}";puts $trace,o.calls,r.class;r << 'X';puts o.held.inspect,r.inspect
            $trace='';o=FoldObject.new;empty='';r="#{o}#{FoldEmpty.new}";puts $trace,o.calls,r.class;r << 'X';puts o.held.inspect,r.inspect
            $trace='';o=FoldObject.new;empty='';r="#{o}#{o}#{''}";puts $trace,o.calls,r.class;r << 'X';puts o.held.inspect,r.inspect
            $trace='';o=FoldObject.new;empty='';r="#{o}#{$trace << 'S';o.held << 'M';''}#{''}";puts $trace,o.calls,r.class;r << 'X';puts o.held.inspect,r.inspect
            $trace='';o=FoldObject.new
            begin;r="#{FoldRaise.new}#{$trace << 'S';''}#{''}";rescue RuntimeError=>e;puts e.message,$trace;end
            s='ab';$trace=''
            class << s
             def to_s;$trace << 'wrong';'changed';end
             private :to_s
            end
            r="#{s}#{''}";r << 'X';puts $trace,s,r
            """;
        AssertOracle(source, "a57a12bc538966024e8ccaa6e1d8a9e6469d81f26cb7e70c8a8efe70f2d3db56", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TagsUtf8(bool json, bool optimize)
    {
        const string source = """
            # encoding: UTF-8
            def tag_state(s);puts s.inspect,s.encoding.name,s.valid_encoding?,s.ascii_only?;end
            ['UTF-8','US-ASCII','BINARY'].each do |tag|
             [false,true].each do |warm|
              a='a'.force_encoding(tag);b='b'.force_encoding(tag)
              if warm;a.length;b.length;a.inspect;b.inspect;end
              puts tag,warm
              tag_state("#{a}#{b}")
              tag_state("#{a}#{b}#{''}")
              tag_state("#{a}#{''}#{b}")
              tag_state("#{''}#{a}#{b}#{''}")
              tag_state("#{a}#{'x' ''}")
              tag_state("#{a}#{'' 'x'}")
              tag_state("#{a}#{'x' "\u0062"}")
              tag_state("#{a}#{"\u00e9"}")
              tag_state("#{a}" "")
              tag_state("#{a}" "#{''}")
             end
            end
            """;
        AssertOracle(source, "9b94e9f4bed5d13f80ba7f636ca806cd6f207c24cd0c5dce3bf2ea1e92271f66", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TagsUsascii(bool json, bool optimize)
    {
        const string source = """
            # encoding: US-ASCII
            def tag_state(s);puts s.inspect,s.encoding.name,s.valid_encoding?,s.ascii_only?;end
            ['UTF-8','US-ASCII','BINARY'].each do |tag|
             [false,true].each do |warm|
              a='a'.force_encoding(tag);b='b'.force_encoding(tag)
              if warm;a.length;b.length;a.inspect;b.inspect;end
              puts tag,warm
              tag_state("#{a}#{b}")
              tag_state("#{a}#{b}#{''}")
              tag_state("#{a}#{''}#{b}")
              tag_state("#{''}#{a}#{b}#{''}")
              tag_state("#{a}#{'x' ''}")
              tag_state("#{a}#{'' 'x'}")
              tag_state("#{a}#{'x' "\u0062"}")
              tag_state("#{a}#{"\u00e9"}")
              tag_state("#{a}" "")
              tag_state("#{a}" "#{''}")
             end
            end
            """;
        AssertOracle(source, "9a4fb72693eb3e9af07f0af975c8618cb6de3d31852091d524805c839561d837", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TagsBinary(bool json, bool optimize)
    {
        const string source = """
            # encoding: BINARY
            def tag_state(s);puts s.inspect,s.encoding.name,s.valid_encoding?,s.ascii_only?;end
            ['UTF-8','US-ASCII','BINARY'].each do |tag|
             [false,true].each do |warm|
              a='a'.force_encoding(tag);b='b'.force_encoding(tag)
              if warm;a.length;b.length;a.inspect;b.inspect;end
              puts tag,warm
              tag_state("#{a}#{b}")
              tag_state("#{a}#{b}#{''}")
              tag_state("#{a}#{''}#{b}")
              tag_state("#{''}#{a}#{b}#{''}")
              tag_state("#{a}#{'x' ''}")
              tag_state("#{a}#{'' 'x'}")
              tag_state("#{a}#{'x' "\u0062"}")
              tag_state("#{a}#{"\u00e9"}")
              tag_state("#{a}" "")
              tag_state("#{a}" "#{''}")
             end
            end
            """;
        AssertOracle(source, "64a06d5a0fea1f83d361def1144c87c3374d7438e0e6e4101d992c683c2ff9cd", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CachedValid(bool json, bool optimize)
    {
        const string source = """
            def valid_state(s)
             puts s.encoding.name,s.valid_encoding?,s.ascii_only?,s.length,s.bytesize,s.b.inspect
            end
            [0,1,2].each do |source|
             [0,1,2].each do |prime|
              [0,1,2,3,4,5,6,7,8,9,10].each do |operation|
               if source==0;s='aéb';end
               if source==1;s="a\xFFb".b;end
               if source==2;s="a\xFFb".b.force_encoding('UTF-8');end
               if prime==1;s.valid_encoding?;s.ascii_only?;end
               if prime==2;s.length;s.inspect;s.valid_encoding?;s.ascii_only?;end
               s.slice!(1)
               puts source,prime,operation,'source-before';valid_state(s)
               if operation==0;r=s;end
               if operation==1;r=s.b;end
               if operation==2;r=s.slice(0,99);end
               if operation==3;r=s.ljust(0);end
               if operation==4;r=s.force_encoding(s.encoding.name);end
               if operation==5;r="#{s}";end
               if operation==6;r="#{s}#{''}";end
               if operation==7;empty='';r="#{s}#{empty}";end
               if operation==8;r=s << '';end
               if operation==9;r=s.replace('ab');end
               if operation==10;r=s.replace(s);end
               puts 'result';valid_state(r)
               puts 'source-after';valid_state(s)
              end
             end
            end
            """;
        // Reused tester native raw contains two identical executions; this is
        // the SHA256 of each independently verified half, matching each run here.
        AssertOracle(source, "c76312dfc163f7b81a908bc38f72f7bbab099a259e18ca214436be2c41d7ffc3", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ValidCopy(bool json, bool optimize)
    {
        const string source = """
            s='aéb';s.valid_encoding?;s.slice!(1)
            puts s.valid_encoding?,s.ascii_only?
            t=s.b;puts t.valid_encoding?,t.ascii_only?
            s << 'X';puts s.valid_encoding?,s.ascii_only?
            s << '';puts s.valid_encoding?,s.ascii_only?
            s.force_encoding('US-ASCII');puts s.valid_encoding?,s.ascii_only?
            s='aéb';s.valid_encoding?;s.slice!(1);s.slice!(0);puts s.valid_encoding?,s.ascii_only?
            s='aéb';s.valid_encoding?;s.slice!(1);puts (''+s).ascii_only?,(s*1).ascii_only?
            s='aéb';s.valid_encoding?;s.slice!(1);s.replace('ab');puts s.ascii_only?
            """;
        AssertOracle(source, "05af177b2a44a24485ba4809404631836d8ee5f1825a44723d2484d4ca3fa8f4", json, optimize);
    }

    private static void AssertOracle(string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        for (var i = 0; i < 2; i++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
