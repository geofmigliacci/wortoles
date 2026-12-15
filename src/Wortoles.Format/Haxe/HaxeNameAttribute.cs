
namespace Wortoles.Format.Haxe;

/// <summary>The Haxe key a property is stored under, when it is not the camelCase of the property name.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class HaxeNameAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}