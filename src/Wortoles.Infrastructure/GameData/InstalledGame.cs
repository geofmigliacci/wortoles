using Wortoles.Infrastructure.Stores;

namespace Wortoles.Infrastructure.GameData;

/// <summary>The Wartales in use: its own version, the store it comes from, and that store's number for it. Null for a version that cannot be read.</summary>
public sealed record InstalledGame(string? Version, GameStore Store, string? StoreVersion);