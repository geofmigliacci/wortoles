namespace Wortoles.Infrastructure.Persistence.Storage;

/// <summary>The header section of a save as the game wrote it (Haxe text serialization); <see cref="Multi"/> is present in co-op saves.</summary>
public sealed record SaveHeader(
    string? GameName,
    string? Place,
    string? Region,
    double PlayTime,
    double IrlTime,
    object? Multi,
    string? TroopName,
    int UnitCount,
    double Time);