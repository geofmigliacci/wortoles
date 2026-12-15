using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>A rider's Cavalier skills (<c>unlockedSkills</c>, <c>activeSkills</c> of its class progress) and the objective that unlocks the next one.</summary>
internal sealed class CavalierMapper : ISaveMapper
{
    public void Read(SaveContext save, Campaign campaign)
    {
        SaveGraph graph = save.Graph;
        foreach (Unit unit in campaign.Units)
        {
            if (ProgressOf(graph, graph[unit.Uid]) is not { } p)
            {
                continue;
            }

            ObjectRecord? goal = graph.Follow(p, "currentGoal");
            Goal? objective = graph.Follow(goal, "def")?.Get<string>("kind") is { } kind
                ? new Goal(kind, [.. graph.FollowAll(goal!, "validateTrackers").Select(t => Condition(graph, graph.Follow(t, "desc")))])
                : null;
            unit.Cavalier = new Cavalier(campaign.Catalog, p.Strings("unlockedSkills"), p.Strings("activeSkills"), p.Get<string>("selectedSkill"), objective,
                canEdit: p.Field("unlockedSkills") is not null && p.Field("activeSkills") is not null);
        }
    }

    public ObjectDelta Write(SaveContext save, Campaign campaign, EditPlan plan)
    {
        SaveGraph graph = save.Graph;
        foreach (Unit unit in campaign.Units.Where(u => u.Cavalier is not null))
        {
            Cavalier rider = unit.Cavalier!;
            ObjectRecord progress = ProgressOf(graph, graph[unit.Uid]) ?? throw new InvalidDataException($"Verify: unit {unit.Uid} lost its Cavalier progress.");
            WriteStrings(plan, progress, "unlockedSkills", rider.Unlocked);
            WriteStrings(plan, progress, "activeSkills", rider.Active);
            WriteObjective(graph, plan, progress, rider.Objective);
        }

        return ObjectDelta.Empty;
    }

    private static void WriteStrings(EditPlan plan, ObjectRecord progress, string name, IReadOnlyList<string> values)
    {
        if (progress.Field(name) is { } field && !progress.Strings(name).SequenceEqual(values))
        {
            plan.Set(field, EditPlan.WStrings(values));
        }
    }

    /// <summary>Makes the saved objective the wanted one: its id, the numbers to reach and, for a new objective, the progress back to 0.</summary>
    private static void WriteObjective(SaveGraph graph, EditPlan plan, ObjectRecord progress, Goal? objective)
    {
        ObjectRecord? goal = graph.Follow(progress, "currentGoal");
        if (objective is null || graph.Follow(goal, "def")?.Field("kind") is not { } kind)
        {
            return;
        }

        List<ObjectRecord> trackers = graph.FollowAll(goal!, "validateTrackers");
        bool changed = kind.Value as string != objective.Id;
        if (changed)
        {
            plan.Set(kind, EditPlan.WStr(objective.Id));
        }

        for (int i = 0; i < Math.Min(trackers.Count, objective.Conds.Count); i++)
        {
            Match(graph, plan, graph.Follow(trackers[i], "desc"), objective.Conds[i]);
            if (changed && trackers[i].Field("current") is { Value: float c } current && c != 0)
            {
                plan.Set(current, BitConverter.GetBytes(0f));
            }
        }
    }

    /// <summary>Walks a saved condition and the wanted one together; where the numbers differ the saved one is rewritten.</summary>
    private static void Match(SaveGraph graph, EditPlan plan, ObjectRecord? node, GoalCond wanted)
    {
        if (node is null)
        {
            return;
        }

        if (node.Get<string>("kind") != wanted.Kind)
        {
            throw new NotSupportedException($"A saved condition is not {wanted.Kind}.");
        }

        if (node.Field("val") is { } val)
        {
            float? saved = val.Value as float?;
            if (wanted.Val is { } v ? saved is not { } s || Math.Abs(s - v) > 1e-6 : saved is not null)
            {
                plan.Set(val, wanted.Val is { } number ? [1, .. BitConverter.GetBytes((float)number)] : [0]);
            }
        }

        List<ObjectRecord> subs = graph.FollowAll(node, "subCond");
        for (int i = 0; i < Math.Min(subs.Count, wanted.Sub.Count); i++)
        {
            Match(graph, plan, subs[i], wanted.Sub[i]);
        }
    }

    /// <summary>A saved condition; a missing one reads as an unknown kind, so no upgrade fits it.</summary>
    private static GoalCond Condition(SaveGraph graph, ObjectRecord? node) => node is null
        ? new GoalCond(string.Empty, null, [])
        : new GoalCond(node.Get<string>("kind") ?? string.Empty, node.Field("val")?.Value is float v ? v : null,
            [.. graph.FollowAll(node, "subCond").Select(s => Condition(graph, s))]);

    /// <summary>The rider's <c>ClassProgressGoals</c>: <c>UnitClassesData.horseman</c> -> <c>_progress</c>. Null for a unit that is not a rider.</summary>
    private static ObjectRecord? ProgressOf(SaveGraph graph, ObjectRecord unit) =>
        UnitMapper.ClassData(graph, unit).Select(d => graph.Follow(graph.Follow(d, "horseman"), "_progress")).FirstOrDefault(p => p is not null);
}