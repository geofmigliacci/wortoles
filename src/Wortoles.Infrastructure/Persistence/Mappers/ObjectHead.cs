using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>What every object written into a save starts with.</summary>
internal static class ObjectHead
{
    /// <summary>
    /// The start of a new object: its uid, then its class key. The key is left out when the field can hold no other class, which the save marks on
    /// the class <paramref name="declared"/> for the field (the object's own class, unless given).
    /// </summary>
    public static byte[] Bytes(SaveContext save, List<(int Uid, string Class)> added, int uid, string cls, string? declared = null)
    {
        added.Add((uid, cls));
        bool final = save.Graph.Walk.Header.Classes.FirstOrDefault(c => c.Name == (declared ?? cls))?.IsFinal == true;
        return final ? EditPlan.WInt(uid) : [.. EditPlan.WInt(uid), .. BitConverter.GetBytes((ushort)HxbitHeader.ClassHash(cls)).Reverse()];
    }
}