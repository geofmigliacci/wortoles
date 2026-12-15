namespace Wortoles.Domain.Wallet;

/// <summary>One wallet counter (gold, influence...).</summary>
public sealed class Resource
{
    private int count;

    internal Resource(string kind, int count, bool isNew)
    {
        Kind = kind;
        this.count = count;
        IsNew = isNew;
    }

    public string Kind { get; }

    /// <summary>The save has no entry for it yet.</summary>
    public bool IsNew { get; }

    public int Count
    {
        get => count;
        set
        {
            int min = IsNew ? 1 : 0;
            if (value < min || value > WalletRules.MaxCount)
            {
                throw new ArgumentOutOfRangeException(nameof(value), $"{min}..{WalletRules.MaxCount}");
            }

            count = value;
        }
    }
}