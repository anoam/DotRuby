namespace DotRuby.Interpreter;

public class RubyObject
{
    private OrderedDictionary<InstanceVariableKey, RubyValue>? instanceVariables;
    private RubyClass? singletonClass;

    internal RubyObject(RubyClass? rubyClass, RubyClass? lookupClass = null)
    {
        // During bootstrap, Class is the only object whose class is itself.
        Class = rubyClass ?? (RubyClass)this;
        singletonClass = lookupClass;
    }

    public RubyClass Class { get; }
    // Arithmetic can inherit a raw eigenclass from its receiver. Only an
    // eigenclass attached to this object counts as its own singleton class.
    internal RubyClass LookupClass => singletonClass ?? Class;
    internal RubyClass? SingletonClass => singletonClass?.AttachedObject == this ? singletonClass : null;
    internal bool IsExplicitlyFrozen { get; set; }
    internal bool HasInstanceVariables => instanceVariables is not null;

    internal RubyClass GetOrCreateSingletonClass(Func<RubyClass> create) => SingletonClass ?? (singletonClass = create());

    internal InstanceVariableKey[] SnapshotInstanceVariableNames() => instanceVariables?.Keys.ToArray() ?? [];

    internal RubyValue ReadInstanceVariable(string name) => ReadInstanceVariableSlot(new(name));

    internal void WriteInstanceVariable(string name, RubyValue value) =>
        WriteInstanceVariableSlot(new(name), value);

    internal RubyValue ReadInstanceVariableSlot(InstanceVariableKey name) =>
        instanceVariables is not null && instanceVariables.TryGetValue(name, out var value) ? value : default;

    internal void WriteInstanceVariableSlot(InstanceVariableKey name, RubyValue value) =>
        (instanceVariables ??= new())[name] = value;

    internal RubyValue RemoveInstanceVariableSlot(InstanceVariableKey name)
    {
        if (instanceVariables is null || !instanceVariables.Remove(name, out var value))
            return default;
        if (instanceVariables.Count == 0)
            instanceVariables = null;
        return value;
    }

    internal void CopyInstanceVariablesTo(RubyObject destination)
    {
        if (instanceVariables is not null)
            destination.instanceVariables = new(instanceVariables);
    }
}

public class RubyModule : RubyObject
{
    private enum MethodEntryKind { Missing, Method, VisibilityOverride, Undefined }
    private readonly record struct MethodEntry(MethodEntryKind Kind, RubyMethod? Method = null,
        RubyMethodVisibility Visibility = RubyMethodVisibility.Public)
    {
        public static MethodEntry Definition(RubyMethod method) => new(MethodEntryKind.Method, method);
        public static MethodEntry VisibilityMask(RubyMethodVisibility visibility) =>
            new(MethodEntryKind.VisibilityOverride, Visibility: visibility);
        public static MethodEntry Undefined { get; } = new(MethodEntryKind.Undefined);
    }

    // One method table deliberately represents definitions, inherited visibility
    // overlays, and undef tombstones. Ordinary lookup performs one probe per
    // ancestor rather than probing parallel optional tables.
    private readonly Dictionary<string, MethodEntry> methods = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RubyValue> constants = new(StringComparer.Ordinal);
    private readonly List<AncestorEntry> ancestors;
    private readonly List<AncestorEntry> embeddings = [];
    private readonly AncestorEntry origin;

    internal RubyModule(string name, RubyClass? rubyClass) : base(rubyClass)
    {
        Name = name;
        FrameBlocks = rubyClass?.FrameBlocks ?? new RubyFrameBlocks();
        origin = new AncestorEntry(this);
        ancestors = [origin];
    }

    public string Name { get; }
    internal RubyFrameBlocks FrameBlocks { get; }

    internal IEnumerable<string> OwnMethodNames => methods.Keys;
    internal IEnumerable<string> OwnConstantNames => constants.Keys;

    // A singleton class opened after its object froze inherits the write guards.
    internal Func<bool, RubyRaisedException>? FrozenSingletonMutation { get; set; }
    internal void CheckSingletonMutable(bool methodTable)
    {
        if (FrozenSingletonMutation is { } guard)
            throw guard(methodTable);
    }

    internal void DefineMethod(string name, RubyMethod method)
    {
        CheckSingletonMutable(methodTable: true);
        methods[name] = MethodEntry.Definition(method);
    }

    internal void UndefineMethod(string name)
    {
        CheckSingletonMutable(methodTable: true);
        methods[name] = MethodEntry.Undefined;
    }

    internal bool SetOwnMethodVisibility(string name, RubyMethodVisibility visibility)
    {
        CheckSingletonMutable(methodTable: false);
        if (!methods.TryGetValue(name, out var entry) || entry.Kind != MethodEntryKind.Method)
            return false;
        if (entry.Method!.Visibility != visibility)
            methods[name] = MethodEntry.Definition(entry.Method.WithVisibility(visibility));
        return true;
    }

    internal bool SetMethodVisibility(string name, RubyMethodVisibility visibility)
    {
        if (SetOwnMethodVisibility(name, visibility))
            return true;
        if (FindMethod(name) is null)
            return false;
        SetInheritedMethodVisibility(name, visibility);
        return true;
    }

    internal void SetInheritedMethodVisibility(string name, RubyMethodVisibility visibility) =>
        methods[name] = MethodEntry.VisibilityMask(visibility);

    internal ResolvedMethod? FindMethodAtOrigin(string name) => FindMethodFrom(name, origin);

    internal RubyMethod? FindOwnMethod(string name) => methods.TryGetValue(name, out var entry) &&
        entry.Kind == MethodEntryKind.Method ? entry.Method : null;

    internal bool TryGetOwnConstant(string name, out RubyValue value) => constants.TryGetValue(name, out value);

    internal void SetConstant(string name, RubyValue value)
    {
        CheckSingletonMutable(methodTable: false);
        constants[name] = value;
    }

    internal IEnumerable<AncestorEntry> Ancestors()
    {
        for (RubyModule? current = this; current is not null; current = (current as RubyClass)?.Superclass)
            foreach (var entry in current.ancestors)
                if (entry.Origin == entry)
                    yield return entry;
    }

    internal void Include(RubyModule module) => AddMixin(module, prepend: false);

    internal void AddMixin(RubyModule module, bool prepend)
    {
        CheckSingletonMutable(methodTable: true);
        if (module.ancestors.Any(entry => entry.Module == this))
            throw new RubyExecutionException($"cyclic {(prepend ? "prepend" : "include")} detected");

        if (prepend && ancestors[0] == origin)
        {
            InsertPrependHead(origin);
            // Copies made before the first prepend acquire a head in place.
            // Keep the method-bearing entry intact for active super calls.
            for (var i = 0; i < embeddings.Count; i++)
            {
                var embedding = embeddings[i];
                embeddings[i] = embedding.Host!.InsertPrependHead(embedding);
            }
        }

        InsertMixin(module, prepend, ancestors[0]);
        for (var i = embeddings.Count - 1; i >= 0; i--)
        {
            var embedding = embeddings[i];
            var host = embedding.Host!;
            var start = host.ancestors.IndexOf(embedding) + 1;
            // A late include skips this entire copy if the requested module
            // already occurs downstream, even when its dependencies are shared.
            if (!prepend && (host.ancestors.FindIndex(start, entry => entry.Module == module) >= 0 ||
                (host as RubyClass)?.Superclass?.Ancestors().Any(entry => entry.Module == module) == true))
                continue;
            host.InsertMixin(module, prepend, embedding, start);
        }
    }

    private AncestorEntry InsertPrependHead(AncestorEntry methodOrigin)
    {
        var head = new AncestorEntry(methodOrigin.Module, this, isPrependHead: true) { Origin = methodOrigin };
        ancestors.Insert(ancestors.IndexOf(methodOrigin), head);
        return head;
    }

    private void InsertMixin(RubyModule module, bool prepend, AncestorEntry head, int searchStart = 1)
    {
        var originIndex = ancestors.IndexOf(head.Origin);
        var position = prepend ? searchStart : originIndex + 1;
        var searchToEnd = !prepend || head == head.Origin;
        var searchEnd = searchToEnd ? ancestors.Count : originIndex;
        // A separate origin copy is also registered as an embedding when a module
        // already has prepends at copy time. Its first prepend goes just after it.
        var skipSearch = prepend && head == head.Origin;
        Stack<(AncestorEntry Origin, AncestorEntry Head)>? pendingOrigins = null;
        foreach (var entry in module.ancestors)
        {
            if (!skipSearch)
            {
                var duplicate = ancestors.FindIndex(searchStart, searchEnd - searchStart, entry.SharesTable);
                if (duplicate >= 0)
                {
                    if (duplicate >= position)
                        position = duplicate + 1;
                    continue;
                }
                if (searchToEnd && HasInheritedTable(entry))
                    continue;
            }

            skipSearch = false;
            var copy = new AncestorEntry(entry.Module, this, entry.IsPrependHead);
            ancestors.Insert(position++, copy);
            searchEnd++;
            entry.Module.embeddings.Add(copy);
            if (entry.Origin != entry)
                (pendingOrigins ??= new()).Push((entry.Origin, copy));
            else if (pendingOrigins?.TryPeek(out var pending) == true && pending.Origin == entry)
                pendingOrigins.Pop().Head.Origin = copy;
        }
    }

    private bool HasInheritedTable(AncestorEntry entry)
    {
        for (var parent = (this as RubyClass)?.Superclass; parent is not null; parent = parent.Superclass)
            if (parent.ancestors.Exists(entry.SharesTable))
                return true;
        return false;
    }

    internal ResolvedMethod? FindMethod(string name, AncestorEntry? after = null) =>
        FindMethodCore(name, after, includeStart: false);

    internal ResolvedMethod? FindMethodFrom(string name, AncestorEntry start) =>
        FindMethodCore(name, start, includeStart: true);

    private ResolvedMethod? FindMethodCore(string name, AncestorEntry? after, bool includeStart)
    {
        (RubyMethodVisibility Visibility, AncestorEntry Owner)? visibilityOverride = null;
        for (RubyModule? current = this; current is not null; current = (current as RubyClass)?.Superclass)
        {
            foreach (var entry in current.ancestors)
            {
                if (after is not null)
                {
                    if (entry != after) continue;
                    after = null;
                    if (!includeStart) continue;
                }

                if (entry.IsPrependHead || !entry.Module.methods.TryGetValue(name, out var methodEntry))
                    continue;
                switch (methodEntry.Kind)
                {
                    case MethodEntryKind.Undefined:
                        return null;
                    case MethodEntryKind.VisibilityOverride when visibilityOverride is null:
                        visibilityOverride = (methodEntry.Visibility, entry);
                        break;
                    case MethodEntryKind.Method:
                        var method = methodEntry.Method!;
                        if (method.ExcludedReceiverClasses is { } excluded && InheritsAny(excluded))
                            continue;
                        return new ResolvedMethod(method, entry,
                            visibilityOverride?.Visibility ?? method.Visibility,
                            visibilityOverride?.Owner ?? entry);
                }
            }
        }

        return null;
    }

    private bool InheritsAny(RubyClass[] required)
    {
        for (var type = this as RubyClass; type is not null; type = type.Superclass)
            if (Array.IndexOf(required, type) >= 0) return true;
        return false;
    }
}

public class RubyClass : RubyModule
{
    internal RubyClass(string name, RubyClass? rubyClass, RubyClass? superclass = null)
        : base(name, rubyClass)
    {
        Superclass = superclass;
        SupportsOrdinaryAllocation = superclass?.SupportsOrdinaryAllocation ?? true;
    }

    public RubyClass? Superclass { get; private set; }
    internal bool SupportsOrdinaryAllocation { get; set; }
    internal RubyObject? AttachedObject { get; init; }
    internal bool IsSingletonClass => AttachedObject is not null;

    internal static (RubyClassClass Class, RubyModuleClass Module, RubyClass Object) CreateClassHierarchy()
    {
        var classClass = new RubyClassClass();
        var basicObject = new RubyClass("BasicObject", classClass);
        var objectClass = new RubyClass("Object", classClass, basicObject);
        var moduleClass = new RubyModuleClass(classClass, objectClass);
        classClass.Superclass = moduleClass;
        return (classClass, moduleClass, objectClass);
    }

}

internal sealed class AncestorEntry
{
    public AncestorEntry(RubyModule module, RubyModule? host = null, bool isPrependHead = false)
    {
        Module = module;
        Host = host;
        IsPrependHead = isPrependHead;
        Origin = this;
    }

    public RubyModule Module { get; }
    public RubyModule? Host { get; }
    public bool IsPrependHead { get; }
    public AncestorEntry Origin { get; set; }

    public bool SharesTable(AncestorEntry other) =>
        Module == other.Module && IsPrependHead == other.IsPrependHead;
}

internal enum RubyMethodVisibility { Public, Private, Protected }

internal readonly record struct ResolvedMethod(RubyMethod Method, AncestorEntry Entry,
    RubyMethodVisibility Visibility, AncestorEntry VisibilityOwner)
{
    public bool IsPrivate => Visibility == RubyMethodVisibility.Private;
    public bool IsPublic => Visibility == RubyMethodVisibility.Public;
    public RubyValue Invoke(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block = null,
        SourceContext? sourceContext = null, RubyMethodDefinitionPolicy? definitionPolicy = null) =>
        Method.Invoke(receiver, arguments, block, Entry, sourceContext, definitionPolicy);
}

internal sealed class RubyString : RubyObject
{
    // Arrays supplied by callers are borrowed. Only internally allocated,
    // unshared backing may be written; sharing permanently revokes ownership.
    private sealed class Backing(byte[] bytes, int count, bool canMutate = false, bool borrowed = true)
    {
        public byte[] Bytes { get; } = bytes;
        // Only immutable views of a shared tail can start at a nonzero offset.
        public int Offset { get; init; }
        public int Count { get; set; } = count;
        public bool CanMutate { get; set; } = canMutate;
        public bool IsBorrowed { get; } = borrowed && !canMutate;
        public RubyString? FrozenRoot { get; set; }
    }

    private Backing? backing;
    private string? text;
    // Zero means uncached. Store the complement so empty strings can be cached.
    private int cachedUtf8Length;
    // Native interior slice! can preserve non-ASCII VALID or BROKEN after
    // deleting the last non-ASCII byte. These states remain observable until
    // an operation explicitly clears or recomputes the coderange.
    internal enum CodeRange { Unknown, SevenBit, Valid, Broken }
    private CodeRange codeRange;

    internal RubyString(RubyClass rubyClass, RubyEncoding encoding, string value) : base(rubyClass)
    {
        Encoding = encoding;
        text = value;
    }

    internal RubyString(RubyStringClass rubyClass, string value) : this(rubyClass, rubyClass.Utf8Encoding, value)
    {
    }

    internal RubyString(RubyClass rubyClass, RubyEncoding encoding, byte[] bytes) : base(rubyClass)
    {
        Encoding = encoding;
        backing = new Backing(bytes, bytes.Length);
    }

    private RubyString(RubyClass rubyClass, RubyEncoding encoding, Backing backing) : base(rubyClass)
    {
        Encoding = encoding;
        this.backing = backing;
    }

    public RubyEncoding Encoding { get; private set; }
    internal bool IsFrozen { get; private set; }
    internal bool IsInterned { get; set; }

    internal void Freeze()
    {
        if (IsFrozen) return;
        if (backing is { IsBorrowed: true } borrowed)
        {
            // Host writes must no longer reach this object. Keep a live shared
            // root only if it still represents the bytes we detached.
            var root = borrowed.FrozenRoot;
            backing = new Backing(Bytes.ToArray(), borrowed.Count, borrowed: false);
            if (root is not null && Bytes.SequenceEqual(root.Bytes))
                backing.FrozenRoot = root;
        }
        else if (backing is not null)
            backing.CanMutate = false;
        IsFrozen = true;
    }

    internal void ChangeEncoding(RubyEncoding encoding)
    {
        if (encoding == Encoding)
            return;
        // Preserve bytes before discarding a text-only representation. Other
        // string objects may share the immutable backing, but not this tag.
        _ = Bytes;
        text = null;
        cachedUtf8Length = 0;
        if (codeRange != CodeRange.SevenBit)
            codeRange = CodeRange.Unknown;
        Encoding = encoding;
    }

    internal void ReplaceBytes(byte[] bytes, RubyEncoding encoding)
    {
        backing = new Backing(bytes, bytes.Length);
        text = null;
        cachedUtf8Length = 0;
        codeRange = CodeRange.Unknown;
        Encoding = encoding;
    }

    internal ReadOnlySpan<byte> Bytes
    {
        get
        {
            EnsureBacking();
            return backing!.Bytes.AsSpan(backing.Offset, backing.Count);
        }
    }

    private void EnsureBacking()
    {
        if (backing is not null)
            return;
        var bytes = System.Text.Encoding.UTF8.GetBytes(text!);
        backing = new Backing(bytes, bytes.Length, canMutate: !IsFrozen, borrowed: false);
    }

    // The interpreter checks Ruby size/frozen/encoding rules before entering.
    internal void AppendBytes(ReadOnlySpan<byte> suffix, RubyEncoding encoding)
    {
        EnsureBacking();
        var current = backing!;
        var count = checked(current.Count + suffix.Length);
        if (!suffix.IsEmpty || current.FrozenRoot is not null)
        {
            if (!current.CanMutate || count > current.Bytes.Length)
            {
                var capacity = (int)Math.Min(Array.MaxLength,
                    Math.Max((long)count, Math.Max(16L, (long)current.Count * 2)));
                var bytes = new byte[capacity];
                Bytes.CopyTo(bytes);
                backing = current = new Backing(bytes, current.Count, canMutate: true);
            }
            // CopyTo also supports self append, including an overlapping span.
            suffix.CopyTo(current.Bytes.AsSpan(current.Count));
            current.Count = count;
        }
        text = null;
        cachedUtf8Length = 0;
        codeRange = CodeRange.Unknown;
        Encoding = encoding;
    }

    // Text is an explicit projection for host/path/diagnostic boundaries. Invalid
    // byte strings deliberately do not silently pass through a Latin-1 bridge.
    public string Value
    {
        get
        {
            if (text is not null)
                return text;
            if (!Encoding.TryGetText(Bytes, out var value))
                throw new RubyExecutionException("Only UTF-8 text is supported.");
            return text = value;
        }
    }

    private CodeRange ObservedCodeRange
    {
        get
        {
            if (codeRange == CodeRange.Unknown)
            {
                if (text is not null)
                    codeRange = text.All(character => character <= 127) ? CodeRange.SevenBit :
                        Encoding.Kind == RubyEncodingKind.UsAscii ? CodeRange.Broken : CodeRange.Valid;
                else
                    codeRange = IsAscii(Bytes) ? CodeRange.SevenBit :
                        Encoding.IsValid(Bytes) ? CodeRange.Valid : CodeRange.Broken;
            }
            return codeRange;
        }
    }

    internal void CacheLiteralCodeRange() => _ = ObservedCodeRange;
    internal bool ValidEncoding => ObservedCodeRange != CodeRange.Broken;
    internal bool AsciiOnly => ObservedCodeRange == CodeRange.SevenBit;
    internal bool SingleByteOptimizable => Encoding.Kind != RubyEncodingKind.Utf8 || codeRange == CodeRange.SevenBit;
    internal bool HasSevenBitCodeRange => codeRange == CodeRange.SevenBit;
    internal void ReplaceCaseBytes(byte[] bytes, bool preserveCodeRange)
    {
        var range = codeRange;
        ReplaceBytes(bytes, Encoding);
        if (preserveCodeRange)
            codeRange = range;
    }
    internal void CopyCodeRangeFrom(RubyString source) => codeRange = source.codeRange;
    internal void CopySubstringCodeRangeFrom(RubyString source)
    {
        if (IsEmpty || source.codeRange == CodeRange.SevenBit) codeRange = CodeRange.SevenBit;
        else if (source.codeRange == CodeRange.Valid) codeRange = IsAscii(Bytes) ? CodeRange.SevenBit : CodeRange.Valid;
    }
    internal void CopyPaddingCodeRangeFrom(RubyString source, RubyString? pad)
    {
        var range = pad is null ? source.codeRange : CombineCodeRanges(source.codeRange, pad.codeRange);
        codeRange = range == CodeRange.Broken ? CodeRange.Unknown : range;
    }
    internal CodeRange CachedCodeRange => codeRange;
    internal void FinishTranslation(byte[] bytes, RubyEncoding encoding, CodeRange range)
    {
        // tr_trans commits its pre-compatibility range only when it mapped a
        // character. BROKEN was already cleared by str_modify_keep_cr.
        ReplaceCaseBytes(bytes, preserveCodeRange: true);
        if (range != CodeRange.Broken) codeRange = range;
        ChangeEncoding(encoding);
    }

    internal void ReplaceCharacterSetBytes(byte[] bytes, bool ascii)
    {
        ReplaceBytes(bytes, Encoding);
        // Native uses the selected scan encoding and retained characters, not
        // another validation against the receiver's possibly callback-changed tag.
        codeRange = ascii ? CodeRange.SevenBit : CodeRange.Valid;
    }
    internal void CopyConcatenatedCodeRange(RubyString left, RubyString right) =>
        codeRange = CombineCodeRanges(left.codeRange, right.codeRange);

    private static CodeRange CombineCodeRanges(CodeRange left, CodeRange right) => left switch
    {
        CodeRange.SevenBit => right,
        CodeRange.Valid => right == CodeRange.SevenBit ? CodeRange.Valid : right,
        _ => CodeRange.Unknown
    };

    internal void AppendString(RubyString source, RubyEncoding encoding)
    {
        var sourceRange = source.ObservedCodeRange;
        CodeRange result;
        if (sourceRange == CodeRange.SevenBit)
            result = codeRange == CodeRange.Broken ? CodeRange.Unknown : codeRange;
        else if (sourceRange == CodeRange.Valid && Encoding == source.Encoding)
            result = CombineCodeRanges(codeRange == CodeRange.Broken ? CodeRange.Unknown : codeRange, sourceRange);
        else
        {
            // Generic native append treats an empty destination as 7bit, but
            // its VALID/same-tag fast path above retains UNKNOWN. In particular
            // interpolation's fresh buffer does not inherit stale VALID while
            // an empty literal receiver (known 7bit) does.
            var destination = IsEmpty ? CodeRange.SevenBit : codeRange;
            if (destination == CodeRange.Unknown && Encoding != source.Encoding)
                destination = ObservedCodeRange;
            result = destination switch
            {
                CodeRange.SevenBit => sourceRange,
                CodeRange.Valid => sourceRange is CodeRange.SevenBit or CodeRange.Valid ? CodeRange.Valid : sourceRange,
                CodeRange.Broken => source.IsEmpty ? CodeRange.Broken : CodeRange.Unknown,
                _ => CodeRange.Unknown
            };
        }
        AppendBytes(source.Bytes, encoding);
        codeRange = result;
    }

    internal void ReplaceFrom(RubyString source)
    {
        if (ReferenceEquals(this, source))
            return;
        if (source.ByteSize > MaxEmbeddedStringBytes)
        {
            backing = source.SharedTail(0);
            Encoding = source.Encoding;
            text = null;
            cachedUtf8Length = 0;
            codeRange = source.codeRange;
            return;
        }
        var range = source.codeRange;
        ReplaceBytes(source.Bytes.ToArray(), source.Encoding);
        codeRange = range;
    }

    internal void InitializeBuffer(RubyString? source, int capacity)
    {
        var content = source is null ? ReadOnlySpan<byte>.Empty : source.Bytes;
        var bytes = new byte[capacity];
        content.CopyTo(bytes);
        backing = new Backing(bytes, content.Length, canMutate: true);
        text = null;
        cachedUtf8Length = 0;
        if (source is not null)
        {
            Encoding = source.Encoding;
            codeRange = source.codeRange;
        }
    }

    internal void SetConstructionEncoding(RubyEncoding encoding)
    {
        ChangeEncoding(encoding);
        // Construction clears the coderange even when associating the same tag.
        codeRange = CodeRange.Unknown;
        cachedUtf8Length = 0;
    }

    internal void ClearSliceCodeRange()
    {
        // Native str_modify_keep_cr clears only BROKEN. A later character
        // count must rescan even if its old count was already cached.
        if (codeRange == CodeRange.Broken)
        {
            cachedUtf8Length = 0;
            codeRange = CodeRange.Unknown;
        }
    }
    internal void ObserveSliceCharacterCount()
    {
        if (Encoding.Kind == RubyEncodingKind.Utf8)
            _ = ObservedCodeRange;
    }
    internal void ReplaceSliceBytes(byte[] bytes, bool interior)
    {
        var range = interior ? codeRange : CodeRange.Unknown;
        ReplaceBytes(bytes, Encoding);
        codeRange = range;
    }
    internal void ReplaceElementBytes(byte[] bytes, RubyEncoding encoding, RubyString source, bool dropPrefix)
    {
        // rb_str_update_1 clears BROKEN on entry, copies the source range only
        // for a 7bit destination, then rb_str_update combines cached ranges.
        var range = !dropPrefix && codeRange == CodeRange.SevenBit
            ? source.ObservedCodeRange : CodeRange.Unknown;
        if (encoding != Encoding && range != CodeRange.SevenBit)
            range = CodeRange.Unknown;
        var combined = CombineCodeRanges(range, source == this ? range : source.codeRange);
        if (combined != CodeRange.Broken) range = combined;
        ReplaceBytes(bytes, encoding);
        codeRange = range;
    }
    internal bool HasCachedUtf8CompatibleText => codeRange != CodeRange.Broken && text is not null &&
        Encoding.Kind is RubyEncodingKind.Utf8 or RubyEncodingKind.UsAscii;
    internal int ByteSize => Bytes.Length;
    internal bool IsEmpty => backing is not null ? backing.Count == 0 : text!.Length == 0;
    internal int Length
    {
        get
        {
            if (SingleByteOptimizable)
                return backing?.Count ?? System.Text.Encoding.UTF8.GetByteCount(text!);
            if (cachedUtf8Length == 0)
            {
                cachedUtf8Length = ~CountUtf8Characters();
                ObserveSliceCharacterCount();
            }
            return ~cachedUtf8Length;
        }
    }

    private int CountUtf8Characters()
    {
        var count = 0;
        if (codeRange == CodeRange.Valid)
        {
            // Native UTF8's known-VALID length path counts lead bytes without
            // revalidating (generated transliteration surrogates expose this).
            foreach (var value in Bytes) if ((value & 0xC0) != 0x80) count++;
            return count;
        }
        if (text is not null)
        {
            foreach (var _ in text.EnumerateRunes())
                count++;
            return count;
        }

        var remaining = Bytes;
        while (!remaining.IsEmpty)
        {
            var status = System.Text.Rune.DecodeFromUtf8(remaining, out _, out var consumed);
            remaining = remaining[(status == System.Buffers.OperationStatus.Done ? consumed : 1)..];
            count++;
        }
        return count;
    }

    internal RubyString Retag(RubyClass rubyClass, RubyEncoding encoding, bool binary = false)
    {
        return new RubyString(rubyClass, encoding, SharedBacking())
        { codeRange = binary && codeRange == CodeRange.Broken ? CodeRange.Valid : codeRange };
    }

    // Pinned x86-64 CRuby 3.3 uses a largest GC slot of 40 << 4 bytes,
    // a 24-byte RString header, and a one-byte terminator in all supported encodings.
    private const int MaxEmbeddedStringBytes = (40 << 4) - 24 - 1;

    internal RubyString ByteSlice(RubyStringClass rubyClass, int start, int length)
    {
        // MRI str_subseq shares only a tail. Prefix and middle slices can
        // become roots of their own, even when their bytes equal a suffix.
        var storage = length > MaxEmbeddedStringBytes && start + length == ByteSize
            ? SharedTail(start)
            : new Backing(Bytes.Slice(start, length).ToArray(), length, canMutate: true);
        // str_byte_substr carries only SevenBit across arbitrary byte cuts.
        return new RubyString(rubyClass, Encoding, storage)
        {
            codeRange = HasSevenBitCodeRange ? CodeRange.SevenBit : CodeRange.Unknown
        };
    }

    private Backing SharedTail(int start)
    {
        var shared = SharedBacking();
        if (start == 0 && !shared.IsBorrowed)
            return shared;

        // A borrowed source stays live, while replace and byteslice see the
        // detached snapshot. Nested tails retain the original frozen root.
        var root = shared.FrozenRoot!;
        var storage = shared.IsBorrowed ? root.backing! : shared;
        return new Backing(storage.Bytes, shared.Count - start, borrowed: false)
        {
            Offset = storage.Offset + start,
            FrozenRoot = root
        };
    }

    private Backing SharedBacking()
    {
        EnsureBacking();
        if (backing!.Count > MaxEmbeddedStringBytes)
        {
            var root = backing.FrozenRoot;
            // Host-owned buffers can change independently of Ruby's COW writes.
            // Keep the live backing and take a separate copy for its frozen root.
            if (root is null || backing.IsBorrowed && !Bytes.SequenceEqual(root.Bytes))
            {
                var snapshot = IsFrozen && !backing.IsBorrowed ? this : Snapshot(frozen: true, copyBorrowed: true);
                if (backing.IsBorrowed)
                    snapshot.text = null;
                backing.FrozenRoot = snapshot;
            }
        }
        backing.CanMutate = false;
        return backing;
    }

    internal RubyString FrozenSnapshot(bool canonical = false)
    {
        if (IsFrozen)
            return this;
        if (ByteSize > MaxEmbeddedStringBytes)
        {
            var root = SharedBacking().FrozenRoot!;
            if (root.ByteSize == ByteSize && root.Class == Class && root.Encoding == Encoding &&
                root.SingletonClass is null && !root.HasInstanceVariables)
                return root;
            // A nonmatching view keeps the original root. MRI register_fstring
            // makes just the new canonical key independent before pooling it.
            var storage = canonical
                ? new Backing(Bytes.ToArray(), ByteSize, borrowed: false)
                : SharedTail(0);
            return new RubyString(Class, Encoding, storage) { IsFrozen = true, codeRange = codeRange };
        }
        return Snapshot(frozen: true, copyBorrowed: true);
    }

    internal RubyString Snapshot(bool frozen = false, bool copyBorrowed = false)
    {
        EnsureBacking();
        var snapshotBacking = backing!;
        if (copyBorrowed && snapshotBacking.IsBorrowed)
            snapshotBacking = new Backing(Bytes.ToArray(), ByteSize, borrowed: false);
        else
            snapshotBacking.CanMutate = false;
        return new RubyString(Class, Encoding, snapshotBacking) { text = text, IsFrozen = frozen, codeRange = codeRange };
    }

    // Native rb_str_hash partitions by logical bytes and, only for nonempty
    // nonbinary strings whose observed range is not 7bit, encoding. Do not
    // rescan stale VALID/BROKEN/7bit states or call Ruby-level hash/helpers.
    // This private deterministic hash need not equal CRuby's randomized number.
    internal ulong HashKey()
    {
        var bytes = Bytes;
        ulong hash = 14695981039346656037UL;
        foreach (var value in bytes)
            hash = unchecked((hash ^ value) * 1099511628211UL);
        var partition = bytes.IsEmpty || Encoding.Kind == RubyEncodingKind.Ascii8Bit || AsciiOnly
            ? 0 : Encoding.Kind == RubyEncodingKind.Utf8 ? 1 : 2;
        return unchecked((hash ^ (uint)partition) * 1099511628211UL);
    }

    internal static bool EqualsBytesAndEncoding(RubyString left, RubyString right)
    {
        if (left.ByteSize != right.ByteSize) return false;
        if (!left.IsEmpty && left.Encoding.Kind != right.Encoding.Kind)
        {
            // rb_str_eql_internal observes comparability before memcmp, even
            // when equal-length byte strings will compare unequal.
            var leftAscii = left.AsciiOnly;
            var rightAscii = right.AsciiOnly;
            if (!leftAscii && !rightAscii) return false;
        }
        return left.Bytes.SequenceEqual(right.Bytes);
    }

    internal static bool IsAscii(ReadOnlySpan<byte> bytes) => bytes.IndexOfAnyInRange((byte)128, byte.MaxValue) < 0;

}

internal sealed class RubySymbol(RubyClass rubyClass, string name) : RubyObject(rubyClass)
{
    public string Name { get; } = name;
    internal bool IsStatic { get; init; }
    // Native send can intern a non-UTF8 operator name received by method_missing.
    // Keep an immutable byte-name snapshot independently of CLR method keys.
    internal RubyString? EncodedName { get; init; }
    internal RubyString? BackingName { get; set; }
}

internal delegate RubyValue RubyMethodBody(RubyValue receiver, ReadOnlySpan<RubyValue> arguments);
internal delegate RubyValue RubyMethodWithBlock(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block);
internal delegate RubyValue RubyMethodWithOwner(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
    RubyBlock? block, AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy);
internal delegate RubyValue RubyModuleFunction(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
    RubyMethodDefinitionPolicy? definitionPolicy);

// A null result declines the private fixed-keyword path before executing Ruby code.
internal delegate RubyValue? RubyFixedKeywordMethod(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
    string[] names, ReadOnlySpan<RubyValue> values, AncestorEntry owner);

internal sealed class RubyMethod
{
    private readonly RubyMethodWithOwner implementation;

    public RubyMethod(bool IsPrivate, RubyMethodBody Invoke)
        : this(IsPrivate, (receiver, arguments, _, _, _, _) => Invoke(receiver, StripKeywords(arguments)))
    {
    }

    public RubyMethod(bool isPrivate, RubyMethodWithBlock implementation, bool preserveKeywords = false)
        : this(isPrivate, (receiver, arguments, block, _, _, _) =>
            implementation(receiver, preserveKeywords ? arguments : StripKeywords(arguments), block))
    {
    }

    public RubyMethod(bool isPrivate, RubyMethodWithOwner implementation)
        : this(isPrivate ? RubyMethodVisibility.Private : RubyMethodVisibility.Public, implementation)
    {
    }

    public RubyMethod(RubyMethodVisibility visibility, RubyMethodWithOwner implementation)
    {
        Visibility = visibility;
        this.implementation = implementation;
    }

    internal static ReadOnlySpan<RubyValue> StripKeywords(ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.IsEmpty || arguments[^1].Reference is not RubyHash { IsKeywordArguments: true } hash)
            return arguments;
        if (hash.Count == 0)
            return arguments[..^1];
        // Keyword argument hashes are created at the call site. Forwarding can
        // reuse them only while they have not become a positional value.
        hash.ClearKeywordFlag();
        return arguments;
    }

    public RubyMethodVisibility Visibility { get; }
    public bool IsPrivate => Visibility == RubyMethodVisibility.Private;
    // Native method identity survives visibility-only copies, as CRuby's
    // basic-definition test does. This does not compare resolved owners.
    internal bool HasSameImplementation(RubyMethod other) => implementation == other.implementation;
    internal RubyFixedKeywordMethod? FixedKeywords { get; init; }
    // rb_method_entry_arity for scoped native optional-call protocols.
    internal int? Arity { get; init; }

    // Ruby-defined primitives bind arguments in the caller's frame.
    internal Func<int, int, RubyBlock?, RubyRaisedException>? FixedArityError { get; init; }

    // Optimized send operates in the caller's frame until it dispatches the target.
    internal bool UsesCallerFrame { get; init; }

    // Keep a partial Kernel implementation in its normal lookup position while
    // excluding receiver classes whose native state needs separate handling.
    internal RubyClass[]? ExcludedReceiverClasses { get; init; }

    internal RubyMethod WithVisibility(RubyMethodVisibility visibility) => new(visibility, implementation)
        { FixedKeywords = FixedKeywords, Arity = Arity, FixedArityError = FixedArityError,
            ExcludedReceiverClasses = ExcludedReceiverClasses, UsesCallerFrame = UsesCallerFrame };

    public RubyValue Invoke(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext = null, RubyMethodDefinitionPolicy? definitionPolicy = null)
    {
        var frames = owner.Module.FrameBlocks;
        if (FixedArityError is { } arityError && Arity is { } expected)
        {
            arguments = StripKeywords(arguments);
            if (arguments.Length != expected)
                throw arityError(arguments.Length, expected, frames.Current);
        }
        if (UsesCallerFrame || ReferenceEquals(frames.Current, block))
            return implementation(receiver, arguments, block, owner, sourceContext, definitionPolicy);
        return InvokeWithBlock(frames, receiver, arguments, block, owner, sourceContext, definitionPolicy);
    }

    private RubyValue InvokeWithBlock(RubyFrameBlocks frames, RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, AncestorEntry owner, SourceContext? sourceContext,
        RubyMethodDefinitionPolicy? definitionPolicy)
    {
        using var scope = frames.Enter(block);
        return implementation(receiver, arguments, block, owner, sourceContext, definitionPolicy);
    }

    internal static RubyBlock RequireBlock(string name, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw new RubyExecutionException($"{name} expects no arguments.");

        return block ?? throw new RubyExecutionException($"{name} without a block requires Enumerator support.");
    }
}

internal sealed class RubyArray(RubyClass rubyClass, RubyValue[] elements) : RubyObject(rubyClass)
{
    private RubyValue[] buffer = elements;
    private bool ownsBuffer;
    private int bufferOffset;
    private SortSubstitution? sortSubstitution;
    private int nativeEmbedCapacity = 3;
    private int nativeCapacity = Math.Max(3, elements.Length);
    private sealed class NativeSharing(int capacity, bool frozen = false)
    {
        internal int Capacity { get; } = capacity;
        internal bool Frozen { get; } = frozen;
        internal int References { get; set; } = 1;
    }
    private NativeSharing? nativeGroup = elements.Length > 3 ? new(Math.Max(3, elements.Length), frozen: true) : null;
    private bool nativeShared => nativeGroup is not null;
    internal int NativeEmbedCapacity => nativeEmbedCapacity;
    internal RubyArray WithNativeStorageOf(RubyArray source)
    {
        ReleaseNativeSharing();
        nativeEmbedCapacity = source.nativeEmbedCapacity;
        nativeCapacity = source.nativeCapacity;
        nativeGroup = source.nativeGroup;
        source.nativeGroup = null; // a fresh literal's eliminated splat keeps the same native object
        return this;
    }

    internal int? NativeArgumentSplatCount { get; private set; }
    internal RubyArray WithNativeArgumentSplatCount(int? count)
    {
        NativeArgumentSplatCount = count;
        return this;
    }

    public int Count { get; private set; } = elements.Length;
    internal bool IsFrozen { get; set; }
    public ReadOnlySpan<RubyValue> Elements => buffer.AsSpan(bufferOffset, Count);
    public RubyValue this[int index] => Elements[index];

    public void Append(RubyValue value)
    {
        EnsureWritableCapacity(1);
        buffer[bufferOffset + Count++] = value;
    }

    internal void AppendMany(ReadOnlySpan<RubyValue> values) => InsertMany(values, prepend: false);
    internal void PrependMany(ReadOnlySpan<RubyValue> values) => InsertMany(values, prepend: true);

    private void InsertMany(ReadOnlySpan<RubyValue> values, bool prepend)
    {
        if (values.IsEmpty)
        {
            if (!prepend) EnsureWritableCapacity(0, ensureStorage: sortSubstitution is not null);
            return;
        }
        // Internal callers may supply a view of this array's own storage.
        if (values.Overlaps(buffer))
            values = values.ToArray();
        if (prepend)
        {
            var required = checked(Count + values.Length);
            if (sortSubstitution is not null && nativeGroup is { Frozen: false, References: 1 } && required <= nativeCapacity)
            {
                ownsBuffer = true;
                MakeUnshiftRoom(values);
                return;
            }
            PrepareForWrite();
            if (required >= nativeCapacity - (nativeCapacity >> 6))
            {
                nativeCapacity = (int)Math.Min(Array.MaxLength, required + Math.Max(nativeCapacity / 2L, 16));
                if (sortSubstitution is not null) ownsBuffer = false;
            }
            EnsureWritableCapacity(values.Length);
            if (sortSubstitution is not null && required > 64)
            {
                nativeGroup = new NativeSharing(nativeCapacity);
                MakeUnshiftRoom(values);
                return;
            }
        }
        EnsureWritableCapacity(values.Length);
        if (prepend)
            Array.Copy(buffer, bufferOffset, buffer, bufferOffset + values.Length, Count);
        values.CopyTo(buffer.AsSpan(bufferOffset + (prepend ? 0 : Count)));
        Count += values.Length;
    }

    private void MakeUnshiftRoom(ReadOnlySpan<RubyValue> values)
    {
        if (bufferOffset < values.Length)
        {
            var room = nativeCapacity - Count - values.Length;
            room -= room >> 4;
            var head = values.Length + room;
            Array.Copy(buffer, bufferOffset, buffer, head, Count);
            bufferOffset = head;
        }
        bufferOffset -= values.Length;
        values.CopyTo(buffer.AsSpan(bufferOffset));
        Count += values.Length;
    }

    private void ReleaseNativeSharing()
    {
        if (nativeGroup is not null) nativeGroup.References--;
        nativeGroup = null;
    }

    private NativeSharing ShareNativeStorage()
    {
        nativeGroup ??= new NativeSharing(nativeCapacity);
        nativeGroup.References++;
        return nativeGroup;
    }

    private void CancelNativeSharing()
    {
        if (nativeGroup is not { } group) return;
        var unique = !group.Frozen && group.References == 1 &&
            Count > nativeEmbedCapacity && Count > group.Capacity / 2;
        nativeCapacity = unique ? group.Capacity : Math.Max(nativeEmbedCapacity, Count);
        ReleaseNativeSharing();
        if (sortSubstitution is null)
        {
            if (bufferOffset != 0 && ownsBuffer)
            {
                Array.Copy(buffer, bufferOffset, buffer, 0, Count);
                bufferOffset = 0;
            }
            return;
        }
        if (unique)
        {
            if (bufferOffset != 0) Array.Copy(buffer, bufferOffset, buffer, 0, Count);
            bufferOffset = 0;
            ownsBuffer = true;
        }
        else ownsBuffer = false;
    }

    private void EnsureStorageCapacity(int additional)
    {
        var required = checked(Count + additional);
        if (ownsBuffer && required <= buffer.Length - bufferOffset) return;
        var capacity = required <= buffer.Length ? buffer.Length :
            (int)Math.Min(Array.MaxLength, Math.Max((long)required, Math.Max(4, (long)buffer.Length * 2)));
        var owned = new RubyValue[capacity];
        Elements.CopyTo(owned);
        buffer = owned;
        ownsBuffer = true;
        bufferOffset = 0;
        sortSubstitution = null;
    }

    private void EnsureWritableCapacity(int additional, bool ensureStorage = true)
    {
        var required = checked(Count + additional);
        if (nativeGroup is { } group)
        {
            if (!group.Frozen && group.References == 1 && required > nativeEmbedCapacity &&
                required + (long)bufferOffset <= group.Capacity)
            {
                nativeCapacity = group.Capacity;
                if (sortSubstitution is not null) ownsBuffer = true;
            }
            else
            {
                var uniqueOverflow = !group.Frozen && group.References == 1 && required > nativeEmbedCapacity;
                CancelNativeSharing();
                if (uniqueOverflow && required > nativeCapacity - (nativeCapacity >> 6))
                {
                    nativeCapacity = (int)Math.Min(Array.MaxLength, required + Math.Max(nativeCapacity / 2L, 16));
                    if (sortSubstitution is not null) ownsBuffer = false;
                }
            }
        }
        if (required + (long)bufferOffset > nativeCapacity)
            nativeCapacity = (int)Math.Min(Array.MaxLength, required + Math.Max(nativeCapacity / 2L, 16));
        if (ensureStorage) EnsureStorageCapacity(additional);
    }

    // Native rb_ary_modify differs from push's unique shared-root fast path.
    internal void PrepareForWrite()
    {
        CancelNativeSharing();
        EnsureStorageCapacity(0);
    }

    internal void PrepareForWriteDuringSort()
    {
        if (sortSubstitution is not null) PrepareForWrite();
        else CancelNativeSharing();
    }

    internal RubyArray WithNativeCapacity(long capacity)
    {
        // The GC slot belongs to the array object, independent of its mutable
        // backing capacity. Default literal/subsequence allocations use 3.
        nativeEmbedCapacity = capacity > 78 ? 3 : capacity switch
        {
            <= 3 => 3, <= 8 => 8, <= 18 => 18, <= 38 => 38, _ => 78
        };
        nativeCapacity = (int)Math.Min(Array.MaxLength, Math.Max(capacity, nativeEmbedCapacity));
        if (capacity == 0) nativeCapacity = Math.Max(Count, nativeCapacity);
        else if (Count > nativeCapacity)
            nativeCapacity = (int)Math.Min(Array.MaxLength, Count + Math.Max(nativeCapacity / 2L, 16));
        ReleaseNativeSharing();
        if (capacity == 0 && Count > nativeEmbedCapacity)
            nativeGroup = new NativeSharing(nativeCapacity, frozen: true);
        return this;
    }

    internal RubyArray WithNativeSortByCapacity(long initialCapacity)
    {
        WithNativeCapacity(initialCapacity);
        long capacity = Math.Max(initialCapacity, nativeEmbedCapacity);
        long pairs = (long)Count * 2;
        // Each full buffer appends 32 VALUEs, followed by the partial tail.
        for (long length = 32; length <= pairs; length += 32)
            if (length > capacity) capacity = length + Math.Max(capacity / 2, 16);
        if (pairs > capacity) capacity = pairs + Math.Max(capacity / 2, 16);
        // rb_ary_resize folds pairs to payloads, returning to the original GC
        // slot when possible, otherwise trimming a heap only beyond 16 cells.
        capacity = Count == 0 ? capacity : Count <= nativeEmbedCapacity ? nativeEmbedCapacity : Count > 16 ? Count : capacity;
        return WithNativeRetainedCapacity(capacity);
    }

    internal RubyArray WithNativeDefaultGrowth()
    {
        nativeEmbedCapacity = 3;
        nativeCapacity = 3;
        while (nativeCapacity < Count)
            nativeCapacity = (int)Math.Min(Array.MaxLength, nativeCapacity + 1L + Math.Max(nativeCapacity / 2L, 16));
        ReleaseNativeSharing();
        return this;
    }

    internal RubyArray WithNativeRetainedCapacity(long capacity)
    {
        nativeCapacity = (int)Math.Min(Array.MaxLength, Math.Max(Count, capacity));
        ReleaseNativeSharing();
        return this;
    }

    internal sealed class SortSubstitution(RubyValue[] values) : IDisposable
    {
        internal RubyValue[] Values { get; } = values;
        internal bool Active { get; private set; } = true;
        public void Dispose() => Active = false;
    }

    internal SortSubstitution MakeSortSubstitution(RubyValue nil)
    {
        var values = Count > 78 && sortSubstitution is not null && ownsBuffer &&
            bufferOffset == 0 && buffer.Length == nativeCapacity
            ? buffer : new RubyValue[Count > 78 ? Math.Max(Count, nativeCapacity) : Count];
        Elements.CopyTo(values);
        values.AsSpan(Count).Fill(nil);
        var substitution = new SortSubstitution(values);
        if (Count > 78)
        {
            ReleaseNativeSharing();
            nativeGroup = new NativeSharing(values.Length, frozen: true) { References = 2 }; // hidden work + receiver
            buffer = values;
            ownsBuffer = false;
            bufferOffset = 0;
            sortSubstitution = substitution;
        }
        return substitution;
    }

    internal RubyArray Subsequence(RubyClass rubyClass, int offset, int length)
    {
        if (length <= 3) return new RubyArray(rubyClass, Elements.Slice(offset, length).ToArray());
        var group = ShareNativeStorage();
        var result = sortSubstitution is null
            ? new RubyArray(rubyClass, Elements.Slice(offset, length).ToArray())
            : new RubyArray(rubyClass, buffer) { Count = length, bufferOffset = bufferOffset + offset, sortSubstitution = sortSubstitution };
        result.ReleaseNativeSharing();
        result.nativeGroup = group;
        result.nativeCapacity = group.Capacity;
        if (sortSubstitution is not null) ownsBuffer = false;
        return result;
    }

    internal void CommitSortSubstitution(SortSubstitution substitution, int count)
    {
        if (count <= 78)
        {
            PrepareForWrite();
            if (buffer.Length >= count && nativeCapacity >= count)
            {
                substitution.Values.AsSpan(0, count).CopyTo(buffer);
                Count = count;
                return;
            }
            var capacity = Math.Max(count, nativeCapacity);
            ReplaceContents(substitution.Values.AsSpan(0, count));
            nativeCapacity = capacity;
            return;
        }
        ReleaseNativeSharing();
        buffer = substitution.Values;
        Count = count;
        bufferOffset = 0;
        ownsBuffer = true;
        nativeCapacity = buffer.Length;
        sortSubstitution = substitution;
    }

    internal void ReplaceFromArray(RubyArray source)
    {
        var sourceEmbedded = source.nativeGroup is null && source.Count <= source.nativeEmbedCapacity &&
            source.nativeCapacity == source.nativeEmbedCapacity;
        if (source.Count <= nativeEmbedCapacity || sourceEmbedded)
        {
            ReplaceContents(source.Elements);
            return;
        }
        var group = source.ShareNativeStorage();
        var values = source.sortSubstitution is null ? source.Elements.ToArray() : source.buffer;
        if (ownsBuffer && sortSubstitution is null) Array.Clear(buffer, 0, Count);
        ReleaseNativeSharing();
        buffer = values;
        bufferOffset = source.sortSubstitution is null ? 0 : source.bufferOffset;
        Count = source.Count;
        ownsBuffer = false;
        sortSubstitution = source.sortSubstitution;
        nativeGroup = group;
        nativeCapacity = group.Capacity;
        if (source.sortSubstitution is not null) source.ownsBuffer = false;
    }

    internal void RemoveEndpoint(int length, bool last, RubyValue nil, bool scalar = false)
    {
        if (length == 0) return;
        if (sortSubstitution is not null && nativeGroup is { Frozen: false, References: 1 }) ownsBuffer = true;
        if (scalar && last && !nativeShared && Count * 3L < nativeCapacity && nativeCapacity > 16)
        {
            nativeCapacity = Math.Max(nativeEmbedCapacity, Count * 2);
            if (sortSubstitution is not null)
            {
                ownsBuffer = false;
                EnsureWritableCapacity(0);
            }
        }
        // Native shared pop adjusts length only; shared shift advances its
        // pointer. Neither writes slots or detaches a live sorting root.
        var published = sortSubstitution is not null;
        if (!published) EnsureStorageCapacity(0);
        if (last)
        {
            Count -= length;
            if (!published) Array.Clear(buffer, bufferOffset + Count, length);
            return;
        }
        if (!nativeShared && Count < 16)
        {
            Array.Copy(buffer, bufferOffset + length, buffer, bufferOffset, Count - length);
            Count -= length;
            if (!published) Array.Clear(buffer, bufferOffset + Count, length);
            return;
        }
        nativeGroup ??= new NativeSharing(nativeCapacity);
        if (!nativeGroup.Frozen && nativeGroup.References == 1)
            buffer.AsSpan(bufferOffset, length).Fill(nil);
        bufferOffset += length;
        Count -= length;
    }

    internal void Store(int index, RubyValue value, RubyValue nil)
    {
        PrepareForWrite();
        if (index >= nativeCapacity)
            nativeCapacity = (int)Math.Min(Array.MaxLength, index + Math.Max(nativeCapacity / 2L, 16));
        EnsureWritableCapacity(Math.Max(0, index + 1 - Count));
        if (index >= Count)
        {
            buffer.AsSpan(bufferOffset + Count, index + 1 - Count).Fill(nil);
            Count = index + 1;
        }
        buffer[bufferOffset + index] = value;
    }

    internal void Splice(int start, int length, ReadOnlySpan<RubyValue> replacement, RubyValue nil)
    {
        // Snapshot aliases before detachment, shifting or clearing storage.
        if (replacement.Overlaps(buffer))
            replacement = replacement.ToArray();
        var oldCount = Count;
        var newCount = start >= oldCount ? start + replacement.Length : oldCount - length + replacement.Length;
        if (start < oldCount) PrepareForWrite();
        EnsureWritableCapacity(Math.Max(0, newCount - oldCount));
        if (start >= oldCount)
            buffer.AsSpan(bufferOffset + oldCount, start - oldCount).Fill(nil);
        else
            Array.Copy(buffer, bufferOffset + start + length, buffer, bufferOffset + start + replacement.Length, oldCount - start - length);
        replacement.CopyTo(buffer.AsSpan(bufferOffset + start));
        if (newCount < oldCount && sortSubstitution is null)
            Array.Clear(buffer, newCount, oldCount - newCount);
        Count = newCount;
    }

    public void RemoveAt(int index)
    {
        PrepareForWrite();
        Array.Copy(buffer, index + 1, buffer, index, Count - index - 1);
        --Count;
        if (sortSubstitution is null) buffer[Count] = default;
    }

    internal void RemoveRange(int index, int length)
    {
        if (length == 0)
            return;
        PrepareForWrite();
        Array.Copy(buffer, index + length, buffer, index, Count - index - length);
        var remaining = Count - length;
        if (sortSubstitution is null) Array.Clear(buffer, remaining, length);
        Count = remaining;
    }

    internal void Reverse()
    {
        PrepareForWriteDuringSort();
        // Empty/singleton arrays have no slots to swap. Detach external
        // constructor storage only when the native operation actually writes.
        if (Count < 2)
            return;
        EnsureWritableCapacity(0);
        buffer.AsSpan(0, Count).Reverse();
    }

    internal void Rotate(int offset)
    {
        PrepareForWriteDuringSort();
        // Logical no-ops retain borrowed backing; writes touch only Count.
        if (offset == 0)
            return;
        EnsureWritableCapacity(0);
        buffer.AsSpan(0, offset).Reverse();
        buffer.AsSpan(offset, Count - offset).Reverse();
        buffer.AsSpan(0, Count).Reverse();
    }

    internal bool Compact(RubyObject nil)
    {
        PrepareForWriteDuringSort();
        var firstNil = 0;
        while (firstNil < Count && buffer[firstNil].Reference != nil)
            firstNil++;
        // Native rb_ary_modify may unshare and rewrite a nil-free array.
        // Managed logical no-ops preserve borrowed backing and ownership.
        if (firstNil == Count)
            return false;
        EnsureWritableCapacity(0);
        var kept = firstNil;
        for (var read = firstNil + 1; read < Count; read++)
            if (buffer[read].Reference != nil)
                buffer[kept++] = buffer[read];
        if (sortSubstitution is null) Array.Clear(buffer, kept, Count - kept);
        Count = kept;
        return true;
    }

    internal void Clear()
    {
        var wasShared = nativeShared;
        ReleaseNativeSharing();
        if (ownsBuffer && sortSubstitution is null)
            Array.Clear(buffer, 0, Count);
        else
        {
            // Dropping borrowed backing must never clear external slots.
            buffer = [];
            ownsBuffer = true;
        }
        Count = 0;
        nativeCapacity = wasShared ? nativeEmbedCapacity : Math.Min(nativeCapacity, Math.Max(32, nativeEmbedCapacity));
        ReleaseNativeSharing();
        bufferOffset = 0;
        sortSubstitution = null;
    }

    internal void ReplaceContents(ReadOnlySpan<RubyValue> elements)
    {
        // Snapshot before clearing: distinct constructor-borrowed arrays may
        // still share a backing buffer. Copy logical references only.
        var replacement = elements.ToArray();
        if (ownsBuffer && sortSubstitution is null)
            Array.Clear(buffer, 0, Count);
        ReleaseNativeSharing();
        buffer = replacement;
        Count = replacement.Length;
        ownsBuffer = true;
        bufferOffset = 0;
        sortSubstitution = null;
        nativeCapacity = Math.Max(nativeEmbedCapacity, Count);
        ReleaseNativeSharing();
    }
}

internal delegate RubyValue RubyBlock(ReadOnlySpan<RubyValue> arguments);
