namespace DotRuby.Interpreter;

// Owned by this runtime's String class. Only new mutable bare String Hash
// keys enter here; frozen inputs, metadata-bearing keys and ordinary String
// snapshots never register. Native fstrings are weak VM entries too.
internal sealed class RubyHashStringKeyPool
{
    private readonly Dictionary<ulong, LinkedList<WeakReference<RubyString>>> buckets = [];
    private readonly Queue<(ulong Hash, LinkedListNode<WeakReference<RubyString>> Node)> cleanup = [];

    internal RubyString GetOrCreate(RubyString source, ulong hash)
    {
        lock (buckets)
        {
            // Every node is queued once. Visit at most two weak slots per call,
            // including hits; new slots join the tail. All initially queued
            // nodes are visited after at most ceil(initial count / 2) calls.
            var budget = Math.Min(2, cleanup.Count);
            for (var index = 0; index < budget; index++)
            {
                var pending = cleanup.Dequeue();
                if (pending.Node.Value.TryGetTarget(out _))
                    cleanup.Enqueue(pending);
                else if (pending.Node.List is { } deadBucket)
                {
                    deadBucket.Remove(pending.Node);
                    if (deadBucket.Count == 0 &&
                        buckets.TryGetValue(pending.Hash, out var current) &&
                        ReferenceEquals(current, deadBucket))
                        buckets.Remove(pending.Hash);
                }
            }
            if (!buckets.TryGetValue(hash, out var bucket))
                buckets.Add(hash, bucket = []);
            foreach (var reference in bucket)
                if (reference.TryGetTarget(out var existing) &&
                    existing.Encoding.Kind == source.Encoding.Kind &&
                    existing.Bytes.SequenceEqual(source.Bytes))
                    return existing;

            // Hashing was already observed before insertion. Keep that saved
            // coderange and the exact tag, and detach any borrowed host bytes.
            var frozen = source.Snapshot(frozen: true, copyBorrowed: true);
            var node = bucket.AddLast(new WeakReference<RubyString>(frozen));
            cleanup.Enqueue((hash, node));
            return frozen;
        }
    }
}
