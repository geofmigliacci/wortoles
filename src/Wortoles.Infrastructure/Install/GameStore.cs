namespace Wortoles.Infrastructure.Install;

/// <summary>Where an install of the game comes from.</summary>
public enum GameStore
{
    /// <summary>A folder the user chose, which no store knows.</summary>
    ChosenFolder,
    Steam,
    Gog,
    Epic,
    Xbox,
}