using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>What an editor's flush did to the object graph: byte ranges whose objects are gone, and objects that are new (uid and class).</summary>
internal sealed record ObjectDelta(IReadOnlyList<ByteRange> Removed, IReadOnlyList<(int Uid, string Class)> Added)
{
    public static readonly ObjectDelta Empty = new([], []);
}