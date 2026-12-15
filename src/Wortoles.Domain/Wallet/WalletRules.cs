namespace Wortoles.Domain.Wallet;

/// <summary>Wallet rules.</summary>
public static class WalletRules
{
    /// <summary>The largest count a stack can hold.</summary>
    public const int MaxCount = int.MaxValue / 31;

    /// <summary>Resource item kinds stored as wallet stacks.</summary>
    public static readonly string[] Kinds =
        ["Gold", "Influence", "Happiness", "ActionPoint", "Discovery", "Knowledge", "E2Manpower", "E2Materials", "E2Supply"];

    /// <summary>Counters the editor does not offer: the game manages them itself.</summary>
    public static readonly IReadOnlySet<string> Hidden = new HashSet<string> { "ActionPoint", "Happiness" };
}