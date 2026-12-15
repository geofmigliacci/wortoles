using System.Buffers.Binary;
using System.Text;

using Wortoles.Format.Container;
using Wortoles.Format.Haxe;

namespace Wortoles.Infrastructure.Persistence.Storage;

public sealed class SaveSummaryReader(IHaxeSerializer haxe) : ISaveSummaryReader
{
    public SaveSummary? Read(string path)
    {
        try
        {
            using FileStream fs = File.OpenRead(path);
            byte[] head = new byte[8];
            if (fs.Read(head, 0, 8) != 8 || !head.AsSpan(0, 4).SequenceEqual("WTA5"u8))
            {
                return null;
            }

            int len = (int)BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(4));
            byte[] section = new byte[len];
            fs.ReadExactly(section);
            string text = Encoding.Latin1.GetString(SaveContainer.Crypt(section));
            return Parse(path, text) is { } summary ? summary with { Size = fs.Length, Backups = CountBackups(path) } : null;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or FormatException)
        {
            return null;
        }
    }

    public SaveSummary? Parse(string path, string text)
    {
        if (haxe.Deserialize<SaveHeader>(text) is not { } h)
        {
            return null;
        }

        return new SaveSummary(
            path,
            h.GameName ?? System.IO.Path.GetFileNameWithoutExtension(path),
            h.Place,
            h.Region,
            TimeSpan.FromSeconds(h.PlayTime),
            h.IrlTime > 0 ? DateTimeOffset.FromUnixTimeMilliseconds((long)h.IrlTime).LocalDateTime : null,
            h.Multi is not null,
            h.TroopName,
            h.UnitCount,
            h.Time);
    }

    /// <summary>The backups the editor wrote for this save: <c>backups/&lt;file&gt;.&lt;stamp&gt;.bak</c> next to it.</summary>
    private static int CountBackups(string path)
    {
        string dir = FileSaveBackup.FolderOf(path);
        return Directory.Exists(dir) ? Directory.GetFiles(dir, $"{Path.GetFileName(path)}.*.bak").Length : 0;
    }
}