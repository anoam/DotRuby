namespace DotRuby.Interpreter;

internal sealed class RubyHash(RubyClass type, Func<RubyValue, RubyValue, bool> stringKeysEqual,
    bool keywords = false) : RubyObject(type)
{
    private sealed class Entry(RubyValue key, RubyValue value, ulong? stringHash)
    {
        public RubyValue Key { get; set; } = key;
        public bool IsLive { get; set; } = true;
        public RubyValue Value { get; set; } = value;
        public ulong? StringHash { get; set; } = stringHash;
    }

    // Keep insertion order and the hash captured by each insertion path.
    // Other key kinds retain the existing identity/integer model.
    private List<Entry> entries = [];
    private int count;
    private int traversalDepth;
    private int checkedIterationDepth;
    private Func<Exception>? checkedInsertionError;
    private bool hasStAssociationLookup;
    private Func<Exception>? representationChangedError;

    internal bool ComparesByIdentity { get; private set; }

    // Private object-model state; Ruby-visible Object/Hash freeze is not yet exposed.
    internal bool IsFrozen { get; set; }

    // rb_hash_new_with_size chooses the initial table from the input size,
    // before duplicate insertion can reduce the resulting logical count.
    internal static RubyHash CreateWithSize(RubyClass type,
        Func<RubyValue, RubyValue, bool> stringKeysEqual, int capacity) => new(type, stringKeysEqual)
        {
            entries = new List<Entry>(capacity),
            hasStAssociationLookup = capacity > 8
        };

    internal void Rehash(Func<Exception> iterationError, Func<Exception> insertionError)
    {
        // Native rejects even an empty or identity table during checked iteration.
        if (IsCheckedIterationActive)
            throw iterationError();
        var rebuilt = new RubyHash(Class, stringKeysEqual)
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

    internal RubyHash(RubyClass type, Func<RubyValue, RubyValue, bool> stringKeysEqual,
        RubySymbol firstKey, RubyValue firstValue, bool keywords = false)
        : this(type, stringKeysEqual, keywords)
    {
        entries.Add(new Entry(firstKey, firstValue, null));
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
        var rehashStrings = hasStAssociationLookup && !source.hasStAssociationLookup;
        ComparesByIdentity = source.ComparesByIdentity;
        hasStAssociationLookup |= source.hasStAssociationLookup;
        Clear();
        var bound = source.entries.Count;
        for (var index = 0; index < bound; index++)
        {
            var entry = source.entries[index];
            if (!entry.IsLive)
                continue;
            entries.Add(new Entry(entry.Key, entry.Value,
                rehashStrings ? KeyHash(entry.Key) : entry.StringHash));
            count++;
        }
    }

    // Native Hash copies preserve nominal class, shallow ivars and captured
    // insertion hashes, without initialize, singleton methods or Ruby helpers.
    internal RubyHash Copy(bool keywords = false, RubyValue[]? excludedKeys = null)
    {
        var copy = new RubyHash(Class, stringKeysEqual, keywords);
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
        var copy = new RubyHash(baseHashClass, stringKeysEqual)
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
        checkedIterationDepth++;
        checkedInsertionError = insertionError;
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
            checkedIterationDepth--;
            checkedInsertionError = previousError;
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
        checkedIterationDepth++;
        checkedInsertionError = insertionError;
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
                // replaces eql? with query-to-stored rb_equal. General custom
                // hash/eql and random native bucket collisions remain bounded.
                var candidate = query.Reference is RubyString
                    ? entry.Key.Reference is RubyString && hash == entry.StringHash
                    : KeysEqual(query, entry.Key);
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
            checkedIterationDepth--;
            checkedInsertionError = previousError;
        }
    }

    internal bool TryGet(RubyValue key, out RubyValue value)
    {
        value = default;
        // Native fresh-empty AR lookup returns before hashing (and observing a String's
        // coderange). Set must still hash the first insertion independently.
        if (count == 0)
            return false;
        var entry = Find(key, KeyHash(key));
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
        var hash = KeyHash(key);
        var entry = Find(key, hash);
        var replacement = update(entry is not null, entry?.Value ?? default);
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
            foreach (var existing in entries)
                if (existing.IsLive)
                    existing.StringHash = KeyHash(existing.Key);
            hasStAssociationLookup = true;
            representationChangedError = representationError;
            UpdateDirectEntry(key, update, representationError, checkRepresentation);
            return;
        }
        entries.Add(new Entry(key, replacement, hash));
        count++;
        hasStAssociationLookup |= count > 8;
    }

    // Native update uses one lookup except its AR-to-ST retry, and yields the stored
    // key, old value and captured source value. Keep the slot alive through the
    // callback, but never resurrect an entry removed by that callback.
    internal void MergeEntry(RubyValue key, RubyValue value,
        Func<RubyValue, RubyValue, RubyValue, RubyValue>? conflict,
        Func<Exception>? insertionError, Func<Exception>? writeError = null)
    {
        var hash = KeyHash(key);
        var entry = Find(key, hash);
        if (entry is null)
        {
            if (checkedIterationDepth != 0)
                throw (writeError ?? checkedInsertionError)!();
            // Native AR-to-ST conversion rehashes its existing keys before
            // inserting the ninth. This observes live subclass key bytes and
            // coderanges without invoking Ruby String#hash overrides.
            if (!hasStAssociationLookup && count == 8)
            {
                foreach (var existing in entries)
                    if (existing.IsLive)
                        existing.StringHash = KeyHash(existing.Key);
                hasStAssociationLookup = true;
                // A previously mutated retained key may now match. Native
                // retries ST lookup with the original incoming object, before
                // any insertion snapshot, and may yield a conflict at Count 8.
                hash = KeyHash(key);
                entry = Find(key, hash);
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
            entries.Add(new Entry(key, value, hash));
            count++;
            // CRuby's normal AR table converts on insertion of its ninth key.
            // Removal/clear do not turn a retained ST table back into AR.
            hasStAssociationLookup |= count > 8;
        }
        else if (conflict is null)
            entry.Value = value;
        else
        {
            var previousError = checkedInsertionError;
            checkedIterationDepth++;
            checkedInsertionError = insertionError;
            traversalDepth++;
            try
            {
                var replacement = conflict(entry.Key, entry.Value, value);
                if (entry.IsLive)
                    entry.Value = replacement;
            }
            finally
            {
                EndTraversal();
                checkedIterationDepth--;
                checkedInsertionError = previousError;
            }
        }
    }

    internal static bool KeysEqual(RubyValue left, RubyValue right) =>
        left.HasSameIdentity(right) ||
        (left.Reference is RubyInteger x && right.Reference is RubyInteger y && x.Value == y.Value) ||
        (left.Reference is RubyString a && right.Reference is RubyString b && RubyString.EqualsBytesAndEncoding(a, b));

    private ulong? KeyHash(RubyValue key) =>
        !ComparesByIdentity && key.Reference is RubyString text ? text.HashKey() : null;

    internal bool TryDelete(RubyValue key, out RubyValue value)
    {
        // ar_delete hashes even a fresh-empty receiver, unlike ar_lookup.
        var entry = Find(key, KeyHash(key));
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

    private Entry? Find(RubyValue key, ulong? hash)
    {
        // Stable slots and Entry lifetimes survive reentrant deletion. A deleted
        // candidate cannot match or be resurrected even if eql? returned true.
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
                    : key.Reference is RubyString && entry.Key.Reference is RubyString
                    ? stringKeysEqual(key, entry.Key)
                    : KeysEqual(key, entry.Key);
                if (equal && entry.IsLive)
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
