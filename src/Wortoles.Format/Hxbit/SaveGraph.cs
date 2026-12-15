namespace Wortoles.Format.Hxbit;

/// <summary>A walked save seen as a graph: objects by uid, references followed.</summary>
public sealed class SaveGraph
{
    private readonly Dictionary<int, ObjectRecord> byUid;

    /// <summary>Every uid-only mention with where its object is written, sorted by that place. Built on the first <see cref="WouldDangle"/>.</summary>
    private Mention[]? mentions;

    public SaveGraph(WalkResult walk)
    {
        Walk = walk;
        byUid = walk.Objects.ToDictionary(o => o.Uid);
    }

    public WalkResult Walk { get; }

    public ObjectRecord this[int uid] => byUid[uid];

    public bool Contains(int uid) => byUid.ContainsKey(uid);

    public IEnumerable<ObjectRecord> OfClass(string name) => Walk.Objects.Where(o => o.Class == name && o.Fields is not null);

    /// <summary>The object a reference value points at; null for anything else.</summary>
    public ObjectRecord? Follow(object? value) => value is Ref r ? byUid.GetValueOrDefault(r.Uid) : null;

    public ObjectRecord? Follow(ObjectRecord? from, string field) => Follow(from?.Field(field)?.Value);

    /// <summary>The objects a list field references, in order.</summary>
    public List<ObjectRecord> FollowAll(ObjectRecord from, string field) =>
        [.. (from.Get<List<object?>>(field) ?? []).Select(Follow).OfType<ObjectRecord>()];

    /// <summary>The anonymous structures of a shape that sit inside a field.</summary>
    public IEnumerable<AnonRecord> AnonIn(string kind, FieldSpan within) =>
        Walk.Anon.Where(a => a.Kind == kind && a.Start >= within.Start && a.End <= within.End);

    /// <summary>
    /// Whether cutting the <paramref name="cut"/> byte ranges would drop the only written copy of an object the save mentions elsewhere:
    /// a later mention is only a uid, so it would dangle. Mentions inside <paramref name="alsoRewritten"/> go with the edit.
    /// </summary>
    public bool WouldDangle(ReadOnlySpan<ByteRange> cut, ByteRange? alsoRewritten = null)
    {
        ReadOnlySpan<Mention> sorted = Mentions();
        foreach (ByteRange range in cut)
        {
            // Only the objects written inside the range matter, so start at the first one instead of reading every mention.
            for (int i = ~sorted.BinarySearch(new FirstFrom(range.Start)); i < sorted.Length && sorted[i].Target.Start < range.End; i++)
            {
                ref readonly Mention mention = ref sorted[i];
                if (range.Contains(mention.Target) && alsoRewritten?.Contains(mention.At) != true && !Covers(cut, mention.At))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool Covers(ReadOnlySpan<ByteRange> ranges, int at)
    {
        foreach (ByteRange range in ranges)
        {
            if (range.Contains(at))
            {
                return true;
            }
        }

        return false;
    }

    private Mention[] Mentions() =>
        mentions ??= [.. Walk.BackRefs.Where(b => byUid.ContainsKey(b.Uid)).Select(b => new Mention(byUid[b.Uid].Range, b.At)).OrderBy(m => m.Target.Start)];

    /// <summary>A mention at <c>At</c> of the object written at <c>Target</c>.</summary>
    private readonly record struct Mention(ByteRange Target, int At);

    /// <summary>Sorts just before the mentions whose target starts at <c>start</c>: a binary search never matches it and lands on the first of them.</summary>
    private readonly struct FirstFrom(int start) : IComparable<Mention>
    {
        public int CompareTo(Mention other) => start <= other.Target.Start ? -1 : 1;
    }
}