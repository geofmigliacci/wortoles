
namespace Wortoles.Format.Haxe;

/// <summary>
/// Haxe's text serialization (<c>haxe.Serializer</c> / <c>haxe.Unserializer</c>), the format of the save header. The typed read maps objects to
/// records and classes by camelCase property name; the untyped calls work on a dynamic tree (null, int, double, bool, string, DateTime,
/// <c>List&lt;object?&gt;</c>, <c>Dictionary&lt;string, object?&gt;</c>).
/// </summary>
public interface IHaxeSerializer
{
    /// <summary>Reads <paramref name="text"/> into <typeparamref name="T"/>; throws <see cref="InvalidDataException"/> when it is malformed or does not fit the type.</summary>
    T? Deserialize<T>(string text);

    /// <summary>Reads <paramref name="text"/> into a dynamic tree; throws <see cref="InvalidDataException"/> when it is malformed or of an unsupported type.</summary>
    object? Deserialize(string text);

    /// <summary>Writes a dynamic tree; throws <see cref="NotSupportedException"/> for a type the format writer does not handle.</summary>
    string Serialize(object? tree);
}