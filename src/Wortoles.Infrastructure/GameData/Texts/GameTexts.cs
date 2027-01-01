using System.Globalization;
using System.Xml.Linq;

using Wortoles.Domain.GameData;

namespace Wortoles.Infrastructure.GameData.Texts;

/// <summary>The texts of one of the game's <c>export_xx.xml</c> files. The last entry counts when an id is repeated.</summary>
public sealed class GameTexts : IGameTexts
{
    private static readonly string[] NamedSheets = ["attribute", "status", "item", "icon", "skill"];

    private readonly Dictionary<string, Dictionary<string, GameTextEntry>> sheets = new(StringComparer.Ordinal);
    private readonly XElement? constants;
    private readonly Lazy<Dictionary<string, string>> names;

    public GameTexts(string language, XDocument xml, string? problem = null)
    {
        Language = language;
        Problem = problem;
        names = new(ReadNames);
        foreach (XElement sheet in xml.Descendants("sheet"))
        {
            if ((string?)sheet.Attribute("name") is not { } name || sheets.ContainsKey(name))
            {
                continue;
            }

            Dictionary<string, GameTextEntry> entries = sheets[name] = new(StringComparer.Ordinal);
            foreach (XElement e in sheet.Elements())
            {
                string id = e.Name.LocalName;
                entries[id] = new GameTextEntry(id, Text(e.Element("name")), Text(e.Element("text")), Text(e.Element("desc")));
            }

            if (name == "constant")
            {
                constants = sheet;
            }
        }
    }

    public string Language { get; }

    public string? Problem { get; }

    public bool IsEmpty => sheets.Values.All(s => s.Count == 0);

    public IReadOnlyDictionary<string, string> Names => names.Value;

    /// <summary>No translation: what the game's data file says, in French, is used as it is.</summary>
    public static GameTexts None(string problem) => new("fr", new XDocument(), problem);

    public IReadOnlyCollection<GameTextEntry> Sheet(string sheet) => sheets.TryGetValue(sheet, out Dictionary<string, GameTextEntry>? entries) ? entries.Values : [];

    public GameTextEntry? Find(string sheet, string id) => sheets.GetValueOrDefault(sheet)?.GetValueOrDefault(id);

    /// <summary>The first reward is for level 2, on <c>line0</c>.</summary>
    public string? RewardTitle(string way, int level) =>
        Text(constants?.Element(way)?.Element("props.bonuses")?.Element("line" + (level - 2).ToString(CultureInfo.InvariantCulture))?.Element("title"));

    /// <summary>The text of an element, with its <c>&lt;br/&gt;</c> children turned into line breaks.</summary>
    private static string? Text(XElement? e) => e is null ? null : string.Concat(e.Nodes().Select(Text));

    private static string Text(XNode node) => node switch
    {
        XElement { Name.LocalName: "br" } => "\n",
        XElement child => child.Value,
        XText text => text.Value,
        _ => string.Empty,
    };

    private Dictionary<string, string> ReadNames()
    {
        Dictionary<string, string> result = new(StringComparer.Ordinal);
        foreach (string sheet in NamedSheets)
        {
            foreach (GameTextEntry e in Sheet(sheet))
            {
                if (GameMarkup.Clean(sheet == "icon" ? e.Text : e.Name) is { } name && name != $"[{e.Id}]")
                {
                    result.TryAdd(e.Id, name);
                }
            }
        }

        // A name can be built on another one, as "[OilBrave] Concentrate".
        foreach ((string id, string name) in result.Where(n => n.Value.Contains('[', StringComparison.Ordinal)).ToList())
        {
            result[id] = GameText.Fill(name, _ => null, result)!;
        }

        return result;
    }
}