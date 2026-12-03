namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringCapitalize(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        MapCaseString(receiver, arguments, bang: false, kind: CaseMappingKind.Capitalize);

    private RubyValue StringCapitalizeBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        MapCaseString(receiver, arguments, bang: true, kind: CaseMappingKind.Capitalize);
}
