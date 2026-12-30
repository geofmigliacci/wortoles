using Wortoles.Format.Container;

namespace Wortoles.Infrastructure.Tests;

/// <summary>
/// Registry of the real, anonymized saves committed under <c>tests/Fixtures</c> (save name <c>Save</c>, players <c>Player1..N</c>).
/// A missing file fails the test instead of skipping it. Add every new save to <see cref="Saves"/>.
/// </summary>
internal static partial class Fixtures
{
    /// <summary>
    /// Steam build 27230233 (Dec 2026), three players. Level, xp and class in ClassProgressXP, learned skills and specializations,
    /// Ways progress, 15 units. The players' chests hold the same item objects, so only the host chest can be rewritten.
    /// </summary>
    public const string ThreePlayers = "v1.0.build27230233_3players.dat";

    /// <summary>
    /// Steam build 27230233, one player. A Cavalier (Thibenald, a Harpooner whose specialization was picked in game, usedUpgrades 5) with
    /// CrucialPrep and StrategicStrike unlocked, some skills improved (skillLevels), and the objective HorsemanSkilltree13 for SteelBulwark
    /// in progress; four other riders not in the party, a war horse and a pony. After the objective the game writes
    /// unlockedSkills/activeSkills with the skill and the goal HorsemanSkilltree13_upgrade.
    /// </summary>
    public const string Cavalier = "v1.0.build27230233_1player.dat";

    /// <summary>
    /// Steam build 27409922, one player. A lycanthrope in the party (Thierthert, a Swordsman who turns into a wolf), infected in game, with the
    /// traits Werewolf and Carnivorous.
    /// </summary>
    public const string Lycanthrope = "v1.0.build27409922_1player.dat";

    /// <summary>
    /// Version 1.0 from May 2024, co-op with two players. An Alchemist in the party has a current profession that is not among its
    /// traits: the unit's <c>job</c> holds the only copy. The party is stored in the older way, without <c>deadUnits</c> or <c>backupData</c>.
    /// </summary>
    public const string TwoPlayers2024 = "v1.0_2players.dat";

    /// <summary>
    /// Every save. Add a new one here: theories over it assume nothing about a save's content
    /// (<c>[MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]</c>).
    /// </summary>
    public static TheoryData<string> All => [ThreePlayers, Cavalier, Lycanthrope, TwoPlayers2024];

    public static string Path(string name)
    {
        string p = System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", name);
        return File.Exists(p) ? p : throw new FileNotFoundException($"Test fixture missing: {p}");
    }

    public static SaveFile Read(string name) => new SaveContainer().Read(File.ReadAllBytes(Path(name)));
}