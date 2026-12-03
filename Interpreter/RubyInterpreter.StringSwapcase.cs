namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringSwapcase(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        MapCaseString(receiver, arguments, bang: false, kind: CaseMappingKind.Swap);

    private RubyValue StringSwapcaseBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        MapCaseString(receiver, arguments, bang: true, kind: CaseMappingKind.Swap);

}
