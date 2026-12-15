namespace Wortoles.Domain.Chests;

/// <summary>An armor reinforcement (an <c>ArmorLayer</c> item, such as LayerCommonArmor) sitting in one of the armor's slots.</summary>
public sealed record ItemLayer(int Uid, string Kind);