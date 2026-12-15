using Wortoles.Domain;
using Wortoles.Domain.Compendium;
using Wortoles.Domain.Players;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>Each player's <c>recipeStatus</c>, <c>recipeCraftedStatus</c> and <c>unlockedTools</c>.</summary>
internal sealed class CompendiumMapper : ISaveMapper
{
    /// <summary>The save stores the enum as its index + 1 (0 is null): Unlocked 1, Learned 2.</summary>
    private const byte UnlockedCode = 1;
    private const byte LearnedCode = 2;
    private const string StatusEnum = "st.player.RecipeStatus";

    public void Read(SaveContext save, Campaign campaign)
    {
        foreach (Player player in campaign.Players.Where(p => p.ProgressUid is not null))
        {
            ObjectRecord o = save.Graph[player.ProgressUid!.Value];
            if (o.Field("recipeStatus") is null)
            {
                continue;
            }

            HashSet<string> crafted = [.. Flags(o).Where(f => f.Crafted).Select(f => f.Id)];
            player.Compendium = new PlayerCompendium(player, campaign.Catalog, Status(o), crafted,
                o.Field("unlockedTools") is null ? null : o.Strings("unlockedTools"));
        }
    }

    public ObjectDelta Write(SaveContext save, Campaign campaign, EditPlan plan)
    {
        foreach (Player player in campaign.Players.Where(p => p.Compendium is not null))
        {
            PlayerCompendium compendium = player.Compendium!;
            ObjectRecord o = save.Graph[player.ProgressUid!.Value];
            Dictionary<string, RecipeState> saved = Status(o);
            if (saved.Count != compendium.Status.Count || compendium.Status.Any(kv => saved.GetValueOrDefault(kv.Key) != kv.Value))
            {
                plan.Set(o.Field("recipeStatus")!, Encode(compendium.Status));
                if (compendium.Status.Count > 0)
                {
                    AddStatusEnumToHeader(save, plan);
                }
            }

            List<(string Id, bool Crafted)> flags = Flags(o);
            if (!compendium.Crafted.SetEquals(flags.Where(f => f.Crafted).Select(f => f.Id)))
            {
                plan.Set(o.Field("recipeCraftedStatus")!, EncodeCrafted(flags, compendium.Crafted));
            }

            if (compendium.UnlockedTools is { } tools && !o.Strings("unlockedTools").ToHashSet().SetEquals(tools))
            {
                plan.Set(o.Field("unlockedTools")!, tools.Count == 0 ? EditPlan.WInt(0) : EditPlan.WStrings(tools));
            }
        }

        return ObjectDelta.Empty;
    }

    private static Dictionary<string, RecipeState> Status(ObjectRecord player)
    {
        Dictionary<string, RecipeState> status = new(StringComparer.Ordinal);
        foreach ((object? key, object? value) in Pairs(player, "recipeStatus"))
        {
            if (key is string id)
            {
                status[id] = value as string == "Learned" ? RecipeState.Learned : RecipeState.Unlocked;
            }
        }

        return status;
    }

    private static List<MapEntry> Pairs(ObjectRecord player, string field) => player.Get<List<MapEntry>>(field) ?? [];

    private static List<(string Id, bool Crafted)> Flags(ObjectRecord player) =>
        [.. Pairs(player, "recipeCraftedStatus").Where(kv => kv.Key is string).Select(kv => ((string)kv.Key!, kv.Value is true))];

    /// <summary>The save's entries in their order (a false one stays), without those no longer crafted, then the new ones.</summary>
    private static byte[] EncodeCrafted(List<(string Id, bool Crafted)> saved, IReadOnlySet<string> crafted)
    {
        List<(string Id, bool Crafted)> flags =
        [
            .. saved.Where(f => !f.Crafted || crafted.Contains(f.Id)).Select(f => (f.Id, crafted.Contains(f.Id))),
            .. crafted.Except(saved.Select(f => f.Id)).Select(id => (id, true)),
        ];
        return flags.Count == 0 ? EditPlan.WInt(0) : EditPlan.WList([.. flags.Select(f => (byte[])[.. EditPlan.WStr(f.Id), f.Crafted ? (byte)1 : (byte)0])]);
    }

    private static byte[] Encode(IReadOnlyDictionary<string, RecipeState> status) =>
        status.Count == 0
            ? EditPlan.WInt(0)
            : EditPlan.WList([.. status.Select(kv => (byte[])[.. EditPlan.WStr(kv.Key), kv.Value == RecipeState.Learned ? LearnedCode : UnlockedCode])]);

    /// <summary>
    /// The game lists an enum in the save's header only once a value of it was written, so a save that never learned a recipe has no <c>RecipeStatus</c> there.
    /// Writing one without it makes the file unreadable, so the entry is appended exactly as the game writes it (its checksum is the same in every save seen).
    /// </summary>
    private static void AddStatusEnumToHeader(SaveContext save, EditPlan plan)
    {
        HxbitHeader h = save.Graph.Walk.Header;
        if (h.Classes.Any(c => c.Name == StatusEnum))
        {
            return;
        }

        byte[] listEntry = [.. EditPlan.WStr(StatusEnum), 0, 0, 0x29, 0x50, 0x75, 0x0C];
        byte[] schema = [1, 0, 3, .. EditPlan.WStr("Unlocked"), .. EditPlan.WStr("Learned"), 3, 0, 0]; // uid, not final, 2 constructors, no arguments
        plan.Add(new Splice(h.ListEnd, 0, listEntry));
        plan.Add(new Splice(h.LengthAt, save.VarintLength(h.LengthAt), EditPlan.WInt(h.BlockLength + schema.Length)));
        plan.Add(new Splice(h.GraphAt, 0, schema));
    }
}