namespace Wortoles.Format.Hxbit;

public sealed class HxbitHeader
{
    public List<ClassSchema> Classes { get; } = [];
    public int GraphAt { get; set; }
    /// <summary>Where the class list ends (its empty-name terminator), so an entry can be appended.</summary>
    public int ListEnd { get; set; }
    /// <summary>Where the schema block's length is stored, and that length (the block ends at <see cref="GraphAt"/>).</summary>
    public int LengthAt { get; set; }
    public int BlockLength { get; set; }

    public static HxbitHeader Parse(byte[] b)
    {
        HxbitReader r = new HxbitReader(b);
        if (r.Str() != "HXS")
        {
            throw new InvalidDataException("Body is not hxbit (HXS).");
        }

        if (r.Byte() != 1)
        {
            throw new InvalidDataException("Unsupported hxbit version.");
        }

        HxbitHeader h = new HxbitHeader { ListEnd = r.Pos };
        while (r.Str() is { } name)
        {
            int idx = r.U16BE();
            r.Skip(4); // crc, unused
            h.Classes.Add(new ClassSchema { Name = name, Index = idx });
            h.ListEnd = r.Pos;
        }
        h.LengthAt = r.Pos;
        h.BlockLength = r.Rint();
        for (int i = 0; i < h.Classes.Count; i++)
        {
            ClassSchema c = h.Classes[i];
            int uid = r.Rint();
            bool fin = r.Byte() != 0;
            int n = r.Rint() - 1;
            string?[] names = new string?[Math.Max(n, 0)];
            for (int j = 0; j < names.Length; j++)
            {
                names[j] = r.Str();
            }

            int n2 = r.Rint() - 1;
            TypeDesc?[] types = new TypeDesc?[Math.Max(n2, 0)];
            for (int j = 0; j < types.Length; j++)
            {
                types[j] = r.Peek() == 0 ? SkipNone(r) : ReadType(r);
            }

            h.Classes[i] = new ClassSchema { Name = c.Name, Index = c.Index, Uid = uid, IsFinal = fin, Names = names, Types = types };
        }
        h.GraphAt = r.Pos;
        return h;
    }

    /// <summary>hxbit class key: 1 + (h &amp; 0x3FFFFFFF) % 65423 over h = h*223 + c (int32 wrap).</summary>
    public static int ClassHash(string name)
    {
        int v = 1;
        foreach (char ch in name)
        {
            v = unchecked(v * 223 + ch);
        }

        return 1 + (v & 0x3FFFFFFF) % 65423;
    }

    private static TypeDesc ReadType(HxbitReader r)
    {
        TypeKind k = (TypeKind)r.Byte();
        return k switch
        {
            TypeKind.Int or TypeKind.Float or TypeKind.Bool or TypeKind.String or TypeKind.Bytes
                or TypeKind.Unknown or TypeKind.Dynamic or TypeKind.Int64 or TypeKind.Custom => new TypeDesc(k),
            TypeKind.Ser or TypeKind.Enum or TypeKind.SerInterface or TypeKind.Struct => new TypeDesc(k, r.Str()),
            TypeKind.Map => new TypeDesc(k, Inner: ReadType(r), Value: ReadType(r)),
            TypeKind.Array or TypeKind.Alias or TypeKind.Vector or TypeKind.Null or TypeKind.Flags
                or TypeKind.AliasCDB or TypeKind.NoSave => new TypeDesc(k, Inner: ReadType(r)),
            TypeKind.Obj => new TypeDesc(k, Fields: ReadFields(r)),
            TypeKind.OldStruct => new TypeDesc(k, r.Str(), Fields: ReadFields(r)),
            _ => throw new InvalidDataException($"Unknown PropTypeDesc {(int)k} at {r.Pos - 1}"),
        };
    }

    private static FieldDesc[]? ReadFields(HxbitReader r)
    {
        int n = r.Rint();
        if (n == 0)
        {
            return null;
        }

        FieldDesc[] fs = new FieldDesc[n - 1];
        for (int i = 0; i < fs.Length; i++)
        {
            int fl = r.Rint();
            if (fl == 0) { fs[i] = new FieldDesc(null, null, false); continue; }
            fl--;
            string? name = (fl & 1) != 0 ? r.Str() : null;
            bool opt = r.Byte() != 0;
            TypeDesc? type = (fl & 2) != 0 ? ReadType(r) : null;
            fs[i] = new FieldDesc(name, type, opt);
        }
        return fs;
    }

    private static TypeDesc? SkipNone(HxbitReader r) { r.Byte(); return null; }
}