using Wortoles.Domain.Chests;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>Item objects as the save writes them.</summary>
internal static class ItemRecords
{
    /// <summary>
    /// Bytes written for each field a gear class can have (the game changed its layout over time, so a save may hold any
    /// subset in its own order). A class with a field not listed here is refused.
    /// </summary>
    private static readonly Dictionary<string, Func<(string Kind, int Quality, int Level), byte[]>> FieldWriters = new()
    {
        ["persist"] = _ => [1],                                     // None
        ["kind"] = it => EditPlan.WStr(it.Kind),
        ["flags"] = _ => EditPlan.WInt(0),
        ["quality"] = it => EditPlan.WInt(it.Quality),
        ["level"] = it => EditPlan.WInt(it.Level),
        ["colorIndex"] = _ => EditPlan.WInt(-1),
        ["pattern"] = _ => [0],                                     // null
        ["oils"] = _ => [1],                                        // []
        ["appliedOil"] = _ => [0],                                  // null
        ["secondaryOil"] = _ => [0],                                // null
        ["damages"] = _ => EditPlan.WInt(0),
        ["slots"] = _ => [1],                                       // []
        ["color"] = _ => EditPlan.WInt(0),
        ["colorBottom"] = _ => EditPlan.WInt(-1),
        ["sealSrc"] = _ => [0],                                     // null
    };

    /// <summary>The class an item of a creatable category is written as.</summary>
    public static string ClassOf(ItemCategory category) => category switch
    {
        ItemCategory.Weapon => SaveClasses.Weapon,
        ItemCategory.Armor => SaveClasses.Armor,
        ItemCategory.Helmet => SaveClasses.Helmet,
        ItemCategory.Plain => SaveClasses.PlainItem,
        _ => throw new NotSupportedException($"The editor does not create {category} items."),
    };

    public static ItemCategory CategoryOf(string cls) => cls switch
    {
        SaveClasses.Weapon => ItemCategory.Weapon,
        SaveClasses.Armor => ItemCategory.Armor,
        SaveClasses.Helmet => ItemCategory.Helmet,
        SaveClasses.Quality => ItemCategory.Quality,
        SaveClasses.Consumable => ItemCategory.Consumable,
        SaveClasses.PlainItem => ItemCategory.Plain,
        _ => ItemCategory.Other,
    };

    /// <summary>Why this save cannot be given a new object of <paramref name="cls"/>; null when it can.</summary>
    public static string? Refusal(HxbitHeader header, string cls)
    {
        ClassSchema? schema = header.Classes.FirstOrDefault(c => c.Name == cls);
        return schema is null ? $"This save has never stored a {cls}; the class cannot be added to it."
            : !schema.Names.All(n => n is not null && FieldWriters.ContainsKey(n)) ? $"The layout of {cls} differs from what this editor writes (game updated?)."
            : null;
    }

    /// <summary>One inventory cell holding a new item: presence, check, count, uid, class key, then each field of the save's own layout of that class.</summary>
    public static byte[] Cell(SaveContext save, string cls, int uid, string kind, int count, int quality, int level) =>
        [2, .. EditPlan.WInt(save.CheckOfNew(count)), .. EditPlan.WInt(count), .. Object(save, cls, uid, kind, quality, level)];

    /// <summary>A new object written in place: uid, class key, then each field of the save's own layout of that class.</summary>
    public static byte[] Object(SaveContext save, string cls, int uid, string kind, int quality = 0, int level = 0)
    {
        ClassSchema schema = save.Graph.Walk.Header.Classes.First(c => c.Name == cls);
        return
        [
            .. EditPlan.WInt(uid),
            .. BitConverter.GetBytes((ushort)HxbitHeader.ClassHash(cls)).Reverse(), // class key, big endian
            .. schema.Names.SelectMany(n => FieldWriters[n!]((kind, quality, level))),
        ];
    }

    /// <summary>Adds kinds to an inventory's list of kinds ever owned, when the save keeps one.</summary>
    public static void AddOwnedKinds(SaveContext save, EditPlan plan, ObjectRecord inventory, IEnumerable<string> kinds)
    {
        if (inventory.Field("ownedItemKindLifeTime") is not { } life)
        {
            return;
        }

        List<object?> owned = life.Value as List<object?> ?? [];
        byte[][] fresh = [.. kinds.Distinct().Where(k => !owned.Contains(k)).Select(EditPlan.WStr)];
        if (fresh.Length == 0)
        {
            return;
        }

        if (life.Value is null)
        {
            plan.Set(life, EditPlan.WList(fresh));
            return;
        }

        plan.Add(new Splice(life.Start, save.VarintLength(life.Start), EditPlan.WInt(owned.Count + fresh.Length + 1)));
        plan.Add(new Splice(life.End, 0, [.. fresh.SelectMany(f => f)]));
    }
}