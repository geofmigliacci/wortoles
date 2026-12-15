namespace Wortoles.App.Pages.Ways;

public sealed record RewardRow(int Level, string Text, bool Reached)
{
    public string Display => $"Level {Level}: {Text}";
}