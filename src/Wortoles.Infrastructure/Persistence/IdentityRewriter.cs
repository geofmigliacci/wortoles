using System.Collections;
using System.Text;
using System.Text.RegularExpressions;

using Wortoles.Format.Container;
using Wortoles.Format.Edits;
using Wortoles.Format.Haxe;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence;

/// <summary>
/// Who played a save: account ids, player names, the save name and the troop's, in the header and wherever the body writes them.
/// Not part of the campaign: it rewrites strings across the whole body.
/// </summary>
public sealed class IdentityRewriter(SaveFile file, IObjectWalker walker)
{
    /// <summary>The game writes a player's name into its log lines as <c>&lt;font color="#RRGGBB"&gt;name&lt;/font&gt;</c>.</summary>
    private const string FontTag = "<font color=\"#RRGGBB\">";

    /// <summary>Where the game's state keeps whole older saves, each in a map: <c>backups</c> in saves from 2024, <c>backupData</c> in newer ones.</summary>
    private static readonly string[] BackupFields = ["backups", "backupData"];

    private readonly SaveContext save = new(file.Body, walker);

    /// <summary>Header players, the body's player objects, the header's own id, then every other account id in the body.</summary>
    public IReadOnlyList<SaveIdentity> Identities
    {
        get
        {
            Dictionary<string, object?> header = ReadHeader();

            // Newer saves list only the host in the header: the body's player objects hold everyone.
            IEnumerable<(string? Id, string? Name)> players = Players(header)
                .Select(p => (p.GetValueOrDefault("uid") as string, p.GetValueOrDefault("name") as string))
                .Concat(save.Graph.OfClass(SaveClasses.Player).Select(o => (o.Get<string>("user"), o.Get<string>("name"))));

            // Solo saves name their one player here; the body may also hold ids of players who have left.
            IEnumerable<(string? Id, string? Name)> others = Regex.Matches(Encoding.Latin1.GetString(file.Body), "\nS[0-9a-f]{8}")
                .Select(m => ((string?)m.Value[1..], (string?)null))
                .Prepend((header.GetValueOrDefault("playerId") as string, null));

            // An empty string is no identity: replacing it would rewrite every empty string of the save.
            return [.. players.Concat(others).Where(p => !string.IsNullOrEmpty(p.Id)).Select(p => new SaveIdentity(p.Id!, p.Name))];
        }
    }

    /// <summary>The save name in the header and the one the game's state repeats.</summary>
    public IReadOnlyList<string> SaveNames =>
        [.. new[] { ReadHeader().GetValueOrDefault("gameName") as string, State(save).Get<string>("gameName") }.OfType<string>()];

    /// <summary>The save with ids, player names, the save name and the troop's replaced everywhere, and the game's embedded backup of an older save dropped.</summary>
    public SaveFile Replace(IReadOnlyDictionary<string, string> ids, IReadOnlyDictionary<string, string> names, string gameName, string troopName)
    {
        Dictionary<string, object?> header = ReadHeader();
        if (header.ContainsKey("gameName"))
        {
            header["gameName"] = gameName;
        }

        if (header.ContainsKey("troopName"))
        {
            header["troopName"] = troopName;
        }

        Swap(header, "playerId", ids);
        foreach (Dictionary<string, object?> player in Players(header))
        {
            Swap(player, "uid", ids);
            Swap(player, "name", names);
        }

        EditPlan plan = Plan(ids, names, gameName, troopName);
        byte[] body = plan.Apply(file.Body);
        SaveContext written = new(body, walker);
        ObjectCheck.Verify(save.Graph.Walk, written.Graph.Walk, plan, []);
        ObjectRecord state = State(written);
        if (state.Get<string>("gameName") is { } name && name != gameName)
        {
            throw new InvalidDataException("Verify: the save name did not read back as planned.");
        }

        if (BackupFields.Any(name => state.Field(name)?.Value is ICollection { Count: > 0 }))
        {
            throw new InvalidDataException("Verify: the embedded backup is still there.");
        }

        byte[] rewritten = Encoding.Latin1.GetBytes(new HaxeSerializer().Serialize(header));
        return new SaveFile { Header = rewritten, Body = body, Tail = file.Tail, ZlibTail = file.ZlibTail, Compressed = file.Compressed, SignatureOk = true };
    }

    private static ObjectRecord State(SaveContext context) =>
        context.Graph.OfClass(SaveClasses.GameState).FirstOrDefault() ?? throw new InvalidDataException("The save has no game state.");

    private static IEnumerable<Dictionary<string, object?>> Players(Dictionary<string, object?> header) =>
        header.GetValueOrDefault("multi") is Dictionary<string, object?> multi && multi.GetValueOrDefault("players") is List<object?> players
            ? players.OfType<Dictionary<string, object?>>()
            : [];

    private static void Swap(Dictionary<string, object?> map, string key, IReadOnlyDictionary<string, string> replacements)
    {
        if (map.GetValueOrDefault(key) is string old && replacements.TryGetValue(old, out string? replacement))
        {
            map[key] = replacement;
        }
    }

    private static IEnumerable<int> Find(byte[] data, byte[] pattern)
    {
        for (int from = 0, at; (at = data.AsSpan(from).IndexOf(pattern)) >= 0; from += at + pattern.Length)
        {
            yield return from + at;
        }
    }

    private EditPlan Plan(IReadOnlyDictionary<string, string> ids, IReadOnlyDictionary<string, string> names, string gameName, string troopName)
    {
        EditPlan plan = new();
        byte[] body = file.Body;
        List<FieldSpan> rewritten = [];
        void Rewrite(FieldSpan field, byte[] bytes)
        {
            plan.Set(field, bytes);
            rewritten.Add(field);
        }

        // The game's state repeats the save name.
        ObjectRecord state = State(save);
        if (state.Field("gameName") is { Value: string } own)
        {
            Rewrite(own, EditPlan.WStr(gameName));
        }

        if (state.Field("troopName") is { Value: string } troop)
        {
            Rewrite(troop, EditPlan.WStr(troopName));
        }

        // Its backups are whole compressed saves that nothing here can see into: empty the map.
        foreach (string name in BackupFields)
        {
            if (state.Field(name) is { Value: not null } backups)
            {
                Rewrite(backups, EditPlan.WInt(1));
            }
        }

        // A match inside a field rewritten above must not be edited twice.
        IEnumerable<int> Matches(byte[] pattern) => Find(body, pattern).Where(at => !rewritten.Any(f => at >= f.Start && at < f.End));

        // ponytail: strings are matched on their bytes, so a player named exactly like a game id would rename that too.
        foreach ((string from, string to) in ids.Concat(names).Where(p => p.Key != p.Value))
        {
            byte[] old = EditPlan.WStr(from);
            foreach (int at in Matches(old))
            {
                plan.Add(new Splice(at, old.Length, EditPlan.WStr(to)));
            }
        }

        foreach ((string from, string to) in names.Where(p => p.Key != p.Value))
        {
            byte[] tail = Encoding.UTF8.GetBytes($">{from}</font>");
            foreach (int at in Matches(tail))
            {
                // The whole string is the tag, the name and the closing tag, after one byte holding its length + 1.
                int start = at - (FontTag.Length - 1);
                int length = FontTag.Length - 1 + tail.Length;
                if (start > 0 && body[start - 1] == length + 1 && body.AsSpan(start).StartsWith("<font color=\"#"u8))
                {
                    string open = Encoding.UTF8.GetString(body, start, FontTag.Length - 1);
                    plan.Add(new Splice(start - 1, length + 1, EditPlan.WStr($"{open}>{to}</font>")));
                }
            }
        }

        return plan;
    }

    private Dictionary<string, object?> ReadHeader() =>
        new HaxeSerializer().Deserialize(Encoding.Latin1.GetString(file.Header)) as Dictionary<string, object?>
        ?? throw new InvalidDataException("Unreadable save header.");
}