using System.Collections.Concurrent;

using Wortoles.Domain;
using Wortoles.Domain.Chests;
using Wortoles.Domain.Compendium;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Players;
using Wortoles.Domain.Units;
using Wortoles.Domain.Wallet;
using Wortoles.Domain.Ways;
using Wortoles.Format.Container;
using Wortoles.Infrastructure.Persistence;

using static Wortoles.Infrastructure.Tests.Chests.ChestSupport;

namespace Wortoles.Infrastructure.Tests.Persistence;

/// <summary>
/// Makes one representative edit of each kind the model offers, one at a time on a fresh copy, and builds the result. The unit, player
/// or item is picked from whatever the save holds, so a new save only has to be added to <see cref="Fixtures.All"/>. It does not try every
/// object: a bug that shows on one particular unit or item needs a test of its own.
/// An edit may be refused with <see cref="NotSupportedException"/>: that is the model saying it cannot do it, and why.
/// </summary>
public class SaveHealthTests
{
    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void Wallet_AResource_CanBeChangedOrAdded(string fixture) => Check(fixture, c =>
    {
        List<Edit> edits = [.. c.Wallet.Resources.Take(1).Select(r => new Edit($"set {r.Kind}", x => x.Wallet.Find(r.Kind)!.Count++))];
        if (c.Wallet.CanAdd)
        {
            edits.AddRange(WalletRules.Kinds.Except(c.Wallet.Resources.Select(r => r.Kind)).Take(1)
                .Select(kind => new Edit($"add {kind}", x => x.Wallet.Add(kind, 3))));
        }

        return edits;
    });

    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void Fighter_Values_CanBeChanged(string fixture) => Check(fixture, c =>
    {
        Unit u = Fighter(c, f => f.LearntSkills.Count);
        return
        [
            new($"{Who(u)}: level", x => U(x, u).Level = Math.Min(u.Level + 1, Unit.MaxLevel)),
            new($"{Who(u)}: aptitude points", x => U(x, u).AptitudePoints++),
            new($"{Who(u)}: wage", x => U(x, u).Salary += 5),
            new($"{Who(u)}: xp", x => U(x, u).Xp++),
            new($"{Who(u)}: attributes", x => U(x, u).SetUpgrades([.. u.Upgrades, new UnitUpgrade("Dexterity", false, 1)])),
        ];
    });

    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void Fighter_Jobs_CanBeChanged(string fixture) => Check(fixture, c =>
    {
        Unit u = Fighter(c, f => f.Traits.Jobs.Count);
        Unit jobless = Fighter(c, f => f.Traits.CanHaveJobs && f.Traits.Job is null && f.Skills is not null ? 1 : 0);
        List<Edit> give = jobless.Traits.Job is null && jobless.Traits.CanHaveJobs ? [new($"{Who(jobless)}: give a job", x => U(x, jobless).Traits.SetJob("Blacksmith"))] : [];
        return u.Traits.Jobs.Count == 0 ? give :
        [
            .. give,
            new($"{Who(u)}: job levels", x =>
            {
                foreach (UnitJob j in U(x, u).Traits.Jobs)
                {
                    j.Level = UnitJob.MaxLevel;
                }
            }),
            new($"{Who(u)}: job xp", x => U(x, u).Traits.Job!.Xp++),
            new($"{Who(u)}: change job", x => U(x, u).Traits.SetJob(u.Traits.Jobs.FirstOrDefault(j => !j.IsCurrent)?.Kind ?? "Blacksmith")),
        ];
    });

    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void Fighter_Traits_CanBeRemovedChangedOrAdded(string fixture) => Check(fixture, c =>
    {
        // A pinned trait cannot be removed, so a fighter without one is preferred.
        Unit u = Fighter(c, f => f.Traits.Any(t => t.IsPinned) ? 0 : f.Traits.Count);
        List<Edit> edits = [.. u.Traits.Where(t => !t.IsPinned).Take(1)
            .Select(t => new Edit($"{Who(u)}: remove trait {t.Kind}", x => U(x, u).Traits.Remove(U(x, u).Traits.Single(o => o.Uid == t.Uid))))];
        edits.Add(new($"{Who(u)}: remove every trait", x =>
        {
            foreach (UnitTrait t in U(x, u).Traits.ToList())
            {
                U(x, u).Traits.Remove(t);
            }
        }));
        edits.Add(new($"{Who(u)}: change trait xp", x =>
        {
            foreach (UnitTrait t in U(x, u).Traits)
            {
                t.Xp++;
            }
        }));
        Unit taker = Fighter(c, f => f.Traits.WhyNotAdd(TestGame.Data.FindTrait("Strong")!) is null ? 1 : 0);
        edits.Add(new($"{Who(taker)}: add a trait", x => U(x, taker).Traits.Add("Strong")));
        return edits;
    });

    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void Fighter_Skills_CanBeChanged(string fixture) => Check(fixture, c =>
    {
        Unit u = Fighter(c, f => f.LearntSkills.Count);
        List<Edit> edits = [.. u.LearntSkills.Take(1).Select(s => new Edit($"{Who(u)}: forget {s}", x => U(x, u).SetSkills([.. u.LearntSkills.Where(o => o != s)])))];
        edits.Add(new($"{Who(u)}: learn a skill", x => U(x, u).SetSkills([.. u.LearntSkills, "FirstAid2"], null, u.UsedUpgrades + 1)));
        edits.Add(new($"{Who(u)}: improve every skill", x => U(x, u).SetSkillLevels(u.LearntSkills.ToDictionary(s => s, _ => 2))));
        if (c.Units.FirstOrDefault(f => f.InParty && f.Cavalier is not null) is { } mounted)
        {
            edits.Add(new($"{Who(mounted)}: unlock a Cavalier skill", x => U(x, mounted).Cavalier!.Unlock("PreciseMomentum")));
            edits.Add(new($"{Who(mounted)}: unlock a Cavalier skill without its objective", x => U(x, mounted).Cavalier!.SetUnlocked(
                [.. mounted.Cavalier!.Unlocked.Append("PreciseMomentum").Distinct().Select(s => new CavalierSkill(s))])));
        }

        return edits;
    });

    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void Party_MembersAndLooks_CanBeChanged(string fixture) => Check(fixture, c =>
    [
        new("add a fighter", x => x.AddFighter(TestGame.Data.FindClass("Wolf")!, "Wolf", false)),
        .. c.Units.Where(u => u.InParty).Take(1).Select(u => new Edit($"{Who(u)}: leave", x => x.RemoveFighter(U(x, u)))),
        .. c.Units.Where(u => u.InParty && u.Look is not null).Take(1).Select(u => new Edit($"{Who(u)}: another look", x => U(x, u).Look = u.Look!.WithWoman(!u.Look.Woman))),
        .. c.Units.Where(u => u.InParty && u.HorseLook is not null).Take(1).Select(u => new Edit($"{Who(u)}: another coat", x => U(x, u).HorseLook = u.HorseLook! with { Coat = u.HorseLook.Coat == 1 ? 2 : 1 })),
    ]);

    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void Ways_AndCompendium_CanBeChanged(string fixture) => Check(fixture, c =>
    {
        List<Edit> edits = [];
        if (c.Players.Where(p => p.Ways.Count > 0).MaxBy(p => p.Learnt.Count) is { } walker)
        {
            edits.AddRange(walker.Ways.Where(w => w.Level < WayRules.MaxLevel).Take(1).Select(w => new Edit($"way {w.Id}", x =>
            {
                PlayerWay way = P(x, walker).Ways.Single(o => o.Id == w.Id);
                way.Level++;
                way.Xp = 0;
            })));
            edits.Add(new("advance every challenge", x =>
            {
                foreach (PlayerChallenge challenge in Challenges(P(x, walker)))
                {
                    challenge.Advance(Math.Max(0, challenge.Current + 1)); // the game can leave a counter below 0
                }
            }));
            edits.Add(new("forget the last knowledge", x => P(x, walker).SetLearnt([.. walker.Learnt.SkipLast(1)])));
            edits.Add(new("learn a knowledge", x => P(x, walker).SetLearnt([.. walker.Learnt, "HealthCheck"])));
        }

        if (c.Players.Where(p => p.Compendium is not null).MaxBy(p => p.Compendium!.Status.Count) is { } reader)
        {
            edits.Add(new("learn every listed recipe", x => Recipes(P(x, reader).Compendium!, RecipeState.Learned)));
            edits.Add(new("forget every listed recipe", x => Recipes(P(x, reader).Compendium!, RecipeState.Unknown)));
            edits.Add(new("learn a new recipe", x => P(x, reader).Compendium!.SetState("HealthCheck", RecipeState.Learned)));
            edits.AddRange((reader.Compendium!.UnlockedTools ?? []).Take(1).Select(t => new Edit($"close {t}", x => P(x, reader).Compendium!.SetToolUnlocked(t, false))));
            if (reader.Compendium.UnlockedTools is not null)
            {
                edits.Add(new("open a new tab", x => P(x, reader).Compendium!.SetToolUnlocked("HealthCheck", true)));
            }
        }

        return edits;
    });

    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void Chest_Items_CanBeChangedAndMoved(string fixture) => Check(fixture, c => Owners(c).SelectMany(p => new Edit[]
    {
        new($"{p.Name}: every count", x => Each(P(x, p), _ => true, i => i.Count++)),
        new($"{p.Name}: every item's stars and level", x => Each(P(x, p), i => i.IsGear, i => i.SetGear(3, 9))),
        new($"{p.Name}: every consumable's uses", x => Each(P(x, p), i => i.IsConsumable, i => i.Usage++)),
        new($"{p.Name}: every weapon's oils", x => Each(P(x, p), i => i.IsWeapon, i => i.SetOils([]))),
        new($"{p.Name}: a reinforcement on every armor", x => Each(P(x, p), i => i.CanHaveLayers && i.Layers.Count < ChestItem.MaxLayers, i => P(x, p).Chest!.AddLayer(i, "LayerCommonArmor"))),
        new($"{p.Name}: every armor's reinforcements off", x => Each(P(x, p), i => i.CanHaveLayers, i => i.Layers.ToList().ForEach(i.RemoveLayer))),
        new($"{p.Name}: move every item", x => Each(P(x, p), _ => true, i => Move(P(x, p).Chest!, i))),
    }));

    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void HostChest_AnItemOfEachCategory_CanBeRemoved_AndNewOnesAdded(string fixture) => Check(fixture, c => Owners(c).Take(1).SelectMany(p => p.Chest!.Items
        // An item a unit has equipped is also listed elsewhere, so the chest refuses to remove it.
        .Where(i => !i.IsHeldElsewhere)
        .DistinctBy(i => i.Category)
        .Select(i => new Edit($"{p.Name}'s {i.Kind} in cell {i.Cell}: remove",
            x => P(x, p).Chest!.Remove(P(x, p).Chest!.Items.Single(o => o.ItemUid == i.ItemUid))))
        .Append(new Edit($"{p.Name}: add food", x => Add(P(x, p), Bread)))
        .Append(new Edit($"{p.Name}: add armor", x => Add(P(x, p), Armor)))));

    private static Unit Fighter(Campaign c, Func<Unit, int> most) => c.Units.Where(u => u.InParty).MaxBy(most)!;

    private static IEnumerable<Player> Owners(Campaign c) => c.Players.Where(p => p.Chest is not null);

    private static IEnumerable<PlayerChallenge> Challenges(Player p) => p.Ways.SelectMany(w => w.Challenges).Where(c => c.HasCounter);

    private static Unit U(Campaign c, Unit unit) => c.Units.Single(u => u.Uid == unit.Uid);

    private static Player P(Campaign c, Player player) => c.Players.Single(p => p.PlayerUid == player.PlayerUid);

    private static string Who(Unit u) => $"{u.Name} ({u.Kind})";

    private static void Each(Player owner, Func<ChestItem, bool> which, Action<ChestItem> edit)
    {
        foreach (ChestItem item in owner.Chest!.Items.Where(which))
        {
            edit(item);
        }
    }

    private static void Recipes(PlayerCompendium compendium, RecipeState state)
    {
        // SetMany learns in the order the prerequisites allow.
        compendium.SetMany(TestGame.Data.Recipes.Where(r => compendium.Status.ContainsKey(r.Item)), state);
    }

    private static void Add(Player owner, Item item) => owner.Chest!.Add(item, 1, 0, 1);

    /// <summary>Moves the item to the first other cell that takes it; a full chest leaves it where it is.</summary>
    private static void Move(Chest chest, ChestItem item)
    {
        for (int cell = 0; cell < chest.CellCount + chest.Width; cell++)
        {
            if (cell < chest.CellCount && chest.CellItems[cell] != 0)
            {
                continue;
            }

            try
            {
                chest.Move(item, cell);
                return;
            }
            catch (InvalidOperationException)
            {
                // Not there: try the next cell.
            }
        }
    }

    private static void Check(string fixture, Func<Campaign, IEnumerable<Edit>> edits)
    {
        SaveFile file = Fixtures.Read(fixture);
        List<Edit> all = [.. edits(Fixtures.Load(file).Campaign)];
        ConcurrentBag<string> failed = [];

        Parallel.ForEach(all, new ParallelOptions { MaxDegreeOfParallelism = 4 }, edit =>
        {
            try
            {
                SaveDocument d = Fixtures.Load(file);
                edit.Apply(d.Campaign);
                d.Build();
            }
            catch (NotSupportedException)
            {
                // Refused, with the reason: the save is left as it was.
            }
            catch (Exception e)
            {
                failed.Add($"{edit.What}: {e.GetType().Name}: {e.Message}");
            }
        });

        string.Join(Environment.NewLine, failed.Order()).Should().BeEmpty();
    }

    /// <summary>One edit, and what it is called when it fails.</summary>
    private sealed record Edit(string What, Action<Campaign> Apply);
}