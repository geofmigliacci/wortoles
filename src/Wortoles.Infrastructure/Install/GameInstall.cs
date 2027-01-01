namespace Wortoles.Infrastructure.Install;

/// <summary>A folder where a store says it installed a game, and the version it gives it; null when it gives none. Each store numbers in its own way, so two stores' versions cannot be compared.</summary>
public sealed record GameInstall(string Folder, GameStore Store, string? Version);