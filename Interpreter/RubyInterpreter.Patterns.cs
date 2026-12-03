using static DotRuby.Interpreter.ExecutionPlan;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private abstract record BytecodePattern;
    private sealed record TestValue(BytecodeProgram Value) : BytecodePattern;
    private sealed record BindValue(LocalSlot Slot, BytecodePattern? Inner) : BytecodePattern;
    private sealed record TestEither(BytecodePattern Left, BytecodePattern Right) : BytecodePattern;
    private sealed record TestSequence(BytecodeProgram? Type, BytecodePattern[] Required, BytecodePattern? Rest,
        BytecodePattern[] Post) : BytecodePattern;
    private sealed record TestFind(BytecodeProgram? Type, BytecodePattern Left, BytecodePattern[] Required,
        BytecodePattern Right) : BytecodePattern;
    private sealed record TestHash(BytecodeProgram? Type, HashTestEntry[] Entries, BytecodePattern? Rest, bool Exact)
        : BytecodePattern;
    private sealed record HashTestEntry(BytecodeProgram Key, BytecodePattern Pattern);
    private sealed class PatternCache(RubyClass type) : RubyObject(type)
    {
        public bool CheckedArray { get; set; }
        public RubyArray? Array { get; set; }
        public (RubyValue Matchee, RubyValue Key)? MissingKey { get; set; }
    }

    private sealed record IgnoreValue : BytecodePattern;

    private bool MatchesPattern(BytecodePattern pattern, RubyValue value, ExecutionFrame frame, int offset, PatternCache cache, bool root = true)
    {
        switch (pattern)
        {
            case IgnoreValue:
                return true;
            case TestValue test:
                return MatchesCase(ExecuteBytecode(test.Value, frame), value, frame, offset);
            case BindValue bind:
                if (bind.Inner is not null && !MatchesPattern(bind.Inner, value, frame, offset, cache, root))
                    return false;
                frame.Set(bind.Slot, value);
                return true;
            case TestEither either:
                if (MatchesPattern(either.Left, value, frame, offset, cache, root))
                    return true;
                cache.MissingKey = null;
                return MatchesPattern(either.Right, value, frame, offset, cache, root);
            case TestSequence sequence:
                return MatchesSequence(sequence, value, frame, offset, cache, root);
            case TestFind find:
                return MatchesFind(find, value, frame, offset, cache, root);
            case TestHash hash:
                return MatchesHash(hash, value, frame, offset, cache);
            default:
                throw new InvalidOperationException("Invalid bytecode pattern.");
        }
    }

    private RubyArray? DeconstructArray(BytecodeProgram? type, RubyValue value, ExecutionFrame frame, int offset,
        PatternCache cache, bool root)
    {
        if (type is not null && !MatchesCase(ExecuteBytecode(type, frame), value, frame, offset))
            return null;
        if (root && cache.CheckedArray)
            return cache.Array;

        var method = GetLookupClass(value).FindMethod("deconstruct");
        RubyArray? array = null;
        if (method is { } resolved && !resolved.IsPrivate)
            array = resolved.Invoke(value, []).Reference as RubyArray ??
                throw ClassTypeError(offset, "deconstruct must return Array");
        if (root)
        {
            cache.CheckedArray = true;
            cache.Array = array;
        }

        return array;
    }

    private bool MatchesSequence(TestSequence pattern, RubyValue value, ExecutionFrame frame, int offset,
        PatternCache cache, bool root)
    {
        if (DeconstructArray(pattern.Type, value, frame, offset, cache, root) is not { } array)
            return false;

        var items = array.Elements;
        var minimum = pattern.Required.Length + pattern.Post.Length;
        if (items.Length < minimum || (pattern.Rest is null && items.Length != minimum))
            return false;
        for (var i = 0; i < pattern.Required.Length; i++)
            if (!MatchesPattern(pattern.Required[i], i < array.Count ? array[i] : nil, frame, offset, cache, root: false))
                return false;
        var restLength = array.Count - minimum;
        var postStart = pattern.Rest is null ? pattern.Required.Length : pattern.Required.Length + restLength;
        if (pattern.Rest is { } rest and not IgnoreValue &&
            !MatchesPattern(rest, PatternArraySubsequence(array, pattern.Required.Length, restLength),
                frame, offset, cache, root: false))
            return false;

        for (var i = 0; i < pattern.Post.Length; i++)
            if (!MatchesPattern(pattern.Post[i], postStart + i >= 0 && postStart + i < array.Count ? array[postStart + i] : nil,
                frame, offset, cache, root: false))
                return false;
        return true;
    }

    private bool MatchesFind(TestFind pattern, RubyValue value, ExecutionFrame frame, int offset,
        PatternCache cache, bool root)
    {
        if (DeconstructArray(pattern.Type, value, frame, offset, cache, root) is not { } array)
            return false;

        var items = array.Elements;
        for (var start = 0; start <= items.Length - pattern.Required.Length; start++)
        {
            cache.MissingKey = null;
            var matched = 0;
            while (matched < pattern.Required.Length &&
                MatchesPattern(pattern.Required[matched], start + matched < array.Count ? array[start + matched] : nil,
                    frame, offset, cache, root: false))
                matched++;
            if (matched != pattern.Required.Length)
                continue;

            if (pattern.Left is not IgnoreValue)
                MatchesPattern(pattern.Left, PatternArraySubsequence(array, 0, start), frame, offset, cache, root: false);
            if (pattern.Right is not IgnoreValue)
                MatchesPattern(pattern.Right, PatternArraySubsequence(array, start + matched, items.Length - start - matched), frame, offset, cache,
                    root: false);
            return true;
        }

        cache.MissingKey = null;
        return false;
    }

    private RubyValue PatternArraySubsequence(RubyArray array, int start, int length) =>
        start > array.Count || length < 0 ? nil : array.Subsequence(arrayClass, start, Math.Min(length, array.Count - start));

    private bool MatchesHash(TestHash pattern, RubyValue value, ExecutionFrame frame, int offset, PatternCache cache)
    {
        if (pattern.Type is { } type && !MatchesCase(ExecuteBytecode(type, frame), value, frame, offset))
            return false;

        var method = GetLookupClass(value).FindMethod("deconstruct_keys");
        if (method is not { } resolved || resolved.IsPrivate)
            return false;

        var keys = pattern.Entries.Select(entry => ExecuteBytecode(entry.Key, frame)).ToArray();
        RubyValue requested = pattern.Rest is not null || pattern.Exact ? nil : new RubyArray(arrayClass, keys);
        ReadOnlySpan<RubyValue> arguments = [requested];
        if (resolved.Invoke(value, arguments).Reference is not RubyHash hash)
            throw ClassTypeError(offset, "deconstruct_keys must return Hash");

        foreach (var key in keys)
        {
            if (!hash.Get(key).IsUnset)
                continue;
            cache.MissingKey = (hash, key);
            return false;
        }

        for (var i = 0; i < keys.Length; i++)
            if (!MatchesPattern(pattern.Entries[i].Pattern, hash.Get(keys[i]), frame, offset, cache, root: false))
                return false;

        if (pattern.Exact)
            return hash.Count == keys.Length;
        if (pattern.Rest is null)
            return true;

        var remainder = hash.Copy(excludedKeys: keys);
        return MatchesPattern(pattern.Rest, remainder, frame, offset, cache, root: false);
    }

    private RubyRaisedException CreatePatternError(RubyValue subject, PatternCache cache, int offset, bool singleClause)
    {
        var description = DescribeMatchValue(subject);
        if (!singleClause || cache.MissingKey is not { } missing)
            return new RubyRaisedException(new RubyException(noMatchingPatternErrorClass,
                singleClause ? $"{description}: no matching pattern" : description), offset);

        var error = new RubyException(noMatchingPatternKeyErrorClass,
            $"{description}: key not found: {DescribeMatchValue(missing.Key)}");
        error.WriteInstanceVariable("key", missing.Key);
        error.WriteInstanceVariable("matchee", missing.Matchee);
        return new RubyRaisedException(error, offset);
    }

    private RubyHash ConvertToHash(RubyValue value, int offset)
    {
        if (value.Reference is RubyHash hash)
            return hash;
        var method = GetLookupClass(value).FindMethod("to_hash");
        if (method is null)
            throw ClassTypeError(offset, $"no implicit conversion of {value.GetClass(integerClass).Name} into Hash");
        return method.Value.Invoke(value, []).Reference as RubyHash ??
            throw ClassTypeError(offset, "to_hash must return Hash");
    }

    private string DescribeMatchValue(RubyValue value) =>
        DescribeMatchValue(value, new HashSet<RubyObject>(ReferenceEqualityComparer.Instance));

    private string DescribeMatchValue(RubyValue value, HashSet<RubyObject> active) => value.Reference switch
    {
        RubyHash hash => DescribeMatchHash(hash, active),
        RubyArray array => DescribeMatchArray(array, active),
        RubySymbol symbol => DescribeSymbol(symbol),
        RubyString text => RubyStringFormatter.Quote(text),
        _ when value.Reference == nil => "nil",
        _ => ConvertToString(value).Value
    };

    private string DescribeMatchHash(RubyHash hash, HashSet<RubyObject> active)
    {
        if (!active.Add(hash))
            return "{...}";

        try
        {
            return $"{{{string.Join(", ", hash.Entries.Select(entry =>
                $"{DescribeMatchValue(entry.Key, active)}=>{DescribeMatchValue(entry.Value, active)}"))}}}";
        }
        finally
        {
            active.Remove(hash);
        }
    }

    private string DescribeMatchArray(RubyArray array, HashSet<RubyObject> active)
    {
        if (!active.Add(array))
            return "[...]";

        try
        {
            var items = new string[array.Count];
            for (var i = 0; i < items.Length; i++)
                items[i] = DescribeMatchValue(array[i], active);
            return $"[{string.Join(", ", items)}]";
        }
        finally
        {
            active.Remove(array);
        }
    }

    private sealed partial class BytecodeCompiler
    {
        private void CompilePatternCase(PatternCase choice)
        {
            CompileExpression(choice.Subject);
            Emit(new Instruction(Opcode.PatternCache), stackChange: 1);
            var subjectDepth = depth;
            var completed = new List<int>();
            foreach (var clause in choice.Clauses)
            {
                Emit(new Instruction(Opcode.PatternMatch, patterns.Count, choice.Offset), stackChange: 1);
                patterns.Add(CompilePattern(clause.Pattern));
                var noMatch = Emit(new Instruction(Opcode.JumpIfFalse), stackChange: -1);
                int? guardFailed = null;
                if (clause.Guard is { } guard)
                {
                    CompileExpression(guard);
                    guardFailed = Emit(new Instruction(clause.Negated ? Opcode.JumpIfTrue : Opcode.JumpIfFalse),
                        stackChange: -1);
                }

                Emit(new Instruction(Opcode.Pop), stackChange: -1);
                Emit(new Instruction(Opcode.Pop), stackChange: -1);
                CompileExpression(clause.Body);
                completed.Add(Emit(new Instruction(Opcode.Jump)));
                Patch(noMatch);
                if (guardFailed is { } jump)
                    Patch(jump);
                depth = subjectDepth;
            }

            if (choice.Else is { } alternative)
            {
                Emit(new Instruction(Opcode.Pop), stackChange: -1);
                Emit(new Instruction(Opcode.Pop), stackChange: -1);
                CompileExpression(alternative);
            }
            else
            {
                Emit(new Instruction(Opcode.NoMatch, choice.Offset, choice.Clauses.Length == 1 ? 1 : 0), stackChange: -1);
            }

            foreach (var exit in completed)
                Patch(exit);
        }

        private BytecodePattern CompilePattern(Pattern pattern)
        {
            BytecodeProgram CompileValue(Expression expression) =>
                new BytecodeCompiler(optimizeRootLambdaExits: optimizeRootLambdaExits, regionParent: this,
                    retryTarget: retryTarget, sourceContext: sourceContext).Compile(expression, 0);

            return pattern switch
            {
                ValuePattern value => new TestValue(CompileValue(value.Value)),
                BindingPattern bind => new BindValue(bind.Slot, bind.Inner is null ? null : CompilePattern(bind.Inner)),
                EitherPattern either => new TestEither(CompilePattern(either.Left), CompilePattern(either.Right)),
                SequencePattern sequence => new TestSequence(sequence.Type is null ? null : CompileValue(sequence.Type),
                    sequence.Required.Select(CompilePattern).ToArray(),
                    sequence.Rest is null ? null : CompilePattern(sequence.Rest),
                    sequence.Post.Select(CompilePattern).ToArray()),
                FindPattern find => new TestFind(find.Type is null ? null : CompileValue(find.Type),
                    CompilePattern(find.Left), find.Required.Select(CompilePattern).ToArray(), CompilePattern(find.Right)),
                HashPattern hash => new TestHash(hash.Type is null ? null : CompileValue(hash.Type),
                    hash.Entries.Select(entry => new HashTestEntry(CompileValue(entry.Key), CompilePattern(entry.Value))).ToArray(),
                    hash.Rest is null ? null : CompilePattern(hash.Rest), hash.Exact),
                IgnorePattern => new IgnoreValue(),
                _ => throw new InvalidOperationException("Invalid pattern plan.")
            };
        }
    }
}
