namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private void InitializeObjectFreeze(RubyModule kernel)
    {
        RubyClass[] specializedClasses = [rangeClass, encodingClass, exceptionClass];
        kernel.DefineMethod("freeze", new RubyMethod(false, ObjectFreeze)
        {
            Arity = 0,
            ExcludedReceiverClasses = [stringClass, moduleClass, .. specializedClasses]
        });
        kernel.DefineMethod("frozen?", new RubyMethod(false, (receiver, _) => Boolean(IsObjectFrozen(receiver)))
        {
            Arity = 0,
            FixedArityError = FixedArgumentError,
            ExcludedReceiverClasses = specializedClasses
        });
    }

    private RubyValue ObjectFreeze(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        if (!IsObjectFrozen(receiver))
        {
            var instance = receiver.Reference!;
            if (instance is RubyArray array)
                array.IsFrozen = true;
            else if (instance is RubyHash hash)
                hash.IsFrozen = true;
            else
                instance.IsExplicitlyFrozen = true;
            if (instance.SingletonClass is { } singleton)
                GuardFrozenSingleton(instance, singleton, -1);
        }
        return receiver;
    }

    private bool IsObjectFrozen(RubyValue receiver) => receiver.Reference switch
    {
        null or RubyInteger or RubyFloat or RubySymbol or RubyRational => true,
        RubyString text => text.IsFrozen,
        RubyArray array => array.IsFrozen,
        RubyHash hash => hash.IsFrozen,
        RubyClass { FrozenSingletonMutation: not null } => true,
        var instance => instance.IsExplicitlyFrozen || instance == nil || instance == rubyTrue || instance == rubyFalse
    };
}
