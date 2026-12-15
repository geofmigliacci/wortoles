namespace Wortoles.Format.Hxbit;

/// <summary>An object record. Fields are populated only for classes passed in <c>want</c>.</summary>
public sealed record ObjectRecord(int Uid, string Class, int Begin, int FieldsAt, int End, IReadOnlyDictionary<string, FieldSpan>? Fields)
{
    /// <summary>The bytes the whole record takes.</summary>
    public ByteRange Range => new(Begin, End);

    /// <summary>The field's span, or null when the object's class does not have it (older saves lack some).</summary>
    public FieldSpan? Field(string name) => Fields?.GetValueOrDefault(name);

    /// <summary>The field's decoded value, or the default when it is missing, null or of another type.</summary>
    public T? Get<T>(string name) => Field(name)?.Value is T value ? value : default;

    /// <summary>The strings of a list field; empty when it is missing or null.</summary>
    public List<string> Strings(string name) => [.. (Get<List<object?>>(name) ?? []).OfType<string>()];
}