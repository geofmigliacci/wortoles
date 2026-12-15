namespace Wortoles.Domain.Players;

/// <summary>Anything that belongs to one player of the save, so a page can offer one switcher for all of them.</summary>
public interface IPlayerScoped
{
    int PlayerUid { get; }
    string Name { get; }
}