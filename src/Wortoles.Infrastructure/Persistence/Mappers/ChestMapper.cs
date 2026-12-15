using Wortoles.Domain;
using Wortoles.Domain.Chests;
using Wortoles.Domain.Players;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>Each player's chest (<c>ent.Player.inventory</c>).</summary>
internal sealed class ChestMapper : ISaveMapper
{
    public void Read(SaveContext save, Campaign campaign)
    {
        Dictionary<int, ItemState> states = [];
        foreach (Player player in campaign.Players)
        {
            if (Saved.Read(save, player.PlayerUid) is not { } saved)
            {
                continue;
            }

            int maxSize = saved.Inventory.Field("maxSize")?.Value is int m ? m : -1; // older saves have no cell limit field
            Chest chest = new(campaign, saved.Width, saved.Cells.Count, maxSize);
            foreach ((int uid, (int cell, int count)) in saved.Items)
            {
                ObjectRecord o = save.Graph[uid];
                if (!states.TryGetValue(uid, out ItemState? state))
                {
                    string kind = o.Get<string>("kind")!;
                    state = states[uid] = new ItemState
                    {
                        Uid = uid,
                        Kind = kind,
                        Category = ItemRecords.CategoryOf(o.Class),
                        Item = campaign.Catalog.Find(kind),
                        Quality = o.Get<int>("quality"),
                        Level = o.Get<int>("level"),
                        Usage = o.Get<int>("usage"),
                        Oils = Oils(o),
                        Layers = o.Field("slots") is null ? null : [.. save.Graph.FollowAll(o, "slots").Select(l => new ItemLayer(l.Uid, l.Get<string>("kind") ?? "?"))],
                    };
                }

                chest.Load(new ChestItem(state, saved.Width, cell, count, isNew: false) { IsHeldElsewhere = save.Graph.WouldDangle([o.Range]) });
            }

            foreach (ItemCategory category in Enum.GetValues<ItemCategory>().Where(ItemRules.IsGear).Append(ItemCategory.Plain))
            {
                if (ItemRecords.Refusal(save.Graph.Walk.Header, ItemRecords.ClassOf(category)) is { } refusal)
                {
                    chest.Refusals[category] = refusal;
                }
            }

            player.Chest = chest;
        }
    }

    public ObjectDelta Write(SaveContext save, Campaign campaign, EditPlan plan)
    {
        List<ByteRange> gone = [];
        List<(int Uid, string Class)> added = [];
        HashSet<int> layered = []; // coop chests can hold the same armor: its slots are written once
        foreach (Player player in campaign.Players.Where(p => p.Chest is not null))
        {
            Chest chest = player.Chest!;
            Saved saved = Saved.Read(save, player.PlayerUid) ?? throw new InvalidDataException("Verify: chest missing after edit.");
            Dictionary<int, StackCell> stacks = saved.Stacks(save);
            foreach (ChestItem item in chest.Items.Where(i => saved.Items.ContainsKey(i.ItemUid)))
            {
                WriteItem(save, plan, item, stacks[item.ItemUid]);
                if (item.CanHaveLayers && layered.Add(item.ItemUid))
                {
                    WriteLayers(save, plan, item, gone, added);
                }
            }

            List<int> removed = [.. saved.Items.Keys.Except(chest.Items.Select(i => i.ItemUid))];
            List<ChestItem> fresh = [.. chest.Items.Where(i => !saved.Items.ContainsKey(i.ItemUid))];
            foreach (int uid in removed)
            {
                int start = stacks[uid].Chk.Start - 1; // the cell's one-byte presence mask
                if (save.Body[start] != 2)
                {
                    throw new InvalidDataException($"Unexpected chest cell layout at {start}.");
                }

                gone.Add(new ByteRange(start, save.Graph[uid].End));
            }

            added.AddRange(fresh.Select(i => (i.ItemUid, ItemRecords.ClassOf(i.Category))));
            if (fresh.Count > 0 || chest.Items.Any(i => saved.Items.TryGetValue(i.ItemUid, out (int Cell, int Count) at) && at.Cell != i.Cell))
            {
                Rewrite(save, plan, chest, saved);
                ItemRecords.AddOwnedKinds(save, plan, saved.Inventory, fresh.Select(i => i.Kind));
                continue;
            }

            // Emptying a cell leaves the array as long as it was; the game already writes empty cells after tall items.
            foreach (int uid in removed)
            {
                int start = stacks[uid].Chk.Start - 1;
                plan.Replace(start, save.Graph[uid].End - start, [0]);
            }
        }

        return new ObjectDelta(gone, added);
    }

    private static List<ItemOil>? Oils(ObjectRecord item) =>
        item.Get<List<object?>>("oils") is { } oils
            ? [.. oils.OfType<Dictionary<string, object?>>().Select(m => new ItemOil(m["id"] as string ?? string.Empty, Convert.ToString(m["duration"]) ?? "Persistent"))]
            : null;

    /// <summary>The count of a saved cell and the values of its item object.</summary>
    private static void WriteItem(SaveContext save, EditPlan plan, ChestItem item, StackCell stack)
    {
        ObjectRecord o = save.Graph[item.ItemUid];
        if (o.Get<string>("kind") != item.Kind || ItemRecords.CategoryOf(o.Class) != item.Category)
        {
            throw new InvalidDataException($"Verify: item {item.ItemUid} is not the {item.Kind} that was asked for.");
        }

        if ((int)stack.Count.Value! != item.Count)
        {
            plan.SetInt(stack.Chk, save.CheckOfNew(item.Count));
            plan.SetInt(stack.Count, item.Count);
        }

        if (item.IsGear && (o.Get<int>("quality") != item.Quality || o.Get<int>("level") != item.Level))
        {
            plan.SetInt(Require(o, "quality"), item.Quality);
            plan.SetInt(Require(o, "level"), item.Level);
        }

        if (item.IsConsumable && o.Get<int>("usage") != item.Usage)
        {
            plan.SetInt(Require(o, "usage"), item.Usage);
        }

        if (item.IsWeapon && item.Oils is { } oils && !(Oils(o) ?? []).SequenceEqual(oils))
        {
            plan.Set(Require(o, "oils"), EditPlan.WList([.. oils.Select(oil => (byte[])[4, 1, .. EditPlan.WStr(oil.Id)])]));
        }
    }

    /// <summary>Rewrites an armor's slot array when its reinforcements changed: kept ones as they are, new ones as plain items.</summary>
    private static void WriteLayers(SaveContext save, EditPlan plan, ChestItem armor, List<ByteRange> gone, List<(int Uid, string Class)> added)
    {
        ObjectRecord o = save.Graph[armor.ItemUid];
        List<ObjectRecord> old = save.Graph.FollowAll(o, "slots");
        if (old.Select(l => l.Uid).SequenceEqual(armor.Layers.Select(l => l.Uid)))
        {
            return;
        }

        FieldSpan field = Require(o, "slots");
        List<ObjectRecord> dropped = [.. old.Where(l => armor.Layers.All(k => k.Uid != l.Uid))];
        if (old.Any(l => l.Begin < field.Start || l.End > field.End) || save.Graph.WouldDangle([.. dropped.Select(l => l.Range)]))
        {
            throw new NotSupportedException("A reinforcement of this armor is used elsewhere in the save; its slots cannot be edited.");
        }

        List<byte[]> items = [];
        foreach (ItemLayer layer in armor.Layers)
        {
            if (save.Graph.Contains(layer.Uid))
            {
                items.Add(save.Body[save.Graph[layer.Uid].Begin..save.Graph[layer.Uid].End]);
                continue;
            }

            added.Add((layer.Uid, SaveClasses.PlainItem));
            items.Add(ItemRecords.Object(save, SaveClasses.PlainItem, layer.Uid, layer.Kind));
        }

        gone.AddRange(dropped.Select(l => l.Range));
        plan.Set(field, EditPlan.WList(items));
    }

    private static FieldSpan Require(ObjectRecord item, string field) =>
        item.Field(field) ?? throw new NotSupportedException($"This save does not store '{field}' for this item.");

    /// <summary>Rewrites the chest's cell array, for when items were added or moved: one splice for the length and every cell.</summary>
    private static void Rewrite(SaveContext save, EditPlan plan, Chest chest, Saved saved)
    {
        // Original cells: 00 is empty, 02 is an item, whose reference comes last.
        Dictionary<int, byte[]> itemBytes = [];
        Dictionary<int, StackCell> stacks = saved.Stacks(save);
        FieldSpan content = saved.Content;
        int pos = content.Start + save.VarintLength(content.Start);
        for (int i = 0; i < saved.Cells.Count; i++)
        {
            if (save.Body[pos] == 0)
            {
                pos++;
                continue;
            }

            int uid = saved.Cells[i];
            if (save.Body[pos] != 2 || uid == 0)
            {
                throw new NotSupportedException($"Unexpected chest cell layout at {pos}.");
            }

            // The reference holds the whole item when this is its first mention, else only its uid (coop chests share items).
            int reference = stacks[uid].Count.End;
            ObjectRecord o = save.Graph[uid];
            int end = o.Begin == reference ? o.End : reference + save.VarintLength(reference);
            if (!itemBytes.TryAdd(uid, CellBytes(save, plan, pos, end)))
            {
                throw new NotSupportedException("This chest holds one item in two cells, so its cells cannot be rewritten.");
            }

            pos = end;
        }

        if (pos != content.End)
        {
            throw new InvalidDataException("The chest cells did not end where the array does.");
        }

        Dictionary<int, ChestItem> items = chest.Items.ToDictionary(i => i.ItemUid);
        plan.Set(content, EditPlan.WList([.. chest.CellItems.Select(uid =>
        {
            if (uid == 0)
            {
                return (byte[])[0];
            }

            if (itemBytes.TryGetValue(uid, out byte[]? old))
            {
                return old;
            }

            ChestItem item = items[uid];
            return ItemRecords.Cell(save, ItemRecords.ClassOf(item.Category), uid, item.Kind, item.Count, item.Quality, item.Level);
        })]));
    }

    /// <summary>The bytes of [start, end) with the edits already planned inside that range (count, stars, level) applied.</summary>
    private static byte[] CellBytes(SaveContext save, EditPlan plan, int start, int end)
    {
        using MemoryStream ms = new();
        int at = start;
        foreach (Splice e in plan.Edits.Where(e => e.Offset >= start && e.Offset + e.OldLength <= end).OrderBy(e => e.Offset))
        {
            ms.Write(save.Body, at, e.Offset - at);
            ms.Write(e.NewBytes);
            at = e.Offset + e.OldLength;
        }

        ms.Write(save.Body, at, end - at);
        return ms.ToArray();
    }

    /// <summary>A chest as a body holds it: the uid of each cell, and where each item sits with its count.</summary>
    private sealed record Saved(ObjectRecord Inventory, int Width, FieldSpan Content, List<int> Cells, Dictionary<int, (int Cell, int Count)> Items)
    {
        public static Saved? Read(SaveContext save, int playerUid)
        {
            if (!save.Graph.Contains(playerUid)
                || save.Graph.Follow(save.Graph[playerUid], "inventory") is not { } inventory
                || inventory.Get<int>("width") is not (> 0 and int width)
                || inventory.Field("content") is not { Value: List<object?> content } field)
            {
                return null;
            }

            List<int> cells = [.. Enumerable.Repeat(0, content.Count)];
            Dictionary<int, (int, int)> items = [];
            for (int i = 0; i < content.Count; i++)
            {
                if (content[i] is Dictionary<string, object?> cell && save.Graph.Follow(cell["k"]) is { } item && item.Get<string>("kind") is not null)
                {
                    cells[i] = item.Uid;
                    _ = items.TryAdd(item.Uid, (i, cell["count"] is int c ? c : 1));
                }
            }

            return new Saved(inventory, width, field, cells, items);
        }

        /// <summary>The stack written in this chest for each item.</summary>
        public Dictionary<int, StackCell> Stacks(SaveContext save)
        {
            Dictionary<int, StackCell> stacks = [];
            foreach (StackCell stack in save.StacksIn(Content))
            {
                _ = stacks.TryAdd(stack.ItemUid, stack);
            }

            return stacks;
        }
    }
}