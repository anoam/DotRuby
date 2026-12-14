using static DotRuby.Interpreter.ExecutionPlan;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private sealed record ConstantScope(RubyModule Namespace, ConstantScope? Outer);

    private RubyModule OpenModule(ConstantSite target, RubyModule owner)
    {
        if (owner.TryGetOwnConstant(target.Name, out var existing))
            return existing.Reference is RubyModule module and not RubyClass ? module :
                throw ClassTypeError(target.Offset, $"{target.Name} is not a module");

        var created = new RubyModule(QualifiedConstantName(owner, target.Name), moduleClass);
        owner.SetConstant(target.Name, created);
        return created;
    }

    private RubyClass OpenClass(ConstantSite target, RubyModule owner, RubyValue? superclassValue)
    {
        RubyClass? superclass = null;
        if (superclassValue is { } value)
        {
            superclass = value.Reference as RubyClass ??
                throw ClassTypeError(target.Offset,
                    $"superclass must be an instance of Class (given an instance of {value.GetClass(integerClass).Name})");
        }

        RubyClass rubyClass;
        if (owner.TryGetOwnConstant(target.Name, out var existing))
        {
            rubyClass = existing.Reference as RubyClass ??
                throw ClassTypeError(target.Offset, $"{target.Name} is not a class");
            if (superclass is not null && rubyClass.Superclass != superclass)
                throw ClassTypeError(target.Offset, $"superclass mismatch for class {target.Name}");
        }
        else
        {
            if (superclass == classClass)
                throw ClassTypeError(target.Offset, "can't make subclass of Class");

            rubyClass = new RubyClass(QualifiedConstantName(owner, target.Name), classClass, superclass ?? objectClass);
            owner.SetConstant(target.Name, rubyClass);
        }

        // Class-side inheritance is observable before a subclass explicitly
        // opens its eigenclass, so establish its cached lookup class now.
        GetSingletonClass(rubyClass, target.Offset);
        return rubyClass;
    }

    private RubyClass GetSingletonClass(RubyValue target, int offset)
    {
        if (target.Reference is not { } instance ||
            instance is RubyInteger or RubyFloat or RubySymbol or RubyString { IsInterned: true })
            throw ClassTypeError(offset, "can't define singleton");
        if (instance == nil || instance == rubyTrue || instance == rubyFalse)
            return instance.Class;
        if (instance.SingletonClass is { } singleton)
            return singleton;

        return instance.GetOrCreateSingletonClass(() =>
        {
            var superclass = instance is RubyClass rubyClass
                ? rubyClass.Superclass is { } parent ? GetSingletonClass(parent, offset) : classClass
                : instance.Class;
            var singletonClass = new RubyClass($"#<Class:{Describe(target)}>", classClass, superclass) { IsSingletonClass = true };
            if (instance is RubyRange { IsFrozen: true } or RubyString { IsFrozen: true })
                GuardFrozenSingleton(instance, singletonClass, offset);
            return singletonClass;
        });
    }

    private void GuardFrozenSingleton(RubyObject instance, RubyClass singleton, int offset)
    {
        singleton.FrozenSingletonMutation = methodTable => methodTable
            ? FrozenSingletonMethodError(instance)
            : FrozenWriteError(singleton, null, offset);
    }

    private RubyRaisedException FrozenSingletonMethodError(RubyObject receiver)
    {
        var message = InspectDiagnostic("can't modify frozen object: ", ObjectAsString(receiver));
        var error = CreateException(frozenErrorClass, [message], null);
        error.WriteInstanceVariable("receiver", receiver);
        return new RubyRaisedException(error, -1);
    }

    private RubyValue ReadConstant(ConstantSite read, RubyModule owner, ExecutionFrame frame)
    {
        if (!read.Qualified)
        {
            for (var scope = frame.ConstantScope; scope is not null; scope = scope.Outer)
                if (scope.Namespace.TryGetOwnConstant(read.Name, out var local))
                    return local;
        }

        if (owner.TryGetOwnConstant(read.Name, out var own))
            return own;

        foreach (var entry in owner.Ancestors())
        {
            var ancestor = entry.Module;
            if (ancestor == owner)
                continue;
            // Object's top-level constants are visible to unqualified lookup in
            // its descendants. A qualified lookup on a descendant skips Object.
            if (read.Qualified && ancestor == objectClass && owner != objectClass)
                continue;

            if (ancestor.TryGetOwnConstant(read.Name, out var value))
                return value;
        }

        if (!read.Qualified && owner is not RubyClass &&
            objectClass.TryGetOwnConstant(read.Name, out var topLevel))
            return topLevel;

        throw CreateNameError(read.Offset, nameErrorClass, read.Name, owner,
            $"uninitialized constant {QualifiedConstantName(owner, read.Name)}");
    }

    private RubyModule ResolveConstantNamespace(ConstantSite constant, ExecutionFrame frame, RubyValue? parent)
    {
        if (!constant.Qualified)
            return frame.ConstantScope?.Namespace ?? objectClass;
        if (parent is not { } value)
            return objectClass;

        return value.Reference as RubyModule ??
            throw ClassTypeError(constant.Offset, $"{Describe(value)} is not a class/module");
    }

    private string QualifiedConstantName(RubyModule owner, string name) =>
        owner == objectClass ? name : $"{owner.Name}::{name}";

    private RubyRaisedException ClassTypeError(int offset, string message) =>
        new(new RubyException(typeErrorClass, message), offset);
}
