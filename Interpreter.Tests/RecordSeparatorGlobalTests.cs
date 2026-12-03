using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RecordSeparatorGlobalTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AssignmentsAndChompMatchCruby(bool json, bool optimize)
    {
        const string source = """
            puts $/.inspect,$/.encoding.name
            class SeparatorCoercion
             def to_str;puts 'UNEXPECTED coercion';'=';end
             private :to_str
            end
            $old='=';$/=$old
            [1,true,false,:x,[],SeparatorCoercion.new].each do |value|
             begin;$/=value;rescue TypeError=>e;puts e.message;end
             puts $/==$old
            end
            begin;$/=(puts 'rhs';1);rescue TypeError=>e;puts e.message;end
            puts $/==$old
            $/=nil;puts $/==nil
            $/||='=';$/||=(puts 'UNEXPECTED or';1);puts $/.inspect
            $/&&='END';puts $/.inspect
            $/=nil;$/&&=(puts 'UNEXPECTED and';1);puts $/==nil
            $/='=';$/+='!';puts $/.inspect;$/ *= 2;puts $/.inspect
            $ref=$/;$ref.replace('END');puts 'aEND'.chomp.inspect
            s='aEND';puts s.chomp!,s
            $/=nil;puts "a\n".chomp.inspect
            s="a\n";puts s.chomp! == nil,s.inspect
            $/="\n"
            """;
        const string expected = """
            "\n"
            US-ASCII
            value of $/ must be String
            true
            value of $/ must be String
            true
            value of $/ must be String
            true
            value of $/ must be String
            true
            value of $/ must be String
            true
            value of $/ must be String
            true
            rhs
            value of $/ must be String
            true
            true
            "="
            "END"
            true
            "=!"
            "=!=!"
            "a"
            a
            a
            "a\n"
            true
            "a\n"
            """ + "\n";
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected, output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeDefaultIsPerRuntimeFrozenAndReadByPreparedScripts(bool json)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output);
        var other = new RubyInterpreter(TextWriter.Null);
        var globals = Globals(runtime);
        var native = Reference(globals["$/"]!);
        Assert.NotSame(native, Reference(Globals(other)["$/"]!));
        using var read = runtime.PrepareBytecode("$read=$/;puts \"a=\".chomp.inspect;s=\"a=\";puts s.chomp! == nil,s.inspect", useJson: json);
        using (var initial = runtime.PrepareBytecode("$initial=$/;begin;$/ << '!';rescue FrozenError=>e;puts e.class;end", useJson: json))
            initial.Execute();
        Assert.Same(native, Reference(globals["$initial"]!));
        Assert.Equal("FrozenError\n", output.ToString());
        output.GetStringBuilder().Clear();
        using (var write = runtime.PrepareBytecode("$assigned='=';$/=$assigned", useJson: json)) write.Execute();
        read.Execute();
        Assert.Same(Reference(globals["$assigned"]!), Reference(globals["$/"]!));
        Assert.Same(Reference(globals["$/"]!), Reference(globals["$read"]!));
        Assert.Equal("\"a\"\nfalse\n\"a\"\n", output.ToString());
        output.GetStringBuilder().Clear();
        using (var mutate = runtime.PrepareBytecode("$assigned.replace('END');$/=nil", useJson: json)) mutate.Execute();
        read.Execute();
        Assert.Equal("\"a=\"\ntrue\n\"a=\"\n", output.ToString());
        using var checkOther = other.PrepareBytecode("$/ << '!'", useJson: json);
        Assert.Throws<RubyRaisedException>(() => checkOther.Execute());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AcceptsNominalStringSubclassByReferenceWithoutCoercion(bool json)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = Globals(runtime);
        Run("class SeparatorSubclass < String;def to_str;raise 'unexpected';end;end;$subclass=SeparatorSubclass;$seed='='");
        var seed = Reference(globals["$seed"]!);
        var type = seed.GetType();
        var encoding = type.GetProperty("Encoding")!.GetValue(seed)!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        var subclass = constructor.Invoke([Reference(globals["$subclass"]!), encoding, new byte[] { 61 }]);
        globals["$sub"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [subclass]);
        Run("$result=($/=$sub);puts $/.class,'a='.chomp;$sub.replace('END');puts 'aEND'.chomp");
        Assert.Same(subclass, Reference(globals["$/"]!));
        Assert.Same(subclass, Reference(globals["$result"]!));
        Assert.Equal("SeparatorSubclass\na\na\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OptimizerInjectedWriteUsesRuntimeValidationAndPreservesRhsEffects(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, new InvalidWriteOptimizer());
        var globals = Globals(runtime);
        var original = Reference(globals["$/"]!);
        using var script = runtime.PrepareBytecode("nil", useJson: json);
        var error = Assert.Throws<RubyRaisedException>(() => script.Execute());
        Assert.Contains("value of $/ must be String", error.Message);
        Assert.Same(original, Reference(globals["$/"]!));
        Assert.True(globals.Contains("$effect"));
    }

    private static IDictionary Globals(RubyInterpreter runtime) =>
        (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
    private sealed class InvalidWriteOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan with
        {
            Body = new ExecutionPlan.GlobalWrite("$/", new ExecutionPlan.GlobalWrite("$effect", new ExecutionPlan.SmallIntegerLiteral(7)))
        };
    }
}
