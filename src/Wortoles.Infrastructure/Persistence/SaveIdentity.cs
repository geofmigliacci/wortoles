namespace Wortoles.Infrastructure.Persistence;

/// <summary>A player a save mentions: their account id, and the name it goes with there, when it has one.</summary>
public sealed record SaveIdentity(string Id, string? Name);