using System.Text.Encodings.Web;
using System.Text.Json;

using Wortoles.Infrastructure.Pak;
using Wortoles.Infrastructure.Persistence.Storage;
using Wortoles.Infrastructure.Settings;
using Wortoles.Tools;

// From the repo root: dotnet run --project tools/Wortoles.Tools -- extract-game-data [output]
// Copies the data.cdb sheets and English texts Wortoles reads into tests/Fixtures/game, so tests run without the game.
// dotnet run --project tools/Wortoles.Tools -- add-fixture <save> <name>
// Copies a save to tests/Fixtures/<name>.dat with account ids, player names and the save name replaced.
if (args is ["add-fixture", string input, string name])
{
    string fixture = Path.Combine("tests", "Fixtures", name.EndsWith(".dat", StringComparison.OrdinalIgnoreCase) ? name : name + ".dat");
    try
    {
        SaveAnonymiser.Run(input, fixture);
    }
    catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine(e.Message);
        return 1;
    }

    Console.WriteLine($"Written to {fixture}. Now add it to Fixtures.All. Characters you renamed in game keep their names: check them yourself.");
    return 0;
}

if (args.FirstOrDefault() != "extract-game-data")
{
    Console.Error.WriteLine("Usage: extract-game-data [output] | add-fixture <save> <name>");
    return 2;
}

string? gameDir = new SaveLocator(new SettingsService()).FindGameDir();
if (gameDir is null)
{
    Console.Error.WriteLine("Wartales is not installed here.");
    return 1;
}

string output = args.Length > 1 ? args[1] : Path.Combine("tests", "Fixtures", "game", "data.cdb");
HashSet<string> keep = ["attribute", "bonus", "constant", "counter", "craft", "goal", "icon", "item", "itemType", "skill", "status", "trait", "unitClass"];

PakArchive pak = new(Path.Combine(gameDir, "res.pak"));
using JsonDocument cdb = JsonDocument.Parse(pak.Read("data.cdb"));
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
using (FileStream file = File.Create(output))
using (Utf8JsonWriter json = new(file, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
{
    json.WriteStartObject();
    json.WriteStartArray("sheets");
    foreach (JsonElement sheet in cdb.RootElement.GetProperty("sheets").EnumerateArray().Where(s => keep.Contains(s.GetProperty("name").GetString()!)))
    {
        sheet.WriteTo(json);
    }

    json.WriteEndArray();
    json.WriteEndObject();
}

File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(output)!, "export_en.xml"), pak.Read("lang/export_en.xml"));
Console.WriteLine($"{new FileInfo(output).Length / 1024} KB written to {output} (and export_en.xml next to it)");
return 0;