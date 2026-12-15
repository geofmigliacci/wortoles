namespace Wortoles.Format.Hxbit;

public interface IObjectWalker
{
    /// <summary>Walks the whole graph; throws if the structure is not consumed exactly to the end of the body.</summary>
    WalkResult Walk(byte[] body, IReadOnlySet<string>? want = null);
}