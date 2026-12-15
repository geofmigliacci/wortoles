namespace Wortoles.Format.Hxbit;

/// <summary>A hxbit PropTypeDesc. Name = class/enum name; Inner/Value = element types; Fields = anonymous structure.</summary>
public sealed record TypeDesc(TypeKind Kind, string? Name = null, TypeDesc? Inner = null, TypeDesc? Value = null, FieldDesc[]? Fields = null);