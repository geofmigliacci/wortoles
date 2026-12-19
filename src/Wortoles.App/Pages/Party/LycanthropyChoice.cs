namespace Wortoles.App.Pages.Party;

/// <summary>A line of the lycanthropy drop-down: a class to turn into, or none (a null <paramref name="form"/>).</summary>
public sealed class LycanthropyChoice(string? form, string name)
{
    public string? Form { get; } = form;
    public string Name { get; } = name;
}