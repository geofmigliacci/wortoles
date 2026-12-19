using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.Domain.Wallet;

namespace Wortoles.App.Pages.Inventory;

/// <summary>One wallet counter. A kind the save does not hold yet is in the wallet only while it is above zero.</summary>
public sealed class ResourceRow(PartyWallet wallet, string kind, Action edited) : ObservableObject
{
    public string Kind { get; } = kind;

    /// <summary>The game's name of the resource: "Valour Point" for <c>ActionPoint</c>.</summary>
    public string Name { get; init; } = kind;

    /// <summary>The game's picture of the resource; null when the game data is not there.</summary>
    public IImage? Icon { get; init; }

    public bool IsNew => wallet.Find(Kind) is not { IsNew: false };

    public int Count
    {
        get => wallet.Find(Kind)?.Count ?? 0;
        set
        {
            int wanted = Math.Clamp(value, 0, WalletRules.MaxCount);
            if (wanted == Count)
            {
                return;
            }

            if (!IsNew)
            {
                wallet.Find(Kind)!.Count = wanted;
            }
            else if (wanted > 0)
            {
                wallet.Add(Kind, wanted);
            }
            else
            {
                wallet.Remove(Kind);
            }

            OnPropertyChanged();
            edited();
        }
    }
}