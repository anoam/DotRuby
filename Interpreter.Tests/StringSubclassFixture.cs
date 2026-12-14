using System.Collections;
using System.Reflection;

namespace DotRuby.Interpreter.Tests;

internal static class StringSubclassFixture
{
    // String subclasses cannot yet be allocated by Class#new in DotRuby.
    // Supply the equivalent of $text = Text.new("\xFF\x00".b) through the host.
    internal static void SetUpBinaryText(RubyInterpreter runtime) => SetUpBinaryText(runtime, [255, 0]);

    internal static void SetUpBinaryText(RubyInterpreter runtime, byte[] bytes)
    {
        var subclass = runtime.Execute("class Text < String; end; Text");
        var seed = runtime.Execute("$seed = ''.b");
        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = seed.GetType();
        var encoding = type.GetProperty("Encoding")!.GetValue(seed)!;
        var constructor = type.GetConstructor(Internal, null, [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        var text = constructor.Invoke([subclass, encoding, bytes]);
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", Internal)!.GetValue(runtime)!;
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        globals["$text"] = wrap.Invoke(null, [text]);
    }
}
