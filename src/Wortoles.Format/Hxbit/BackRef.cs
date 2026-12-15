namespace Wortoles.Format.Hxbit;

/// <summary>A later mention of an object already written in full: only its uid, at <c>At</c> for <c>Length</c> bytes.</summary>
public readonly record struct BackRef(int Uid, int At, int Length);