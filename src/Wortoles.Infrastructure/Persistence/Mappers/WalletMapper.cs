using Wortoles.Domain;
using Wortoles.Domain.Wallet;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>The wallet: the contiguous run of resource-kind cells that has Gold and at least 3 distinct kinds.</summary>
internal sealed class WalletMapper : ISaveMapper
{
    public void Read(SaveContext save, Campaign campaign)
    {
        List<(string Kind, StackCell Cell)> wallet = Find(save);
        foreach ((string kind, StackCell cell) in wallet)
        {
            campaign.Wallet.Load(kind, (int)cell.Count.Value!);
        }

        campaign.Wallet.CanAdd = Inventory(save, wallet) is not null && ItemRecords.Refusal(save.Graph.Walk.Header, SaveClasses.PlainItem) is null;
    }

    public ObjectDelta Write(SaveContext save, Campaign campaign, EditPlan plan)
    {
        List<(string Kind, StackCell Cell)> wallet = Find(save);
        IReadOnlyList<Resource> resources = campaign.Wallet.Resources;
        if (resources.Count < wallet.Count)
        {
            throw new InvalidDataException("Verify: the wallet holds counters that were not asked for.");
        }

        // The saved cells are the first resources, in order; the rest are appended.
        for (int i = 0; i < wallet.Count; i++)
        {
            (string kind, StackCell cell) = wallet[i];
            Resource resource = resources[i];
            if (kind != resource.Kind)
            {
                throw new InvalidDataException($"Verify: the wallet holds {kind} where {resource.Kind} was expected.");
            }

            bool stale = resource.IsNew && (int)cell.Chk.Value! != save.CheckOfNew(resource.Count);
            if ((int)cell.Count.Value! != resource.Count || stale)
            {
                plan.SetInt(cell.Chk, save.Check(resource.Count));
                plan.SetInt(cell.Count, resource.Count);
            }
        }

        if (resources.Count == wallet.Count)
        {
            return ObjectDelta.Empty;
        }

        ObjectRecord inventory = Inventory(save, wallet)!;
        FieldSpan content = inventory.Field("content")!;
        List<Resource> added = [.. resources.Skip(wallet.Count)];
        plan.Add(new Splice(content.Start, save.VarintLength(content.Start), EditPlan.WInt(((List<object?>)content.Value!).Count + added.Count + 1)));
        plan.Add(new Splice(content.End, 0, [.. added.SelectMany(r => ItemRecords.Cell(save, SaveClasses.PlainItem, campaign.Wallet.UidOf(r), r.Kind, r.Count, 0, 0))]));
        ItemRecords.AddOwnedKinds(save, plan, inventory, added.Select(r => r.Kind));
        return new ObjectDelta([], [.. added.Select(r => (campaign.Wallet.UidOf(r), SaveClasses.PlainItem))]);
    }

    private static List<(string Kind, StackCell Cell)> Find(SaveContext save)
    {
        List<List<(string Kind, StackCell Cell)>> groups = [];
        foreach (StackCell cell in save.Graph.Walk.Stacks)
        {
            if (!save.Graph.Contains(cell.ItemUid) || save.Graph[cell.ItemUid].Get<string>("kind") is not { } kind || !WalletRules.Kinds.Contains(kind))
            {
                continue;
            }

            if (groups.Count > 0 && cell.Count.Start - groups[^1][^1].Cell.Count.End <= 600)
            {
                groups[^1].Add((kind, cell));
            }
            else
            {
                groups.Add([(kind, cell)]);
            }
        }

        return groups.FirstOrDefault(g => g.Select(c => c.Kind).Distinct().Count() >= 3 && g.Any(c => c.Kind == "Gold")) ?? [];
    }

    /// <summary>The smallest inventory that holds the wallet's first cell.</summary>
    private static ObjectRecord? Inventory(SaveContext save, List<(string Kind, StackCell Cell)> wallet) => wallet.Count == 0 ? null : save.Graph.OfClass(SaveClasses.Inventory)
        .Where(o => o.Field("content") is not null && o.Begin <= wallet[0].Cell.Chk.Start && wallet[0].Cell.Chk.Start < o.End)
        .MinBy(o => o.End - o.Begin);
}