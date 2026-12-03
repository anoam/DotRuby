namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    // Real native owning entries are necessary for prepended comparison methods
    // and super, including comparison values returned to Array#min's rb_cmpint.
    private RubyValue SymbolCompare(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1) throw ArgumentError(arguments.Length, "1");
        if (arguments[0].Reference is RubySymbol encodedRight &&
            (((RubySymbol)receiver.Reference!).EncodedName is not null || encodedRight.EncodedName is not null))
            return StringCompare(SymbolNameString((RubySymbol)receiver.Reference!), [SymbolNameString(encodedRight)]);
        return arguments[0].Reference is RubySymbol right
            ? RubyValue.FromInteger(Math.Sign(System.Text.Encoding.UTF8.GetBytes(((RubySymbol)receiver.Reference!).Name)
                .AsSpan().SequenceCompareTo(System.Text.Encoding.UTF8.GetBytes(right.Name))), integerClass)
            : nil;
    }

    private RubyString SymbolNameString(RubySymbol symbol) => symbol.EncodedName ??
        new RubyString(stringClass, symbol.Name.All(c => c < 128) ? usAsciiEncoding : utf8Encoding, symbol.Name);

    private RubyValue ModuleCompare(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1) throw ArgumentError(arguments.Length, "1");
        if (receiver.HasSameIdentity(arguments[0])) return RubyValue.FromInteger(0, integerClass);
        if (arguments[0].Reference is not RubyModule right) return nil;
        var left = (RubyModule)receiver.Reference!;
        if (left.Ancestors().Any(entry => entry.Module == right)) return RubyValue.FromInteger(-1, integerClass);
        return right.Ancestors().Any(entry => entry.Module == left) ? RubyValue.FromInteger(1, integerClass) : nil;
    }

    private RubyValue ModuleRelation(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool greater)
    {
        if (arguments.Length != 1) throw ArgumentError(arguments.Length, "1");
        if (receiver.HasSameIdentity(arguments[0])) return rubyFalse;
        if (arguments[0].Reference is not RubyModule right) throw ClassTypeError(-1, "compared with non class/module");
        var left = (RubyModule)receiver.Reference!;
        if (greater) (left, right) = (right, left);
        if (left.Ancestors().Any(entry => entry.Module == right)) return rubyTrue;
        return right.Ancestors().Any(entry => entry.Module == left) ? rubyFalse : nil;
    }
}
