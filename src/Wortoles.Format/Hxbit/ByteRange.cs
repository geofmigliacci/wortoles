namespace Wortoles.Format.Hxbit;

/// <summary>A range of the body's bytes, from <c>Start</c> up to but not including <c>End</c>.</summary>
public readonly record struct ByteRange(int Start, int End)
{
    public bool Contains(int at) => at >= Start && at < End;

    public bool Contains(ByteRange other) => other.Start >= Start && other.End <= End;
}