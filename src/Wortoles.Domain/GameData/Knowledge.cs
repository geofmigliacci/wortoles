namespace Wortoles.Domain.GameData;

/// <summary>A knowledge a Way can teach (<c>craft</c> sheet, tool <c>Path*Knowledge</c>); <c>Require</c> lists the knowledge to learn first.</summary>
public sealed record Knowledge(string Id, string Name, string? Description, IconRef? Icon, IReadOnlyList<string> Require);