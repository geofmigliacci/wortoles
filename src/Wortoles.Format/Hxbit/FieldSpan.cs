namespace Wortoles.Format.Hxbit;

/// <summary>Byte span and decoded value of one field.</summary>
public sealed record FieldSpan(int Start, int End, object? Value)
{
    public ByteRange Range => new(Start, End);
}