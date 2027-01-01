using Avalonia.Media;

using Wortoles.App.Services;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>The head of a unit in the list of fighters, drawn from its look and again when that changes.</summary>
public sealed class UnitHead
{
    private readonly AppearanceSheet appearance;
    private readonly IItemIconProvider? icons;
    private UnitLook? drawnLook;

    public UnitHead(AppearanceSheet appearance, IItemIconProvider? icons)
    {
        this.appearance = appearance;
        this.icons = icons;
        appearance.PropertyChanged += (_, _) => _ = DrawAsync();
    }

    /// <summary>Raised when <see cref="Picture"/> was drawn.</summary>
    public event Action? Drawn;

    /// <summary>The look the picture shows; null until the first one is drawn.</summary>
    public UnitLook? Look { get; private set; }

    /// <summary>The last head drawn.</summary>
    public IImage? Picture { get; private set; }

    /// <summary>Draws the head, unless it is drawn as the unit looks now.</summary>
    public async Task DrawAsync()
    {
        if (icons is null || appearance.Look is not { } look || look == drawnLook)
        {
            return;
        }

        drawnLook = look;
        IImage? drawn = await icons.DrawHeadAsync(look);
        if (look == drawnLook) // else it changed meanwhile, and that one is on its way
        {
            (Look, Picture) = (look, drawn);
            Drawn?.Invoke();
        }
    }

    /// <summary>Shows a head already drawn, if there is one of the unit's look: saving reads every unit again, and drawing them again would make the list flicker.</summary>
    public void Take(IReadOnlyDictionary<UnitLook, IImage> drawn)
    {
        if (appearance.Look is { } look && drawn.TryGetValue(look, out IImage? picture))
        {
            drawnLook = look;
            (Look, Picture) = (look, picture);
        }
    }
}