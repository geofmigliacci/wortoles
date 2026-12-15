using CommunityToolkit.Mvvm.ComponentModel;

namespace Wortoles.App.Pages.Compendium;

/// <summary>What the Compendium list shows: a section heading or a recipe card.</summary>
public abstract class CompendiumEntry : ObservableObject
{
    public abstract string Name { get; }
}