using static DotRuby.Interpreter.ExecutionPlan;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private sealed record ConstantScope(RubyModule Namespace, ConstantScope? Outer);

    private RubyValue ModuleIncludes(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw FixedArgumentError(arguments.Length, 1, block);

        var value = arguments[0];
        if (value.Reference is not RubyModule target || target is RubyClass)
        {
            var literal = value.Reference == nil ? "nil" : value.Reference == rubyTrue ? "true" :
                value.Reference == rubyFalse ? "false" : null;
            if (literal is not null)
                throw CreateBinaryMessageError(typeErrorClass, $"wrong argument type {literal} (expected Module)", block);
            var type = ObjectAsString(value.GetClass(integerClass), initializeArityError: true);
            var message = InspectDiagnostic("wrong argument type ", type, " (expected Module)");
            throw new RubyRaisedException(CreateException(typeErrorClass, [message], block), -1);
        }

        foreach (var module in IncludedModules(receiver))
            if (module == target)
                return rubyTrue;
        return rubyFalse;
    }

    private RubyValue ModuleIncludedModules(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        var modules = IncludedModules(receiver).Select(module => (RubyValue)module).ToArray();
        return new RubyArray(arrayClass, modules).WithNativeDefaultGrowth();
    }

    private static IEnumerable<RubyModule> IncludedModules(RubyValue receiver)
    {
        // Ancestors skips prepend heads. Only embedded entries have a host, even
        // when a prepend puts the receiver's own origin after a mixin.
        foreach (var entry in ((RubyModule)receiver.Reference!).Ancestors())
            if (entry.Host is not null)
                yield return entry.Module;
    }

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
                : instance.LookupClass;
            var singletonClass = new RubyClass($"#<Class:{Describe(target)}>", classClass, superclass)
                { AttachedObject = instance };
            if (instance.IsExplicitlyFrozen ||
                instance is RubyRational or RubyRange { IsFrozen: true } or RubyString { IsFrozen: true } or
                RubyArray { IsFrozen: true } or RubyHash { IsFrozen: true })
                GuardFrozenSingleton(instance, singletonClass, offset);
            return singletonClass;
        });
    }

    private RubyClass OpenSingletonClass(RubyValue target, int offset)
    {
        var singleton = GetSingletonClass(target, offset);
        // An explicit opening copies the frozen flag of an attached eigenclass.
        // Ordinary class-side lookup may create or use the metaclass without doing this.
        if (target.Reference is RubyClass { FrozenSingletonMutation: not null } attached &&
            singleton.FrozenSingletonMutation is null)
            GuardFrozenSingleton(attached, singleton, offset);
        return singleton;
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
