namespace Wortoles.Domain.GameData;

/// <summary>An effect a skill's text names, and what it does. The icon is null for one the game gives none.</summary>
public sealed record SkillNote(string Name, string Description, IconRef? Icon);