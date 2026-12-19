using System.Collections.ObjectModel;

using Wortoles.App.Services;
using Wortoles.Domain;
using Wortoles.Domain.Compendium;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Wallet;

namespace Wortoles.App.Pages.Inventory;

/// <summary>The wallet: gold, influence, happiness, valour and the other counters.</summary>
public sealed class WalletViewModel(IItemIconProvider icons) : ISaveSection
{
    public event Action? EditsChanged;

    public ObservableCollection<ResourceRow> Resources { get; } = [];

    public Task LoadAsync(Campaign? campaign, GameCatalog? catalog)
    {
        Resources.Clear();
        if (campaign?.Wallet is { } wallet)
        {
            IEnumerable<string> kinds = wallet.Resources.Select(r => r.Kind);

            // The game makes an entry when it first gets some, so a save that never earned Knowledge has none: offer one at zero.
            if (wallet.CanAdd && wallet.Find(CompendiumRules.PointsItem) is null)
            {
                kinds = kinds.Append(CompendiumRules.PointsItem);
            }

            foreach (string kind in kinds.ToList())
            {
                Item? item = catalog?.Find(kind);
                Resources.Add(new ResourceRow(wallet, kind, () => EditsChanged?.Invoke()) { Name = item?.Name ?? kind, Icon = item is null ? null : icons.GetIcon(item) });
            }
        }

        EditsChanged?.Invoke();
        return Task.CompletedTask;
    }
}