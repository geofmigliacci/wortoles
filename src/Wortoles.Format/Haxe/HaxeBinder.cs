using System.Collections;
using System.Reflection;

namespace Wortoles.Format.Haxe;

/// <summary>Maps a dynamic tree to records and classes, by property name (camelCase, or <see cref="HaxeNameAttribute"/>).</summary>
internal static class HaxeBinder
{
    public static object? Bind(object? node, Type target, string path)
    {
        Type type = Nullable.GetUnderlyingType(target) ?? target;
        if (node is null)
        {
            return target.IsValueType && Nullable.GetUnderlyingType(target) is null ? Activator.CreateInstance(target) : null;
        }

        if (type == typeof(object) || type == typeof(string) || type == typeof(bool) || type == typeof(DateTime))
        {
            return type.IsInstanceOfType(node) ? node : throw Mismatch(path, type, node);
        }

        if (type == typeof(int))
        {
            return node switch
            {
                int i => i,
                double d when d == Math.Floor(d) && Math.Abs(d) <= int.MaxValue => (int)d,
                _ => throw Mismatch(path, type, node),
            };
        }

        if (type == typeof(double))
        {
            return node switch
            {
                double d => d,
                int i => (double)i,
                _ => throw Mismatch(path, type, node),
            };
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
        {
            return node is List<object?> items ? BindList(items, type, path) : throw Mismatch(path, type, node);
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Dictionary<,>) && type.GetGenericArguments()[0] == typeof(string))
        {
            return node is Dictionary<string, object?> map ? BindMap(map, type, path) : throw Mismatch(path, type, node);
        }

        return node is Dictionary<string, object?> fields ? BindObject(fields, type, path) : throw Mismatch(path, type, node);
    }

    private static IList BindList(List<object?> items, Type listType, string path)
    {
        Type element = listType.GetGenericArguments()[0];
        IList list = (IList)Activator.CreateInstance(listType)!;
        for (int i = 0; i < items.Count; i++)
        {
            list.Add(Bind(items[i], element, $"{path}[{i}]"));
        }

        return list;
    }

    private static IDictionary BindMap(Dictionary<string, object?> map, Type mapType, string path)
    {
        Type value = mapType.GetGenericArguments()[1];
        IDictionary result = (IDictionary)Activator.CreateInstance(mapType)!;
        foreach ((string key, object? v) in map)
        {
            result[key] = Bind(v, value, $"{path}.{key}");
        }

        return result;
    }

    private static object BindObject(Dictionary<string, object?> fields, Type type, string path)
    {
        ConstructorInfo ctor = type.GetConstructors().OrderByDescending(c => c.GetParameters().Length).FirstOrDefault()
            ?? throw new InvalidDataException($"Haxe data: {type.Name} has no public constructor ({path}).");
        ParameterInfo[] parameters = ctor.GetParameters();
        object?[] args = new object?[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            PropertyInfo? property = PropertyFor(type, parameters[i].Name!);
            string key = KeyOf(property, parameters[i].Name!);
            args[i] = fields.TryGetValue(key, out object? value)
                ? Bind(value, parameters[i].ParameterType, $"{path}.{key}")
                : parameters[i].HasDefaultValue ? parameters[i].DefaultValue : Bind(null, parameters[i].ParameterType, path);
        }

        object result = ctor.Invoke(args);
        foreach (PropertyInfo p in type.GetProperties().Where(p => p.CanWrite && p.GetIndexParameters().Length == 0
            && !parameters.Any(a => string.Equals(a.Name, p.Name, StringComparison.OrdinalIgnoreCase))))
        {
            string key = KeyOf(p, p.Name);
            if (fields.TryGetValue(key, out object? value))
            {
                p.SetValue(result, Bind(value, p.PropertyType, $"{path}.{key}"));
            }
        }

        return result;
    }

    private static PropertyInfo? PropertyFor(Type type, string name) =>
        type.GetProperties().FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    private static string KeyOf(PropertyInfo? property, string name) =>
        property?.GetCustomAttribute<HaxeNameAttribute>()?.Name ?? char.ToLowerInvariant(name[0]) + name[1..];

    private static InvalidDataException Mismatch(string path, Type expected, object found) =>
        new($"Haxe data: {path} is {found.GetType().Name}, expected {expected.Name}");
}