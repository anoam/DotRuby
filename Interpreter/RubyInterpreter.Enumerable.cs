using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly RubyMethod defaultMethodMissing;

    // rb_iter_break is not a Ruby exception: rescue Exception must not see it,
    // while the ordinary VM finally path still executes each's ensure clauses.
    private sealed class EnumerableIterationStop(object target) : Exception
    {
        internal object Target { get; } = target;
    }

    private RubyValue EnumerableFind(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, string name)
    {
        arguments = CaptureEnumerableArguments(arguments, out var originalKeywords);
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, name, arguments.ToArray(),
                RubyMethodEnumeratorSize.Unsized) { OriginalKeywords = originalKeywords };

        var ifNone = arguments.IsEmpty ? (RubyValue)nil : arguments[0];
        var target = new object();
        var active = true;
        var returning = false;
        var found = false;
        RubyValue result = nil;
        try
        {
            try
            {
                InvokeEnumerableProtocol(receiver, "each", [], values =>
                {
                    values = RubyMethod.StripKeywords(values);
                    // Pack multi-yields once: the predicate and return value see
                    // the same array, including any mutations by the predicate.
                    RubyValue entry = values.Length switch
                    {
                        0 => nil,
                        1 => values[0],
                        _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
                    };
                    if (IsTruthy(values.IsEmpty ? block([]) : block([entry])))
                    {
                        result = entry;
                        found = true;
                        if (!active)
                        {
                            // The each target has unwound, but find can still
                            // be on the stack while if_none.call runs. Native
                            // emits an uncaught break tag in that interval.
                            if (returning)
                                throw new RubyExecutionException("unexpected break");
                            throw LocalJumpError("unexpected break");
                        }
                        throw new EnumerableIterationStop(target);
                    }
                    return nil;
                });
            }
            catch (EnumerableIterationStop stop) when (ReferenceEquals(stop.Target, target))
            {
            }
        }
        finally
        {
            active = false;
        }
        // An each ensure can replace a previous match or suppress the abort by
        // returning. The memo remains authoritative, not each's return value.
        if (found)
            return result;
        if (ifNone.Reference == nil)
            return nil;
        returning = true;
        try { return InvokeEnumerableProtocol(ifNone, "call", [], null); }
        finally { returning = false; }
    }

    private RubyValue EnumerableMap(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, string name)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, name, [],
                RubyMethodEnumeratorSize.EnumerableSize);

        // rb_ary_new followed by one rb_ary_push per yield: keep both the
        // default native slot and live growth, including escaped callbacks.
        var result = new RubyArray(arrayClass, []);
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            // collect_i passes positional argc/argv to ordinary block binding.
            var value = block(RubyMethod.StripKeywords(values));
            CheckArrayMutable(result);
            result.Append(value);
            return nil;
        });
        return result;
    }

    private static ReadOnlySpan<RubyValue> CaptureEnumerableArguments(ReadOnlySpan<RubyValue> arguments,
        out bool originalKeywords)
    {
        originalKeywords = false;
        if (!arguments.IsEmpty && arguments[^1].Reference is RubyHash { IsKeywordArguments: true } keywords)
        {
            // A saved Hash can become empty between replays. Clear its flag
            // even when the native C entry drops it, so aliases stay positional.
            keywords.ClearKeywordFlag();
            originalKeywords = keywords.Count != 0;
            if (!originalKeywords)
                arguments = arguments[..^1];
        }
        return arguments;
    }

    private RubyValue EnumerableEachEntry(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block)
    {
        arguments = CaptureEnumerableArguments(arguments, out var originalKeywords);
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "each_entry", arguments.ToArray(),
                RubyMethodEnumeratorSize.EnumerableSizeWithArguments) { OriginalKeywords = originalKeywords };

        InvokeEnumerableProtocol(receiver, "each", arguments, values =>
        {
            values = RubyMethod.StripKeywords(values);
            // enum_yield keeps zero argc; a multi-yield passes one packed Array.
            if (values.IsEmpty)
                block([]);
            else
            {
                var entry = values.Length == 1
                    ? values[0]
                    : new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length);
                block([entry]);
            }
            return nil;
        });
        return receiver;
    }

    private RubyValue EnumerableEachWithIndex(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block)
    {
        if (block is null)
        {
            var keywords = !arguments.IsEmpty && arguments[^1].Reference is RubyHash { IsKeywordArguments: true };
            if (keywords) ((RubyHash)arguments[^1].Reference!).ClearKeywordFlag();
            return new RubyMethodEnumerator(enumeratorClass, receiver, "each_with_index", arguments.ToArray(),
                RubyMethodEnumeratorSize.EnumerableSizeWithArguments)
            {
                OriginalKeywords = keywords
            };
        }

        // enum_each_with_index uses rb_block_call, without keyword forwarding.
        // Keep the original Hash identity and mutations across Enumerator runs.
        arguments = RubyMethod.StripKeywords(arguments);
        BigInteger index = 0;
        InvokeEnumerableProtocol(receiver, "each", arguments, values =>
        {
            var captured = RubyValue.FromInteger(index, integerClass);
            index++;
            values = RubyMethod.StripKeywords(values);
            RubyValue entry = values.Length switch
            {
                0 => nil,
                1 => values[0],
                _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
            };
            return block([entry, captured]);
        });
        return receiver;
    }

    private RubyValue EnumerableEachWithObject(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block)
    {
        // Fixed-arity C entry converts nonempty keywords to one positional
        // memo. RETURN_SIZED_ENUMERATOR keeps kw_splat for that argument.
        var keywords = !arguments.IsEmpty &&
            arguments[^1].Reference is RubyHash { IsKeywordArguments: true, Count: > 0 };
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.Length != 1) throw ArgumentError(arguments.Length, "1");
        var memo = arguments[0];
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "each_with_object", [memo],
                RubyMethodEnumeratorSize.EnumerableSizeWithArguments) { OriginalKeywords = keywords };

        // Unlike each_with_index, no original arguments are passed to each.
        // The captured memo and block also remain valid for escaped callbacks.
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            RubyValue entry = values.Length switch
            {
                0 => nil,
                1 => values[0],
                _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
            };
            return block([entry, memo]);
        });
        return memo;
    }

    private RubyValue EnumerableFilterMap(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "filter_map", [],
                RubyMethodEnumeratorSize.EnumerableSize);

        var result = new RubyArray(arrayClass, []);
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            // filter_map_i passes positional argc/argv to ordinary block binding.
            var value = block(RubyMethod.StripKeywords(values));
            if (IsTruthy(value))
            {
                // Retained callbacks append to this same result. Native checks
                // frozen only on an actual push, after the block has run.
                CheckArrayMutable(result);
                result.Append(value);
            }
            return nil;
        });
        return result;
    }

    private RubyValue EnumerableFlatMap(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, string name)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, name, [],
                RubyMethodEnumeratorSize.EnumerableSize);

        var result = new RubyArray(arrayClass, []);
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            // flat_map_i binds positional yields before converting the block result.
            var value = block(RubyMethod.StripKeywords(values));
            var converted = value.Reference is RubyArray ? value : CheckNativeProtocol(value, "to_ary", []);
            if (converted.IsUnset || converted.HasSameIdentity(nil))
            {
                CheckArrayMutable(result);
                result.Append(value);
            }
            else if (converted.Reference is RubyArray array)
            {
                // One native batch concat per return, including self-aliasing.
                // Empty concat does not enter splice or check frozen.
                AppendConvertedArray(result, result, array);
            }
            else
            {
                var className = value.GetClass(integerClass).Name;
                throw ClassTypeError(-1,
                    $"can't convert {className} to Array ({className}#to_ary gives {converted.GetClass(integerClass).Name})");
            }
            return nil;
        });
        return result;
    }

    private RubyValue EnumerableSelect(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, string name)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, name, [],
                RubyMethodEnumeratorSize.EnumerableSize);

        var result = new RubyArray(arrayClass, []);
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            // find_all_i captures the entry before enum_yield. Predicate
            // mutations of a packed tuple must remain in the selected entry.
            RubyValue entry = values.Length switch
            {
                0 => nil,
                1 => values[0],
                _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
            };
            if (IsTruthy(values.IsEmpty ? block([]) : block([entry])))
            {
                // A retained callback still owns this same result. Native
                // rb_ary_push checks frozen only when the predicate selects.
                CheckArrayMutable(result);
                result.Append(entry);
            }
            return nil;
        });
        return result;
    }

    private RubyValue EnumerableReject(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "reject", [],
                RubyMethodEnumeratorSize.EnumerableSize);

        var result = new RubyArray(arrayClass, []);
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            // reject_i packs once before enum_yield, so binding conversion and
            // predicate mutation cannot replace the entry kept by the result.
            RubyValue entry = values.Length switch
            {
                0 => nil,
                1 => values[0],
                _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
            };
            if (!IsTruthy(values.IsEmpty ? block([]) : block([entry])))
            {
                // Escaped callbacks keep this same array alive. A truthy
                // predicate skips rb_ary_push, including its frozen check.
                CheckArrayMutable(result);
                result.Append(entry);
            }
            return nil;
        });
        return result;
    }

    private RubyValue InvokeEnumerableProtocol(RubyValue receiver, string name,
        ReadOnlySpan<RubyValue> arguments, RubyBlock? block) =>
        InvokeEnumerableProtocolCore(receiver, name, arguments, block, initializeArityError: false);

    private RubyValue InvokeEnumerableProtocolCore(RubyValue receiver, string name,
        ReadOnlySpan<RubyValue> arguments, RubyBlock? block, bool initializeArityError)
    {
        var lookup = GetLookupClass(receiver);
        if (lookup.FindMethod(name) is { } method)
            return InvokeProtocolHook(method, receiver, arguments, initializeArityError, block);
        // A protocol miss supersedes the reason for an enclosing Range hook.
        missingCall = MissingCall.Protocol;
        var missingArguments = new RubyValue[arguments.Length + 1];
        missingArguments[0] = InternSymbol(name);
        arguments.CopyTo(missingArguments.AsSpan(1));
        return InvokeProtocolHook(lookup.FindMethod("method_missing")!.Value, receiver, missingArguments,
            initializeArityError, block);
    }
}
