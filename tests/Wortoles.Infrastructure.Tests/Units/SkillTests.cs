using Wortoles.Domain.Units;
using Wortoles.Infrastructure.Persistence;

namespace Wortoles.Infrastructure.Tests.Units;

public class SkillTests
{
    [Fact]
    public void SetSkills_WritesSkillsClassAndUsedUpgrades_CanEmptyTheList_AndRefusesBadInput()
    {
        SaveDocument d = Open();
        Unit unit = Astingry(d);
        Dictionary<int, int> others = d.Campaign.Units.Where(u => u.Uid != unit.Uid).ToDictionary(u => u.Uid, u => u.UsedUpgrades);
        unit.Invoking(u => u.SetSkills(["Taunt", "Taunt"])).Should().Throw<ArgumentException>();
        unit.Invoking(u => u.SetSkills([.. u.LearntSkills], null, -1)).Should().Throw<ArgumentOutOfRangeException>();

        unit.SetSkills(["Taunt", "Wrath", "Cruelty", "ClassSpecialization"], "Smasher", 5);
        SaveDocument again = Fixtures.RoundTrip(d);

        Unit after = Astingry(again);
        after.LearntSkills.Should().Equal("Taunt", "Wrath", "Cruelty", "ClassSpecialization");
        (after.Kind, after.UsedUpgrades).Should().Be(("Smasher", 5));
        again.Campaign.Units.Where(u => u.Uid != unit.Uid).ToDictionary(u => u.Uid, u => u.UsedUpgrades).Should().BeEquivalentTo(others);

        after.SetSkills([]);
        Astingry(Fixtures.RoundTrip(again)).LearntSkills.Should().BeEmpty();
    }

    [Fact]
    public void Tree_PickingAndUndoing_LeavesTheSaveAsItWas()
    {
        SaveDocument d = Open();
        Unit unit = Astingry(d);
        SkillTree tree = unit.Skills!;

        tree.Toggle("Cruelty");
        unit.LearntSkills.Should().Contain("Cruelty").And.NotContain("ArmorBreaker", "one pick per level");
        tree.UsedUpgrades.Should().Be(3);

        tree.Toggle("ArmorBreaker");
        d.HasChanges.Should().BeFalse();
    }

    [Fact]
    public void SetSkillLevels_RoundTrips_CanClear_AndRefusesBadLevels()
    {
        SaveDocument d = Open();
        Unit unit = Astingry(d);
        Dictionary<int, int> others = d.Campaign.Units.Where(u => u.Uid != unit.Uid).ToDictionary(u => u.Uid, u => u.SkillLevels.Count);
        unit.Invoking(u => u.SetSkillLevels(new Dictionary<string, int> { ["Taunt"] = 1 })).Should().Throw<ArgumentException>();
        unit.Invoking(u => u.SetSkillLevels(new Dictionary<string, int> { [" "] = 2 })).Should().Throw<ArgumentException>();

        unit.SetSkillLevels(new Dictionary<string, int> { ["Taunt"] = 2, ["Wrath"] = 2 });
        SaveDocument again = Fixtures.RoundTrip(d);

        Astingry(again).SkillLevels.Should().BeEquivalentTo(new Dictionary<string, int> { ["Taunt"] = 2, ["Wrath"] = 2 });
        Astingry(again).LearntSkills.Should().Equal("Taunt", "BraveDuel", "ArmorBreaker");
        again.Campaign.Units.Where(u => u.Uid != unit.Uid).Should().OnlyContain(u => u.SkillLevels.Count == others[u.Uid]);

        Astingry(again).SetSkillLevels(new Dictionary<string, int>());
        Astingry(Fixtures.RoundTrip(again)).SkillLevels.Should().BeEmpty();
    }

    private static SaveDocument Open() => Fixtures.Open(Fixtures.ThreePlayers);

    private static Unit Astingry(SaveDocument d) => d.Campaign.Units.First(u => u.Name == "Astingry");
}