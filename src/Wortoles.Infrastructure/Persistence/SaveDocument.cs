using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Format.Container;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.Persistence.Mappers;

namespace Wortoles.Infrastructure.Persistence;

/// <summary>A loaded save and the <see cref="Campaign"/> read from it. Edit the campaign, then <see cref="Build"/> the edited save.</summary>
public sealed class SaveDocument
{
    /// <summary>In reading order: the players come first, as the chests, Ways and Compendiums hang off them.</summary>
    private static readonly ISaveMapper[] Mappers =
        [new PlayerMapper(), new UnitMapper(), new JobMapper(), new CavalierMapper(), new ChestMapper(), new WaysMapper(), new CompendiumMapper(), new WalletMapper()];

    private readonly IObjectWalker walker;
    private readonly SaveContext save;

    public SaveDocument(SaveFile file, IObjectWalker walker, GameCatalog catalog)
    {
        File = file;
        Catalog = catalog;
        this.walker = walker;
        save = new SaveContext(file.Body, walker);
        Campaign = new Campaign(catalog, Math.Max(save.Graph.Walk.Objects.Max(o => o.Uid) + 1, 128));
        foreach (ISaveMapper mapper in Mappers)
        {
            mapper.Read(save, Campaign);
        }
    }

    public SaveFile File { get; }

    /// <summary>The game's definitions the campaign was built from.</summary>
    public GameCatalog Catalog { get; }

    public Campaign Campaign { get; }

    /// <summary>Whether the campaign differs from the save.</summary>
    public bool HasChanges
    {
        get
        {
            try
            {
                return Plan(save).Plan.Edits.Count > 0 || UnitRecords.Leaving(save, Campaign).Count > 0;
            }
            catch (Exception e) when (e is NotSupportedException or InvalidDataException)
            {
                return true; // it cannot be written, and Build says why
            }
        }
    }

    /// <summary>The save with the campaign written into it, checked: it walks with the expected objects and holds what was asked.</summary>
    public SaveFile Build()
    {
        (EditPlan plan, List<ObjectDelta> deltas) = Plan(save);
        byte[] body = plan.Apply(File.Body);
        SaveContext written = new(body, walker);
        ObjectCheck.Verify(save.Graph.Walk, written.Graph.Walk, plan, deltas);
        if (UnitRecords.Leaving(written, Campaign) is { Count: > 0 } leaving) // after the other edits: it can move any object
        {
            EditPlan cuts = UnitRecords.Remove(written, leaving);
            SaveContext full = written;
            body = Relinker.Apply(body, full.Graph.Walk, cuts);
            written = new SaveContext(body, walker);
            ObjectCheck.VerifyCut(full.Graph.Walk, written.Graph.Walk, cuts);
        }

        if (Plan(written).Plan.Edits.Count > 0 || UnitRecords.Leaving(written, Campaign).Count > 0)
        {
            throw new InvalidDataException("Verify: the written save does not read back as edited.");
        }

        return new SaveFile { Header = File.Header, Body = body, Tail = File.Tail, ZlibTail = File.ZlibTail, Compressed = File.Compressed, SignatureOk = true };
    }

    private (EditPlan Plan, List<ObjectDelta> Deltas) Plan(SaveContext target)
    {
        EditPlan plan = new();
        List<ObjectDelta> deltas = [.. Mappers.Select(m => m.Write(target, Campaign, plan))];
        return (plan, deltas);
    }
}