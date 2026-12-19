using Wortoles.Format.Hxbit;

namespace Wortoles.Format.Edits;

/// <summary>
/// Applies edits that cut mentions of objects out of a save. A save writes an object in full where it is first mentioned and only its uid after
/// that, so an object whose full copy is cut is written in full at its next mention instead; one that is mentioned nowhere else is gone.
/// </summary>
public static class Relinker
{
    /// <summary>The body with <paramref name="plan"/> applied. The new bytes of its edits must not mention any object.</summary>
    public static byte[] Apply(byte[] body, WalkResult walk, EditPlan plan)
    {
        Dictionary<int, ObjectRecord> objects = walk.Objects.ToDictionary(o => o.Uid);
        Dictionary<string, ClassSchema> classes = walk.Header.Classes.ToDictionary(c => c.Name);

        // An edit that starts where an object does comes first: it decides whether the object is still there.
        Mark[] marks =
        [
            .. plan.Edits.Select(e => new Mark(e.Offset, 0, e, 0, null))
                .Concat(walk.Objects.Select(o => new Mark(o.Begin, 1, null, o.Uid, null)))
                .Concat(walk.BackRefs.Select(b => new Mark(b.At, 1, null, b.Uid, b)))
                .OrderBy(m => m.At).ThenBy(m => m.Order),
        ];
        int[] places = [.. marks.Select(m => m.At)];

        using MemoryStream result = new(body.Length);
        HashSet<int> written = [];
        Stack<ByteRange> todo = new([new ByteRange(0, body.Length)]); // objects nest too deeply to recurse
        while (todo.TryPop(out ByteRange range))
        {
            int next = FirstFrom(places, range.Start);
            if (next == marks.Length || marks[next].At >= range.End)
            {
                result.Write(body, range.Start, range.End - range.Start);
                continue;
            }

            Mark mark = marks[next];
            result.Write(body, range.Start, mark.At - range.Start);
            if (mark.Edit is { } edit)
            {
                result.Write(edit.NewBytes);
                todo.Push(new ByteRange(edit.Offset + edit.OldLength, range.End));
                continue;
            }

            ObjectRecord target = objects[mark.Uid];
            todo.Push(new ByteRange(mark.Mention is { } mention ? mention.At + mention.Length : target.End, range.End));
            if (!written.Add(mark.Uid))
            {
                result.Write(EditPlan.WInt(mark.Uid));
                continue;
            }

            result.Write(mark.Mention is { } place ? [.. EditPlan.WInt(mark.Uid), .. KeyBytes(place.Key, classes[target.Class])] : body[target.Begin..target.FieldsAt]);
            todo.Push(new ByteRange(target.FieldsAt, target.End));
        }

        return result.ToArray();
    }

    private static byte[] KeyBytes(ClassKey key, ClassSchema cls)
    {
        if (key == ClassKey.None)
        {
            return [];
        }

        int value = key == ClassKey.Hash ? HxbitHeader.ClassHash(cls.Name) : cls.Index;
        return [(byte)(value >> 8), (byte)value];
    }

    /// <summary>The index of the first place at or after <paramref name="at"/>.</summary>
    private static int FirstFrom(int[] places, int at)
    {
        int found = Array.BinarySearch(places, at);
        if (found < 0)
        {
            return ~found;
        }

        while (found > 0 && places[found - 1] == at)
        {
            found--;
        }

        return found;
    }

    /// <summary>Something to handle at a place of the body: an edit, an object written in full, or a later mention of one.</summary>
    private readonly record struct Mark(int At, int Order, Splice? Edit, int Uid, BackRef? Mention);
}