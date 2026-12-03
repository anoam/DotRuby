namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringUpcase(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        MapCaseString(receiver, arguments, bang: false, kind: CaseMappingKind.Upper);

    private RubyValue StringUpcaseBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        MapCaseString(receiver, arguments, bang: true, kind: CaseMappingKind.Upper);

}
