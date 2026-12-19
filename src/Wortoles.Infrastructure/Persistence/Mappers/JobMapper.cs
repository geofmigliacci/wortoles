using Wortoles.Domain;
using Wortoles.Domain.Units;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>
/// Professions: a unit's <c>jobsLevel</c> maps each profession it practised to its level, and <c>job</c> points at the trait of the current one.
/// That trait is written with the other traits (<see cref="UnitMapper"/>), before <c>job</c> in the unit, so <c>job</c> only holds its uid.
/// </summary>
internal sealed class JobMapper : ISaveMapper
{
    public void Read(SaveContext save, Campaign campaign)
    {
        foreach (Unit unit in campaign.Units)
        {
            ObjectRecord o = save.Graph[unit.Uid];
            unit.LoadJobs(o.Field("job") is { } job ? JobUid(job) : null, o.Field("jobsLevel") is null ? null : Levels(o));
        }
    }

    public ObjectDelta Write(SaveContext save, Campaign campaign, EditPlan plan)
    {
        foreach (Unit unit in campaign.Units.Where(u => save.Graph.Contains(u.Uid))) // a new unit is written whole
        {
            ObjectRecord o = save.Graph[unit.Uid];
            if (unit.CanHaveJobs && !Levels(o).SequenceEqual(unit.Jobs.Select(j => (j.Kind, j.Level))))
            {
                plan.Set(o.Field("jobsLevel")!, LevelBytes(unit));
            }

            if (o.Field("job") is { } job && JobUid(job) != unit.Job?.Uid)
            {
                plan.Set(job, unit.Job is null ? [0] : EditPlan.WInt(unit.Job.Uid));
            }
        }

        return ObjectDelta.Empty;
    }

    internal static byte[] LevelBytes(Unit unit) => EditPlan.WList([.. unit.Jobs.Select(j => (byte[])[.. EditPlan.WStr(j.Kind), .. EditPlan.WInt(j.Level)])]);

    private static int? JobUid(FieldSpan job) => job.Value is Ref r ? r.Uid : null;

    private static List<(string Kind, int Level)> Levels(ObjectRecord unit) =>
        [.. (unit.Get<List<MapEntry>>("jobsLevel") ?? []).Where(e => e is { Key: string, Value: int }).Select(e => ((string)e.Key!, (int)e.Value!))];
}