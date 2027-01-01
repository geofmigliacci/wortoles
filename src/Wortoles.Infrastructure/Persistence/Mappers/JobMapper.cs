using Wortoles.Domain;
using Wortoles.Domain.Units;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>
/// Professions: a unit's <c>jobsLevel</c> maps each profession it practised to its level, and <c>job</c> points at the trait of the current one.
/// That trait is written with the other traits (<see cref="UnitMapper"/>), before <c>job</c> in the unit, so <c>job</c> only holds its uid.
/// Some saves have a unit whose current profession is not among its traits: <c>job</c> then holds the whole trait, and stays as it is until
/// another profession is given.
/// </summary>
internal sealed class JobMapper : ISaveMapper
{
    public void Read(SaveContext save, Campaign campaign)
    {
        foreach (Unit unit in campaign.Units)
        {
            ObjectRecord o = save.Graph[unit.Uid];
            unit.Traits.LoadJobs(o.Field("job") is { } job ? JobUid(job) : null, o.Field("jobsLevel") is null ? null : Levels(o));
        }
    }

    public ObjectDelta Write(SaveContext save, Campaign campaign, EditPlan plan)
    {
        List<ByteRange> gone = [];
        foreach (Unit unit in campaign.Units.Where(u => save.Graph.Contains(u.Uid))) // a new unit is written whole
        {
            ObjectRecord o = save.Graph[unit.Uid];
            if (unit.Traits.CanHaveJobs && !Levels(o).SequenceEqual(unit.Traits.Jobs.Select(j => (j.Kind, j.Level))))
            {
                plan.Set(o.Field("jobsLevel")!, LevelBytes(unit));
            }

            if (o.Field("job") is { } job && JobUid(job) != unit.Traits.Job?.Uid)
            {
                ObjectRecord? old = save.Graph.Follow(job.Value);
                if (unit.Traits.Job is null && old is not null && save.Graph.FollowAll(o, "traits").All(t => t.Uid != old.Uid))
                {
                    continue; // not one of its traits, so nobody took it away
                }

                if (old is not null && job.Range.Contains(old.Range))
                {
                    if (save.Graph.WouldDangle([old.Range]))
                    {
                        throw new NotSupportedException("The rest of the save uses this fighter's current profession, so it cannot be changed.");
                    }

                    gone.Add(old.Range);
                }

                plan.Set(job, unit.Traits.Job is null ? [0] : EditPlan.WInt(unit.Traits.Job.Uid));
            }
        }

        return new ObjectDelta(gone, []);
    }

    internal static byte[] LevelBytes(Unit unit) => EditPlan.WList([.. unit.Traits.Jobs.Select(j => (byte[])[.. EditPlan.WStr(j.Kind), .. EditPlan.WInt(j.Level)])]);

    private static int? JobUid(FieldSpan job) => job.Value is Ref r ? r.Uid : null;

    private static List<(string Kind, int Level)> Levels(ObjectRecord unit) =>
        [.. (unit.Get<List<MapEntry>>("jobsLevel") ?? []).Where(e => e is { Key: string, Value: int }).Select(e => ((string)e.Key!, (int)e.Value!))];
}