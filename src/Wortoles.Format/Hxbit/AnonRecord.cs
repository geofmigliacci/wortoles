namespace Wortoles.Format.Hxbit;

/// <summary>Where an anonymous structure of a known shape sits in the body: <c>Kind</c> is "path" or "counter".</summary>
public sealed record AnonRecord(string Kind, int Start, int End, IReadOnlyDictionary<string, FieldSpan> Fields);