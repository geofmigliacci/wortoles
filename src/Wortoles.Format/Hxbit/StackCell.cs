namespace Wortoles.Format.Hxbit;

/// <summary>An inventory cell: obfuscated count check, count and the item reference.</summary>
public sealed record StackCell(FieldSpan Chk, FieldSpan Count, int ItemUid);