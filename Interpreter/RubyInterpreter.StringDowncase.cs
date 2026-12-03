namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringDowncase(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        MapCaseString(receiver, arguments, bang: false, kind: CaseMappingKind.Lower);

    private RubyValue StringDowncaseBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        MapCaseString(receiver, arguments, bang: true, kind: CaseMappingKind.Lower);

}
