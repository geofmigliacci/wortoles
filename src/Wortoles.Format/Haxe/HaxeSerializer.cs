
namespace Wortoles.Format.Haxe;

/// <inheritdoc />
public sealed class HaxeSerializer : IHaxeSerializer
{
    public T? Deserialize<T>(string text) => (T?)HaxeBinder.Bind(HaxeReader.Read(text), typeof(T), "$");

    public object? Deserialize(string text) => HaxeReader.Read(text);

    public string Serialize(object? tree) => HaxeWriter.Write(tree);
}