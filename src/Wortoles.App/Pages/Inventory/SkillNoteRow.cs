using Avalonia.Media;

namespace Wortoles.App.Pages.Inventory;

/// <summary>An effect explained under the item's skill.</summary>
public sealed record SkillNoteRow(string Name, string Description, IImage? Icon);