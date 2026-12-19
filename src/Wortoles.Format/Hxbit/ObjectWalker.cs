namespace Wortoles.Format.Hxbit;

public sealed class ObjectWalker : IObjectWalker
{
    public WalkResult Walk(byte[] body, IReadOnlySet<string>? want = null)
    {
        WalkResult? res = null;
        Exception? err = null;
        // Object graphs nest deeply; run on a big stack instead of an explicit one.
        Thread t = new Thread(() =>
        {
            try { res = new Run(body, want ?? new HashSet<string>()).Go(); }
            catch (Exception e) { err = e; }
        }, 512 * 1024 * 1024);
        t.Start();
        t.Join();
        if (err != null)
        {
            throw err is InvalidDataException ? err : new InvalidDataException(err.Message, err);
        }

        return res!;
    }

    private sealed class Run
    {
        private readonly HxbitReader r;
        private readonly HxbitHeader head;
        private readonly IReadOnlySet<string> want;
        private readonly Dictionary<string, ClassSchema> byName = [];
        private readonly Dictionary<int, ClassSchema> byIndex = [];
        private readonly Dictionary<int, ClassSchema> byHash = [];
        private readonly HashSet<int> seen = [];
        private readonly List<ObjectRecord> objects = [];
        private readonly List<StackCell> stacks = [];
        private readonly List<AnonRecord> anon = [];
        private readonly List<BackRef> backRefs = [];

        public Run(byte[] body, IReadOnlySet<string> want)
        {
            head = HxbitHeader.Parse(body);
            r = new HxbitReader(body, head.GraphAt);
            this.want = want;
            foreach (ClassSchema c in head.Classes)
            {
                byName[c.Name] = c;
                byIndex[c.Index] = c;
                byHash.TryAdd(HxbitHeader.ClassHash(c.Name), c);
            }
        }

        public WalkResult Go()
        {
            Ref("st.GameState");
            if (r.Pos != r.Data.Length)
            {
                throw new InvalidDataException($"Walk ended at {r.Pos}, body is {r.Data.Length} bytes.");
            }

            return new WalkResult { Header = head, Objects = objects, End = r.Pos, Stacks = stacks, Anon = anon, BackRefs = backRefs };
        }

        private static string? AnonShape(FieldDesc[]? fields)
        {
            if (fields is null || fields.Length < 4)
            {
                return null;
            }

            bool Has(string n) => fields.Any(f => f.Name == n);
            return Has("lastConfession") && Has("current") && Has("total") && Has("id") ? "counter"
                : Has("completed") && Has("level") && Has("path") && Has("xp") ? "path"
                : null;
        }

        private static bool Nullable(TypeDesc t) => t.Kind is TypeKind.String or TypeKind.Bytes or TypeKind.Ser
            or TypeKind.SerInterface or TypeKind.Obj or TypeKind.Array or TypeKind.Map or TypeKind.Dynamic
            or TypeKind.Null or TypeKind.Vector or TypeKind.Enum or TypeKind.AliasCDB or TypeKind.Struct;

        private Ref? Ref(string declared)
        {
            int beg = r.Pos;
            int uid = r.Rint();
            if (uid == 0)
            {
                return null;
            }

            bool known = byName.TryGetValue(declared, out ClassSchema? d) && d.IsFinal;
            if (seen.Contains(uid))
            {
                backRefs.Add(new BackRef(uid, beg, r.Pos - beg, known ? ClassKey.None : ClassKey.Hash));
                return new Ref(uid);
            }

            ClassSchema c;
            if (known)
            {
                c = d!;
            }
            else
            {
                int key = r.U16BE();
                if (!byHash.TryGetValue(key, out c!))
                {
                    throw new InvalidDataException($"Unknown class hash {key:x4} (field {declared}) at {r.Pos}");
                }
            }
            return Body(uid, c, beg);
        }

        private Ref? AnyRef()
        {
            int beg = r.Pos;
            int uid = r.Rint();
            if (uid == 0)
            {
                return null;
            }

            if (seen.Contains(uid))
            {
                backRefs.Add(new BackRef(uid, beg, r.Pos - beg, ClassKey.Index));
                return new Ref(uid);
            }

            int key = r.U16BE();
            if (!byIndex.TryGetValue(key, out ClassSchema? c))
            {
                throw new InvalidDataException($"Unknown class index {key} at {r.Pos}");
            }

            return Body(uid, c, beg);
        }

        private Ref Body(int uid, ClassSchema c, int beg)
        {
            seen.Add(uid);
            int fieldsAt = r.Pos;
            bool keep = want.Contains(c.Name) || want.Contains("*");
            Dictionary<string, FieldSpan>? marks = keep ? [] : null;
            for (int i = 0; i < c.Names.Length; i++)
            {
                int at = r.Pos;
                object? v = Val(c.Types[i] ?? throw new InvalidDataException($"{c.Name}.{c.Names[i]} has no type"));
                if (marks != null)
                {
                    marks[c.Names[i] ?? ""] = new FieldSpan(at, r.Pos, v);
                }
            }
            objects.Add(new ObjectRecord(uid, c.Name, beg, fieldsAt, r.Pos, marks));
            return new Ref(uid);
        }

        private object? Val(TypeDesc t)
        {
            switch (t.Kind)
            {
                case TypeKind.Int or TypeKind.Flags: return r.Rint();
                case TypeKind.Float: { float v = BitConverter.ToSingle(r.Data, r.Pos); r.Skip(4); return v; }
                case TypeKind.Bool: { byte v = r.Byte(); if (v > 1) { throw new InvalidDataException($"Bool={v} at {r.Pos - 1}"); } return v == 1; }
                case TypeKind.String: return r.Str();
                case TypeKind.Bytes:
                    {
                        int n = r.Rint();
                        if (n == 0)
                        {
                            return null;
                        }

                        int p = r.Pos; r.Skip(n - 1);
                        return r.Data.AsSpan(p, n - 1).ToArray();
                    }
                case TypeKind.Ser: return Ref(t.Name!);
                case TypeKind.SerInterface: return AnyRef();
                case TypeKind.Enum: return Enum(t.Name!);
                case TypeKind.Array or TypeKind.Vector:
                    {
                        int n = r.Rint();
                        if (n == 0)
                        {
                            return null;
                        }

                        n--;
                        if (n < 0 || n > r.Data.Length - r.Pos)
                        {
                            throw new InvalidDataException($"Array n={n} at {r.Pos}");
                        }

                        List<object?> l = new List<object?>(n);
                        for (int i = 0; i < n; i++)
                        {
                            l.Add(Val(t.Inner!));
                        }

                        return l;
                    }
                case TypeKind.Map:
                    {
                        int n = r.Rint();
                        if (n == 0)
                        {
                            return null;
                        }

                        n--;
                        if (n < 0 || 2 * (long)n > r.Data.Length - r.Pos)
                        {
                            throw new InvalidDataException($"Map n={n} at {r.Pos}");
                        }

                        List<MapEntry> l = new List<MapEntry>(n);
                        for (int i = 0; i < n; i++) { object? k = Val(t.Inner!); l.Add(new MapEntry(k, Val(t.Value!))); }
                        return l;
                    }
                case TypeKind.Obj: return Obj(t.Fields);
                case TypeKind.Null:
                    {
                        byte f = r.Byte();
                        if (f == 0)
                        {
                            return null;
                        }

                        if (f != 1)
                        {
                            throw new InvalidDataException($"Null flag {f} at {r.Pos - 1}");
                        }

                        return Val(t.Inner!);
                    }
                case TypeKind.Alias: return Val(t.Inner!);
                case TypeKind.Dynamic: return Dyn();
                case TypeKind.Int64: { long v = BitConverter.ToInt64(r.Data, r.Pos); r.Skip(8); return v; }
                default: throw new InvalidDataException($"Type {t.Kind} not implemented at {r.Pos}");
            }
        }

        private object? Dyn()
        {
            byte t = r.Byte();
            switch (t)
            {
                case 0: return null;
                case 1: return false;
                case 2: return true;
                case 3: return r.Rint();
                case 4: { float v = BitConverter.ToSingle(r.Data, r.Pos); r.Skip(4); return v; }
                case 5:
                    {
                        int n = r.Rint(); Dictionary<string, object?> d = new Dictionary<string, object?>();
                        for (int i = 0; i < n; i++) { string? k = r.Str(); d[k ?? ""] = Dyn(); }
                        return d;
                    }
                case 6: return r.Str();
                case 7:
                    {
                        int n = r.Rint(); List<object?> l = new List<object?>();
                        for (int i = 0; i < n; i++)
                        {
                            l.Add(Dyn());
                        }

                        return l;
                    }
                case 8:
                    {
                        int n = r.Rint();
                        if (n == 0)
                        {
                            return null;
                        }

                        int p = r.Pos; r.Skip(n - 1);
                        return r.Data.AsSpan(p, n - 1).ToArray();
                    }
                case 9: return AnyRef();
                default: throw new InvalidDataException($"Dynamic tag {t} at {r.Pos - 1}");
            }
        }

        private string? Enum(string name)
        {
            byte i = r.Byte();
            if (i == 0)
            {
                return null;
            }

            if (!byName.TryGetValue(name, out ClassSchema? e))
            {
                throw new InvalidDataException($"Unknown enum {name}");
            }

            if (i - 1 >= e.Names.Length)
            {
                throw new InvalidDataException($"{name}: constructor {i}");
            }

            TypeDesc? args = e.Types[i - 1];
            if (args != null)
            {
                if (args.Kind == TypeKind.Obj)
                {
                    foreach (FieldDesc f in args.Fields ?? [])
                    {
                        Val(f.Type!);
                    }
                }
                else
                {
                    Val(args);
                }
            }
            return e.Names[i - 1];
        }

        /// <summary>Anonymous structure: rint mask (0 = null), bit per nullable field, LSB first.</summary>
        private Dictionary<string, object?>? Obj(FieldDesc[]? fields)
        {
            int mask = r.Rint();
            if (mask == 0)
            {
                return null;
            }

            int bits = mask - 1;
            int idx = 0;
            int begin = r.Pos;
            string? shape = AnonShape(fields);
            Dictionary<string, object?> o = new Dictionary<string, object?>();
            Dictionary<string, FieldSpan> spans = new Dictionary<string, FieldSpan>();
            Dictionary<string, FieldSpan>? all = shape is null ? null : [];
            foreach (FieldDesc f in fields ?? [])
            {
                object? v = null;
                int at = r.Pos;
                if (f.Optional || Nullable(f.Type!))
                {
                    int present = (bits >> idx++) & 1;
                    if (present != 0)
                    {
                        v = Val(f.Type!);
                    }
                }
                else
                {
                    v = Val(f.Type!);
                }

                o[f.Name ?? ""] = v;
                if (f.Name is "chk" or "count" or "k")
                {
                    spans[f.Name] = new FieldSpan(at, r.Pos, v);
                }

                if (all is not null)
                {
                    all[f.Name ?? ""] = new FieldSpan(at, r.Pos, v);
                }
            }
            if (spans.Count == 3 && spans["k"].Value is Ref k && spans["chk"].Value is int && spans["count"].Value is int)
            {
                stacks.Add(new StackCell(spans["chk"], spans["count"], k.Uid));
            }

            if ((bits >> idx) != 0)
            {
                throw new InvalidDataException($"Obj: extra mask bits {mask} at {r.Pos}");
            }

            if (all is not null)
            {
                anon.Add(new AnonRecord(shape!, begin, r.Pos, all));
            }

            return o;
        }
    }
}