using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.GameData;

namespace Wortoles.Infrastructure.Tests.Persistence;

public class SaveIdsTests
{
    /// <summary>A save from a newer game build can hold ids the committed data.cdb lacks: refresh it with the extractor tool.</summary>
    private const string Refresh = "refresh it: dotnet run --project tools/Wortoles.Tools -- extract-game-data";

    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public async Task EverySaveOnlyUsesIdsTheGameKnows(string fixture)
    {
        GameCatalog data = await TestGame.LoadAsync();
        Campaign d = Fixtures.Open(fixture).Campaign;

        List<string> unknown = [];
        unknown.AddRange(d.Players.SelectMany(p => p.Chest?.Items ?? []).Select(i => i.Kind).Where(k => data.Find(k) is null).Select(k => $"item {k}"));
        unknown.AddRange(d.Units.Where(u => u.InParty).SelectMany(u => u.LearntSkills).Where(s => data.FindSkill(s) is null).Select(s => $"skill {s}"));
        unknown.AddRange(d.Units.Where(u => u.InParty).SelectMany(u => u.Traits).Where(t => data.FindTrait(t.Kind) is null).Select(t => $"trait {t.Kind}"));
        unknown.AddRange(d.Units.Where(u => u.InParty && u.Kind is not null).Where(u => data.FindClass(u.Kind!) is null).Select(u => $"class {u.Kind}"));

        unknown.Distinct().Should().BeEmpty(Refresh);
    }
}