namespace Wortoles.Infrastructure.Stores;

/// <summary>A folder where a store says it installed a game, and the version it gives it; null when it gives none.</summary>
internal sealed record GameInstall(string Folder, string? Version);