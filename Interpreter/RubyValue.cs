using System.Numerics;

namespace DotRuby.Interpreter;

internal readonly struct RubyValue
{
    // A tagged signed 63-bit integer or a managed reference. The all-zero value
    // denotes an uninitialized slot, and is resolved to Ruby nil when read.
    private const long MinSmallInteger = -(1L << 62);
    private const long MaxSmallInteger = (1L << 62) - 1;
    private static readonly BigInteger MinSmallIntegerValue = new(MinSmallInteger);
    private static readonly BigInteger MaxSmallIntegerValue = new(MaxSmallInteger);
    private readonly long taggedInteger;

    private RubyValue(long smallInteger) => taggedInteger = (smallInteger << 1) | 1;

    private RubyValue(RubyObject reference) => Reference = reference;

    public RubyObject? Reference { get; }
    public bool IsUnset => taggedInteger == 0 && Reference is null;
    public bool IsInteger => taggedInteger != 0 || Reference is RubyInteger;
    public bool IsSmallInteger => taggedInteger != 0;
    public long SmallInteger => taggedInteger >> 1;

    public BigInteger Integer => IsSmallInteger ? new BigInteger(SmallInteger) : ((RubyInteger)Reference!).Value;

    public static RubyValue FromInteger(long value, RubyClass integerClass) =>
        value is >= MinSmallInteger and <= MaxSmallInteger
            ? new RubyValue(value)
            : new RubyInteger(integerClass, value);

    public static RubyValue FromInteger(BigInteger value, RubyClass integerClass) =>
        TryCreateSmallInteger(value, out var small) ? small : new RubyInteger(integerClass, value);

    public static bool TryCreateSmallInteger(BigInteger value, out RubyValue small)
    {
        if (value >= MinSmallIntegerValue && value <= MaxSmallIntegerValue)
        {
            small = new RubyValue((long)value);
            return true;
        }

        small = default;
        return false;
    }

    public static implicit operator RubyValue(RubyObject value) => new(value);

    public RubyValue SendMessage(RubyInterpreter runtime, string name, ReadOnlySpan<RubyValue> arguments,
        in RubyCallContext context, RubyBlock? block = null, string[]? keywordNames = null, Span<RubyValue> keywordStorage = default)
    {
        var method = runtime.GetLookupClass(this).FindMethod(name);
        if (method is not { } resolved)
        {
            throw context.VariableCall
                ? runtime.CreateUndefinedVariableOrMethodError(this, name, context.Offset)
                : runtime.CreateUndefinedMethodError(this, name, context.Offset);
        }

        return SendResolvedMessage(runtime, name, resolved, arguments, in context, block, keywordNames, keywordStorage);
    }

    internal RubyValue SendResolvedMessage(RubyInterpreter runtime, string name, ResolvedMethod resolved,
        ReadOnlySpan<RubyValue> arguments, in RubyCallContext context, RubyBlock? block,
        string[]? keywordNames = null, Span<RubyValue> keywordStorage = default, bool nativeBinding = false)
    {
        if (resolved.IsPrivate && !context.AllowsPrivate)
            throw runtime.CreatePrivateMethodError(this, name, context.Offset);

        try
        {
            var denied = resolved.Visibility == RubyMethodVisibility.Protected && !context.AllowsPrivate &&
                !runtime.IsProtectedCaller(context.CallerSelf, resolved);
            if (keywordNames is not null)
            {
                var positional = arguments[..^keywordNames.Length];
                var values = arguments[^keywordNames.Length..];
                if (!denied && resolved.Method.FixedKeywords?.Invoke(this, positional, keywordNames, values, resolved.Entry) is { } result)
                    return result;

                // Dynamic replacement and signatures needing an observable Hash use the ordinary binder.
                var hash = runtime.PackFixedKeywords(keywordNames, values);
                keywordStorage[positional.Length] = hash;
                var packed = keywordStorage[..(positional.Length + 1)];
                if (denied)
                    return runtime.InvokeDeniedProtected(this, name, packed, in context, block);
                return resolved.Invoke(this, packed, block, context.SourceContext, context.DefinitionPolicy);
            }
            if (denied)
                return runtime.InvokeDeniedProtected(this, name, arguments, in context, block);
            return nativeBinding
                ? runtime.InvokeProtocolHook(resolved, this, arguments, initializeArityError: true, block,
                    context.SourceContext, context.DefinitionPolicy)
                : resolved.Invoke(this, arguments, block, context.SourceContext, context.DefinitionPolicy);
        }
        catch (RubyRaisedException error) when (error.ByteOffset < 0)
        {
            throw new RubyRaisedException(error.Error, context.Offset);
        }
    }

    public bool HasSameIdentity(RubyValue other) =>
        taggedInteger == other.taggedInteger && ReferenceEquals(Reference, other.Reference);

    public RubyClass GetClass(RubyClass integerClass) => Reference?.Class ?? integerClass;

    internal RubyClass GetLookupClass(RubyClass integerClass) => Reference?.LookupClass ?? integerClass;

    public RubyObject ToObject(RubyClass integerClass) => Reference ?? new RubyInteger(integerClass, SmallInteger);
}
