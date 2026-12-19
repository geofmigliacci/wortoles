using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Units;

/// <summary>What only a unit added in the editor has, until it is saved: what the save needs to create it.</summary>
internal sealed record Recruit(bool Woman, bool IsMount, StartingGear? Gear, IReadOnlyList<int> Uids)
{
    /// <summary>The uids a unit needs besides its own: its skill bars, its three class objects and up to three items.</summary>
    public const int UidCount = 7;
}