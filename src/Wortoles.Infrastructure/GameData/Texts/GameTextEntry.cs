namespace Wortoles.Infrastructure.GameData.Texts;

/// <summary>What the game's texts say about one id. Each text is as the game wrote it, markup included (see <see cref="GameMarkup.Clean"/>), and null when the entry has none.</summary>
public sealed record GameTextEntry(string Id, string? Name, string? Text, string? Description);