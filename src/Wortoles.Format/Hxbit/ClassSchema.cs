namespace Wortoles.Format.Hxbit;

public sealed class ClassSchema
{
    public required string Name { get; init; }
    public int Index { get; init; }
    public int Uid { get; init; }
    public bool IsFinal { get; init; }
    /// <summary>Field names (class) or constructor names (enum).</summary>
    public string?[] Names { get; set; } = [];
    /// <summary>Field types (class) or constructor arg types (enum, null = no args).</summary>
    public TypeDesc?[] Types { get; set; } = [];
}