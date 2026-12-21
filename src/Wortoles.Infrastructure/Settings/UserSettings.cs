namespace Wortoles.Infrastructure.Settings;

/// <summary>What the user chose for the editor itself, kept between runs.</summary>
public sealed record UserSettings
{
    /// <summary>The Wartales folder the user chose; null to look for it in the stores.</summary>
    public string? GameFolder { get; init; }
}