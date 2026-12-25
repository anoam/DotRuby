using System.Runtime.CompilerServices;

namespace DotRuby.Interpreter;

internal sealed class RubyHash(RubyClass type, RubyHash.KeyMethods keyMethods, bool keywords = false) : RubyObject(type)
{
    internal sealed record KeyMethods(Func<RubyValue, RubyValue, bool> StringEqual,
        Func<RubyValue, bool> UsesObjectHash, Func<RubyValue, ulong?> OtherHash,
        Func<RubyValue, RubyValue, bool> Eql);

    internal const long MinimumHash = -(1L << 62);

    internal static ulong CaptureSmallHash(long hash) => unchecked((ulong)(hash == 0 ? MinimumHash : hash));

    private sealed class Entry(RubyValue key, RubyValue value, ulong? hash)
    {
        public RubyValue Key { get; set; } = key;
        public bool IsLive { get; set; } = true;
        public RubyValue Value { get; set; } = value;
        // Historical name used by storage tests. Captures normal key hashes.
        public ulong? StringHash { get; set; } = hash;
    }

    // Keep insertion order and the hash captured by each insertion path.
    // Key kinds without a captured hash use the identity fallback.
    private List<Entry> entries = [];
    private int count;
    private int traversalDepth;
    private int checkedIterationDepth;
    private Func<Exception>? checkedInsertionError;
    private bool hasStAssociationLookup;
    private Func<Exception>? representationChangedError;

    internal bool ComparesByIdentity { get; private set; }

    internal bool IsFrozen { get; set; }

    // rb_hash_new_with_size chooses the initial table from the input size,
    // before duplicate insertion can reduce the resulting logical count.
    internal static RubyHash CreateWithSize(RubyClass type,
        RubyHash.KeyMethods keyMethods, int capacity) => new(type, keyMethods)
        {
            entries = new List<Entry>(capacity),
            hasStAssociationLookup = capacity > 8
        };

    internal void Rehash(Func<Exception> insertionError)
    {
        var rebuilt = new RubyHash(Class, keyMethods)
        {
            ComparesByIdentity = ComparesByIdentity,
            hasStAssociationLookup = hasStAssociationLookup
        };
        var survivors = new List<(Entry Original, Entry Rebuilt)>();
        var previousError = checkedInsertionError;
        checkedIterationDepth++;
        checkedInsertionError = insertionError;
        traversalDepth++;
        try
        {
            var bound = entries.Count;
            for (var index = 0; index < bound; index++)
            {
                var original = entries[index];
                if (!original.IsLive)
                    continue;
                // Capture before eql? can delete/update the source slot. The
                // temporary table owns its payload until the complete rebuild.
                var key = original.Key;
                var value = original.Value;
                var previousHash = original.StringHash;
                var hash = rebuilt.KeyHash(key);
                var duplicate = rebuilt.Find(key, hash);
                if (duplicate is not null)
                    duplicate.Value = value;
                else
                {
                    var replacement = new Entry(key, value, hash);
                    rebuilt.entries.Add(replacement);
                    rebuilt.count++;
                    survivors.Add((original, replacement));
                }
                // Native AR rehash validates a live source slot with another
                // query-directed comparison after the temporary insertion.
                // Retain full captured hashes and managed slot lifetimes.
                if (!rebuilt.hasStAssociationLookup && !hasStAssociationLookup && original.IsLive &&
                    (key.Reference is RubyInteger or RubyFloat ||
                        key.Reference is not RubyRational && keyMethods.UsesObjectHash(key)))
                    _ = Find(key, previousHash);
            }
            // Commit only after all callbacks succeed. Keep surviving Entry
            // identities so an older ordinary Find never reads a freed slot.
            var committed = survivors.Select(pair => (
                Original: pair.Original.IsLive ? pair.Original : new Entry(default, default, null),
                pair.Rebuilt)).ToList();
            Clear();
            var replacementEntries = new List<Entry>(committed.Count);
            foreach (var (original, replacement) in committed)
            {
                original.Key = replacement.Key;
                original.Value = replacement.Value;
                original.StringHash = replacement.StringHash;
                original.IsLive = true;
                replacementEntries.Add(original);
            }
            entries = replacementEntries;
            count = survivors.Count;
        }
        finally
        {
            checkedIterationDepth--;
            checkedInsertionError = previousError;
            EndTraversal();
        }
    }

    internal void CompareByIdentity(Func<Exception> iterationError)
    {
        if (ComparesByIdentity)
            return;
        if (IsCheckedIterationActive)
            throw iterationError();
        ComparesByIdentity = true;
        hasStAssociationLookup = true;
        // Identity hashing does not inspect Strings or invoke Ruby callbacks.
        // Keep stable Entry objects for an ordinary reentrant Find.
        foreach (var entry in entries)
            entry.StringHash = null;
    }

    internal RubyHash(RubyClass type, RubyHash.KeyMethods keyMethods,
        RubySymbol firstKey, RubyValue firstValue, bool keywords = false)
        : this(type, keyMethods, keywords)
    {
        entries.Add(new Entry(firstKey, firstValue, CaptureSmallHash(RuntimeHelpers.GetHashCode(firstKey))));
        count++;
    }

    public bool IsKeywordArguments { get; private set; } = keywords;

    public void ClearKeywordFlag() => IsKeywordArguments = false;

    internal void RestoreKeywordFlag(bool keywords) => IsKeywordArguments = keywords;

    public int Count => count;

    // Unset is the allocation-time nil default. Keeping the scalar separate
    // from entries also preserves it across clear/removal and keyword reads.
    internal RubyValue DefaultValue { get; set; }

    internal RubyValue DefaultProc { get; set; }

    internal void SetScalarDefault(RubyValue value)
    {
        DefaultValue = value;
        DefaultProc = default;
    }

    internal void SetProcDefault(RubyValue proc)
    {
        DefaultValue = default;
        DefaultProc = proc;
    }

    internal void CopyDefaultsFrom(RubyHash source)
    {
        DefaultValue = source.DefaultValue;
        DefaultProc = source.DefaultProc;
    }

    internal bool IsCheckedIterationActive => checkedIterationDepth != 0;

    // Replace the payload only, retaining receiver metadata and active search
    // slots. Native conversion may return this same Hash: defaults survive,
    // but clearing happens before copying, so the resulting contents are empty.
    internal void ReplaceEntriesAndDefaultsFrom(RubyHash source)
    {
        CopyDefaultsFrom(source);
        // Native hash_copy uses st_add_direct for an AR source copied into a
        // retained ST destination. That path observes each key's current hash;
        // other table combinations preserve captured hashes without hashing.
        var rehashKeys = hasStAssociationLookup && !source.hasStAssociationLookup;
        ComparesByIdentity = source.ComparesByIdentity;
        hasStAssociationLookup |= source.hasStAssociationLookup;
        Clear();
        if (rehashKeys)
        {
            // A hash callback can clear the small source table.
            foreach (var (key, value) in source.Entries.ToArray())
            {
                var hash = KeyHash(key);
                entries.Add(new Entry(key, value, hash));
                count++;
            }
            return;
        }
        var bound = source.entries.Count;
        for (var index = 0; index < bound; index++)
        {
            var entry = source.entries[index];
            if (!entry.IsLive)
                continue;
            entries.Add(new Entry(entry.Key, entry.Value, entry.StringHash));
            count++;
        }
    }

    // Native Hash copies preserve nominal class, shallow ivars and captured
    // insertion hashes, without initialize, singleton methods or Ruby helpers.
    internal RubyHash Copy(bool keywords = false, RubyValue[]? excludedKeys = null)
    {
        var copy = new RubyHash(Class, keyMethods, keywords);
        CopyInstanceVariablesTo(copy);
        copy.CopyDefaultsFrom(this);
        copy.hasStAssociationLookup = hasStAssociationLookup;
        copy.ComparesByIdentity = ComparesByIdentity;
        foreach (var entry in entries)
        {
            if (!entry.IsLive || excludedKeys?.Any(key => ComparesByIdentity
                ? RubyInterpreter.NativeValueIdentity(key, entry.Key) : KeysEqual(key, entry.Key)) == true)
                continue;
            copy.entries.Add(new Entry(entry.Key, entry.Value, entry.StringHash));
            copy.count++;
        }
        return copy;
    }

    // hash_dup_with_compare_by_id allocates a base Hash with nil defaults and
    // no object metadata, then copies its table (including captured hashes).
    // Filtering that private copy must not reinsert, snapshot or rehash keys.
    internal RubyHash CopyForReject(RubyClass baseHashClass)
    {
        var copy = new RubyHash(baseHashClass, keyMethods)
        {
            ComparesByIdentity = ComparesByIdentity,
            hasStAssociationLookup = hasStAssociationLookup
        };
        foreach (var entry in entries)
        {
            if (!entry.IsLive)
                continue;
            copy.entries.Add(new Entry(entry.Key, entry.Value, entry.StringHash));
            copy.count++;
        }
        return copy;
    }

    // A yielded pair captures the then-current references. Subsequent removal
    // cannot invalidate it; unvisited dead entries are skipped and new entries
    // are outside this traversal's initial bound. Finally also runs on disposal.
    public IEnumerable<(RubyValue Key, RubyValue Value)> Entries
    {
        get
        {
            traversalDepth++;
            try
            {
                var table = entries;
                var bound = table.Count;
                for (var index = 0; index < bound; index++)
                {
                    var entry = table[index];
                    if (entry.IsLive)
                        yield return (entry.Key, entry.Value);
                }
            }
            finally { EndTraversal(); }
        }
    }

    public RubyValue Get(RubyValue key) => TryGet(key, out var value) ? value : default;

    // Association callbacks run under native checked iteration. Keep this
    // distinct from ordinary Entries/Find lifetime protection, which permits
    // insertion. Nested associations restore the outer error factory on exit.
    internal IEnumerable<(RubyValue Key, RubyValue Value)> CheckedEntries(Func<Exception> insertionError,
        Func<Exception>? representationError = null)
    {
        var originalRepresentation = hasStAssociationLookup;
        var previousError = checkedInsertionError;
        // Frozen hashes still need stable slots. Native foreach only adds an
        // iteration guard when the receiver was mutable on entry.
        var guardIteration = !IsFrozen;
        if (guardIteration)
        {
            checkedIterationDepth++;
            checkedInsertionError = insertionError;
        }
        traversalDepth++;
        try
        {
            var table = entries;
            var bound = table.Count;
            // AR foreach captures its bound; ST foreach observes entries_bound
            // on each iteration, including keys inserted by direct tally.
            for (var index = 0; index < (originalRepresentation ? table.Count : bound); index++)
            {
                var entry = table[index];
                if (!entry.IsLive)
                    continue;
                yield return (entry.Key, entry.Value);
                // Direct tally updates can convert AR to ST during a callback.
                // Native foreach detects that conversion only on callback return.
                CheckIterationRepresentation(originalRepresentation, representationError);
            }
        }
        finally
        {
            if (guardIteration)
            {
                checkedIterationDepth--;
                checkedInsertionError = previousError;
            }
            EndTraversal();
        }
    }

    internal bool AnyCheckedEntry(Func<RubyValue, RubyValue, bool> predicate, Func<Exception> insertionError)
    {
        var originalRepresentation = hasStAssociationLookup;
        foreach (var (key, value) in CheckedEntries(insertionError))
        {
            if (!predicate(key, value))
                continue;
            // ar_foreach_check validates the table after ST_STOP as well.
            CheckIterationRepresentation(originalRepresentation);
            return true;
        }
        return false;
    }

    private void CheckIterationRepresentation(bool originalRepresentation, Func<Exception>? representationError = null)
    {
        if (originalRepresentation != hasStAssociationLookup)
            throw (representationError ?? representationChangedError)!();
    }

    internal bool TryAssociationFast(RubyValue query, Func<RubyValue, RubyValue, bool> equal,
        Func<Exception> insertionError, out RubyValue value)
    {
        value = default;
        if (ComparesByIdentity || !hasStAssociationLookup || count == 0)
            return false;
        var previousError = checkedInsertionError;
        var guardIteration = !IsFrozen;
        if (guardIteration)
        {
            checkedIterationDepth++;
            checkedInsertionError = insertionError;
        }
        traversalDepth++;
        try
        {
            var hash = KeyHash(query);
            var table = entries;
            var bound = table.Count;
            for (var index = 0; index < bound; index++)
            {
                var entry = table[index];
                if (!entry.IsLive)
                    continue;
                // The normal ST association lookup retains its key hashing but
                // replaces eql? with query-to-stored rb_equal.
                var candidate = hash.HasValue ? hash == entry.StringHash : KeysEqual(query, entry.Key);
                if (candidate && equal(query, entry.Key) && entry.IsLive)
                {
                    value = entry.Value;
                    return true;
                }
            }
            return false;
        }
        finally
        {
            EndTraversal();
            if (guardIteration)
            {
                checkedIterationDepth--;
                checkedInsertionError = previousError;
            }
        }
    }

    internal bool TryGet(RubyValue key, out RubyValue value)
    {
        value = default;
        // Retained ST still calls Ruby hash hooks. Built-in keys keep their
        // logical-empty lookup policy, including String cache state.
        if (count == 0 && !(hasStAssociationLookup && keyMethods.UsesObjectHash(key)))
            return false;
        var entry = Find(key, ProbeHash(key));
        if (entry is null)
            return false;
        value = entry.Value;
        return true;
    }

    public void Set(RubyValue key, RubyValue value)
        => MergeEntry(key, value, null, null);

    internal void SetLiteral(RubyValue key, RubyValue value)
    {
        // MRI bulk insertion stringifies before probing. A shared frozen root
        // can carry a different coderange from the incoming byte slice.
        // Ordinary []= probes with the original key in MergeEntry instead.
        if (!ComparesByIdentity && key.Reference is RubyString { IsFrozen: false, Class: RubyStringClass stringClass } text)
            key = stringClass.SnapshotHashKey(text);
        Set(key, value);
    }

    // The direct Enumerable hash updates retain incoming String keys and
    // bypass the guards and String-key snapshot used by ordinary assignment.
    internal void UpdateDirectEntry(RubyValue key, Func<bool, RubyValue, RubyValue> update,
        Func<Exception> representationError, bool checkRepresentation = false)
    {
        var wasSt = hasStAssociationLookup;
        var hash = ProbeHash(key);
        var entry = Find(key, hash, retainRemovedMatch: true);
        var replacement = entry is { IsLive: false } ? default : update(entry is not null, entry?.Value ?? default);
        // ar_update checks the representation after eql? and its update
        // callback, even when the update will stop at an existing key.
        if (checkRepresentation && wasSt != hasStAssociationLookup)
            throw representationError();
        if (entry is not null)
        {
            if (entry.IsLive)
                entry.Value = replacement;
            return;
        }
        // ar_update calls the update function before discovering its full
        // table, then converts and retries the original key in the ST table.
        if (!hasStAssociationLookup && count == 8)
        {
            PromoteTable();
            representationChangedError = representationError;
            UpdateDirectEntry(key, update, representationError, checkRepresentation);
            return;
        }
        entries.Add(new Entry(key, replacement, ComparesByIdentity ? null : hash));
        count++;
        hasStAssociationLookup |= count > 8;
    }

    // Native update uses one lookup except its AR-to-ST retry, and yields the stored
    // key, old value and captured source value. Keep the slot alive through the
    // callback, but never resurrect an entry removed by that callback.
    internal void MergeEntry(RubyValue key, RubyValue value,
        Func<RubyValue, RubyValue, RubyValue, RubyValue>? conflict,
        Func<Exception>? insertionError, Func<Exception>? writeError = null,
        Func<Exception>? frozenWriteError = null)
    {
        var hash = ProbeHash(key);
        var entry = Find(key, hash, retainRemovedMatch: true);
        if (entry is null)
        {
            if (checkedIterationDepth != 0)
                throw (writeError ?? checkedInsertionError)!();
            if (IsFrozen && frozenWriteError is not null)
                throw frozenWriteError();
            // Native AR-to-ST conversion rehashes its existing keys before
            // inserting the ninth. This observes live subclass key bytes and
            // coderanges without invoking Ruby String#hash overrides.
            if (!hasStAssociationLookup && count == 8)
            {
                PromoteTable();
                // A previously mutated retained key may now match. Native
                // retries ST lookup with the original incoming object, before
                // any insertion snapshot, and may yield a conflict at Count 8.
                hash = KeyHash(key);
                entry = Find(key, hash, retainRemovedMatch: true);
                if (entry is null && IsFrozen && frozenWriteError is not null)
                    throw frozenWriteError();
            }
        }
        if (entry is null)
        {
            if (checkedIterationDepth != 0)
                throw (writeError ?? checkedInsertionError)!();
            // rb_obj_class (nominal class), unlike the raw class used by eql?,
            // ignores a singleton class. String subclasses remain live keys.
            if (!ComparesByIdentity && key.Reference is RubyString { IsFrozen: false, Class: RubyStringClass stringClass } text)
                key = stringClass.SnapshotHashKey(text, hash!.Value);
            entries.Add(new Entry(key, value, ComparesByIdentity ? null : hash));
            count++;
            // CRuby's normal AR table converts on insertion of its ninth key.
            // Removal/clear do not turn a retained ST table back into AR.
            hasStAssociationLookup |= count > 8;
        }
        else if (!entry.IsLive)
            return;
        else if (conflict is null)
            WriteValue(entry, entry.Value, value);
        else
        {
            var oldValue = entry.Value;
            var previousError = checkedInsertionError;
            checkedIterationDepth++;
            checkedInsertionError = insertionError;
            traversalDepth++;
            RubyValue replacement;
            try
            {
                replacement = conflict(entry.Key, oldValue, value);
            }
            finally
            {
                EndTraversal();
                checkedIterationDepth--;
                checkedInsertionError = previousError;
            }
            if (entry.IsLive)
                WriteValue(entry, oldValue, replacement);
        }

        void WriteValue(Entry slot, RubyValue oldValue, RubyValue replacement)
        {
            // tbl_update_modify compares with the value captured before the
            // conflict callback, which may have updated the live slot itself.
            if (IsFrozen && frozenWriteError is not null &&
                !RubyInterpreter.NativeValueIdentity(oldValue, replacement))
                throw frozenWriteError();
            slot.Value = replacement;
        }
    }

    private void PromoteTable()
    {
        // hash.c ar_force_convert_table captures keys before calling Ruby.
        // Publish hashes only after every callback succeeds. Deletions can
        // release the original slots and nested writes can promote first.
        var snapshot = entries.Where(entry => entry.IsLive)
            .Select(entry => (Slot: entry, entry.Key, Hash: (ulong?)null)).ToArray();
        for (var i = 0; i < snapshot.Length; i++)
            snapshot[i].Hash = KeyHash(snapshot[i].Key);
        if (hasStAssociationLookup)
            return;
        foreach (var (slot, key, hash) in snapshot)
            if (slot.IsLive && slot.Key.HasSameIdentity(key))
                slot.StringHash = hash;
        hasStAssociationLookup = true;
    }

    internal static bool KeysEqual(RubyValue left, RubyValue right) =>
        left.HasSameIdentity(right) ||
        (left.Reference is RubyInteger x && right.Reference is RubyInteger y && x.Value == y.Value) ||
        (left.Reference is RubyRational r && right.Reference is RubyRational s && r.HasSameComponents(s)) ||
        (left.Reference is RubyString a && right.Reference is RubyString b && RubyString.EqualsBytesAndEncoding(a, b));

    private ulong? KeyHash(RubyValue key)
    {
        if (ComparesByIdentity)
            return null;
        if (key.Reference is RubyString text)
            return text.HashKey();
        if (key.IsInteger)
            return CaptureSmallHash(RubyInteger.ValueHash(key));
        if (key.Reference is RubyFloat number)
            return CaptureSmallHash(number.ValueHash());
        if (key.Reference is RubySymbol symbol)
            return CaptureSmallHash(RuntimeHelpers.GetHashCode(symbol));
        var hash = keyMethods.OtherHash(key);
        // The callback can switch this same table to identity comparison.
        return ComparesByIdentity ? null : hash;
    }

    private ulong? ProbeHash(RubyValue key)
    {
        var wasSt = hasStAssociationLookup;
        var hash = KeyHash(key);
        // AR lookup, update and deletion restart in ST if the key's hash hook
        // promoted the table. An identity transition bypasses the second hook.
        return !wasSt && hasStAssociationLookup && !ComparesByIdentity ? KeyHash(key) : hash;
    }

    internal bool TryDelete(RubyValue key, out RubyValue value)
    {
        // ar_delete hashes even a fresh-empty receiver, unlike ar_lookup.
        var entry = Find(key, ProbeHash(key));
        value = default;
        if (entry is null)
            return false;
        value = entry.Value;
        entry.IsLive = false;
        entry.Key = default;
        entry.Value = default;
        count--;
        CompactIfSafe();
        return true;
    }

    internal void Clear()
    {
        // Retain stable slots while Find/Entries are active. Reentrant callers
        // must observe dead candidates immediately, with no retained payloads.
        foreach (var entry in entries)
        {
            entry.IsLive = false;
            entry.Key = default;
            entry.Value = default;
        }
        count = 0;
        CompactIfSafe();
    }

    // Native compact filters by NIL_P(value), without key lookup or Ruby
    // equality/default callbacks. Deletion remains legal under checked
    // iteration; active Find/Entries keep their stable Entry objects until exit.
    internal bool RemoveNilValues(RubyObject nil)
    {
        var removed = false;
        foreach (var entry in entries)
        {
            if (!entry.IsLive || entry.Value.Reference != nil)
                continue;
            entry.IsLive = false;
            entry.Key = default;
            entry.Value = default;
            count--;
            removed = true;
        }
        CompactIfSafe();
        return removed;
    }

    internal void DeleteIf(Func<RubyValue, RubyValue, bool> predicate, Func<Exception> insertionError)
    {
        var previousError = checkedInsertionError;
        checkedIterationDepth++;
        checkedInsertionError = insertionError;
        traversalDepth++;
        try
        {
            var table = entries;
            var bound = table.Count;
            for (var index = 0; index < bound; index++)
            {
                var entry = table[index];
                if (!entry.IsLive)
                    continue;
                // Capture both arguments before Ruby runs. Remove the stable
                // slot directly, never rehashing or resurrecting a slot the
                // callback has already deleted (including through clear).
                var key = entry.Key;
                var value = entry.Value;
                if (!predicate(key, value) || !entry.IsLive)
                    continue;
                entry.IsLive = false;
                entry.Key = default;
                entry.Value = default;
                count--;
            }
        }
        finally
        {
            checkedIterationDepth--;
            checkedInsertionError = previousError;
            EndTraversal();
        }
    }

    // rb_hash_transform_values walks its captured private table, replacing
    // values directly without observing keys or looking up Ruby helpers.
    internal void TransformValues(Func<RubyValue, RubyValue> transform, Func<Exception> insertionError)
    {
        var previousError = checkedInsertionError;
        checkedIterationDepth++;
        checkedInsertionError = insertionError;
        traversalDepth++;
        try
        {
            var table = entries;
            var bound = table.Count;
            for (var index = 0; index < bound; index++)
            {
                var entry = table[index];
                if (!entry.IsLive)
                    continue;
                var replacement = transform(entry.Value);
                // Never revive a removed slot if a host callback reaches it.
                if (entry.IsLive)
                    entry.Value = replacement;
            }
        }
        finally
        {
            checkedIterationDepth--;
            checkedInsertionError = previousError;
            EndTraversal();
        }
    }

    internal bool TryShift(out RubyValue key, out RubyValue value)
    {
        // Select the oldest live slot directly: no key hashing, comparison or
        // Ruby helpers. Keep active Find/Entries slots stable until disposal.
        foreach (var entry in entries)
        {
            if (!entry.IsLive)
                continue;
            key = entry.Key;
            value = entry.Value;
            entry.IsLive = false;
            entry.Key = default;
            entry.Value = default;
            count--;
            CompactIfSafe();
            return true;
        }
        key = value = default;
        return false;
    }

    private Entry? Find(RubyValue key, ulong? hash, bool retainRemovedMatch = false)
    {
        // Stable slots and Entry lifetimes survive reentrant deletion.
        // A write to a matched callback slot that died in eql? can finish
        // without touching the dead slot or inserting over a nested write.
        traversalDepth++;
        try
        {
            var table = entries;
            var bound = table.Count;
            for (var index = 0; index < bound; index++)
            {
                var entry = table[index];
                if (!entry.IsLive || hash != entry.StringHash)
                    continue;
                var equal = ComparesByIdentity ? RubyInterpreter.NativeValueIdentity(key, entry.Key)
                    : (key.Reference, entry.Key.Reference) switch
                    {
                        (RubyString, RubyString) => keyMethods.StringEqual(key, entry.Key),
                        (RubySymbol, RubySymbol) => key.HasSameIdentity(entry.Key),
                        _ when hash.HasValue => keyMethods.Eql(key, entry.Key),
                        _ => KeysEqual(key, entry.Key)
                    };
                if (equal && (entry.IsLive || retainRemovedMatch && hash.HasValue &&
                    key.Reference is not (RubyString or RubyRational)))
                    return entry;
            }
            return null;
        }
        finally { EndTraversal(); }
    }

    private void EndTraversal()
    {
        traversalDepth--;
        CompactIfSafe();
    }

    private void CompactIfSafe()
    {
        if (traversalDepth != 0)
            return;
        // Release all slots on empty and amortize other compactions. Removed
        // entries already released their key/value references at deletion time.
        if (count == 0)
            entries.Clear();
        else if (entries.Count - count >= 32 && entries.Count - count >= count)
            entries.RemoveAll(entry => !entry.IsLive);
    }
}
