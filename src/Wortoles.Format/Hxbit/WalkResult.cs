namespace Wortoles.Format.Hxbit;

public sealed class WalkResult
{
    public required HxbitHeader Header { get; init; }
    public required List<ObjectRecord> Objects { get; init; }
    public required int End { get; init; }
    /// <summary>Anonymous <c>{chk,count,k}</c> inventory cells with byte spans (wallet, chest).</summary>
    public required List<StackCell> Stacks { get; init; }
    /// <summary>Anonymous <c>{completed,level,path,xp}</c> (a Way's progress) and <c>{current,id,total,...}</c> (a challenge counter) entries with the span of each field.</summary>
    public required List<AnonRecord> Anon { get; init; }
    /// <summary>Every reference that points at an object written earlier (so it holds only the uid). Cutting an object out leaves these dangling.</summary>
    public required List<BackRef> BackRefs { get; init; }
}