using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence;

/// <summary>One walked body, and what every mapper needs from it.</summary>
internal sealed class SaveContext
{
    public SaveContext(byte[] body, IObjectWalker walker)
    {
        Body = body;
        Graph = new SaveGraph(walker.Walk(body, new HashSet<string> { "*" }));
        Salt = RecoverSalt();
    }

    public byte[] Body { get; }
    public SaveGraph Graph { get; }

    /// <summary>The key the game mixes into every stack's check value.</summary>
    public int Salt { get; }

    /// <summary>The players' progress objects (Ways, learned knowledge, Compendium): the host's first, then any coop players.</summary>
    public IEnumerable<ObjectRecord> Progress => Graph.Walk.Objects.Where(o => o.Fields is not null && o.Fields.ContainsKey("pathInfo") && o.Fields.ContainsKey("counters"));

    /// <summary>The obfuscated copy of a count that the game checks.</summary>
    public int Check(int count) => Salt ^ (31 * count);

    /// <summary>The check value the game writes on a new stack: none for a single item.</summary>
    public int CheckOfNew(int count) => count == 1 ? 0 : Check(count);

    /// <summary>The inventory cells written inside a field.</summary>
    public IEnumerable<StackCell> StacksIn(FieldSpan field) => Graph.Walk.Stacks.Where(s => s.Chk.Start >= field.Start && s.Count.End <= field.End);

    public int VarintLength(int at) => Body[at] == 0x80 ? 5 : 1;

    /// <summary>chk = salt ^ (31*count). Majority vote over all non-empty cells.</summary>
    private int RecoverSalt() =>
        Graph.Walk.Stacks.Where(s => (int)s.Chk.Value! != 0)
            .GroupBy(s => (int)s.Chk.Value! ^ (31 * (int)s.Count.Value!))
            .OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault(1533205357);
}