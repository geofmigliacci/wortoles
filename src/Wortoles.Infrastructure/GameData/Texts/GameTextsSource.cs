namespace Wortoles.Infrastructure.GameData.Texts;

/// <summary>A place where a copy of the game's texts can be.</summary>
/// <param name="Name">The place as the log names it, relative to the game's folder.</param>
/// <param name="Read">The bytes of that copy; null when there is none.</param>
internal sealed record GameTextsSource(string Name, Func<byte[]?> Read);