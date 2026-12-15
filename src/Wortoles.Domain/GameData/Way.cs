namespace Wortoles.Domain.GameData;

/// <summary>One of the four Ways (Voies): Might, Trade, Crime, Mystery.</summary>
public sealed record Way(string Id, string Name, string? Description, IconRef? Icon, IReadOnlyList<Challenge> Challenges,
    IReadOnlyList<Knowledge> Knowledge, IReadOnlyList<WayReward> Rewards);