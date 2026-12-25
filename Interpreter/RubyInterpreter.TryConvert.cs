using System.Runtime.CompilerServices;
using System.Text;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private void DefineTryConvert(RubyClass target, string protocol, Func<RubyValue, bool> accepts)
    {
        staticIdentifiers.Add("try_convert");
        GetSingletonClass(target, offset: -1).DefineMethod("try_convert", new RubyMethod(false, TryConvert) { Arity = 1 });

        RubyValue TryConvert(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
        {
            if (arguments.Length != 1)
                throw CreateBinaryMessageError(argumentErrorClass,
                    $"wrong number of arguments (given {arguments.Length}, expected 1)", block);

            return CheckConversion(arguments[0], target, protocol, accepts, block);
        }
    }

    private RubyValue CheckConversion(RubyValue value, RubyClass target, string protocol,
        Func<RubyValue, bool> accepts, RubyBlock? block)
    {
        if (accepts(value)) return value;
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) throw SystemStackError();

        var result = CheckNativeProtocol(value, protocol, [], refreshDirectLookup: true, initializeArityError: true);
        if (result.IsUnset || result.Reference == nil) return nil;
        if (accepts(result)) return result;
        throw ConversionMismatch(value, target.Name, protocol, result, block);
    }

    // rb_to_int distinguishes a missing conversion from a converter returning nil.
    private RubyValue StrictToInteger(RubyValue value, RubyBlock? block)
    {
        if (value.IsInteger) return value;
        var result = RequiredConversion(value, "Integer", "to_int", block);
        if (result.IsInteger) return result;
        throw ConversionMismatch(value, "Integer", "to_int", result, block);
    }

    private RubyString StrictToString(RubyValue value, RubyBlock? block)
    {
        if (value.Reference is RubyString text) return text;
        var result = RequiredConversion(value, "String", "to_str", block);
        if (result.Reference is RubyString converted) return converted;
        throw ConversionMismatch(value, "String", "to_str", result, block);
    }

    private RubyValue StrictToRational(RubyValue value, RubyBlock? block)
    {
        if (value.Reference is RubyRational) return value;
        var result = RequiredConversion(value, "Rational", "to_r", block, implicitConversion: false);
        if (result.Reference is RubyRational) return result;
        throw ConversionMismatch(value, "Rational", "to_r", result, block);
    }

    private RubyValue RequiredConversion(RubyValue value, string target, string protocol, RubyBlock? block,
        bool implicitConversion = true)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) throw SystemStackError();

        var result = CheckNativeProtocol(value, protocol, [], refreshDirectLookup: true, initializeArityError: true);
        if (!result.IsUnset) return result;

        throw MissingConversion(value, target, block, implicitConversion);
    }

    private RubyRaisedException MissingConversion(RubyValue value, string target, RubyBlock? block,
        bool implicitConversion)
    {
        var prefix = implicitConversion ? "no implicit conversion of " : "can't convert ";
        var name = value.Reference == nil ? "nil" : value.Reference == rubyTrue ? "true" :
            value.Reference == rubyFalse ? "false" : null;
        if (name is not null)
            return CreateBinaryMessageError(typeErrorClass, $"{prefix}{name} into {target}", block);
        var type = ObjectAsString(value.GetClass(integerClass), initializeArityError: true);
        var message = InspectDiagnostic(prefix, type, $" into {target}");
        return new RubyRaisedException(CreateException(typeErrorClass, [message], block), -1);
    }

    private RubyRaisedException ConversionMismatch(RubyValue value, string target, string protocol,
        RubyValue result, RubyBlock? block)
    {
        // MRI formats the source class twice, so both calls to its to_s are observable.
        var type = value.GetClass(integerClass);
        var message = InspectDiagnostic("can't convert ", ObjectAsString(type, initializeArityError: true), $" to {target} (");
        AppendBufferString(message, ObjectAsString(type, initializeArityError: true));
        AppendBytes(message, Encoding.ASCII.GetBytes($"#{protocol} gives "), message.Encoding);
        AppendBufferString(message, ObjectAsString(result.GetClass(integerClass), initializeArityError: true));
        AppendBytes(message, ")"u8, message.Encoding);
        return new RubyRaisedException(CreateException(typeErrorClass, [message], block), -1);
    }
}
