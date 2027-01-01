using Microsoft.Extensions.Logging.Abstractions;

using Wortoles.App.Pages.Compendium;
using Wortoles.App.Pages.Inventory;
using Wortoles.App.Pages.Party;
using Wortoles.App.Pages.Saves;
using Wortoles.App.Pages.Ways;
using Wortoles.App.Services;
using Wortoles.App.Shell;
using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Format.Container;
using Wortoles.Format.Haxe;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.Install;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Persistence.Storage;
using Wortoles.Infrastructure.Settings;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests;

/// <summary>What every view-model test shares: a scratch copy of a fixture, the dialog and icon substitutes, and a <see cref="MainViewModel"/> built over them.</summary>
public abstract class MainViewModelTestBase : IDisposable
{
    private TempSave? save;

    protected MainViewModelTestBase()
    {
        Dialogs.ConfirmDiscardAsync().Returns(DiscardChoice.Discard);
        Installed.Find().Returns((InstalledGame?)null);
        UserSettings current = new();
        Settings.Current.Returns(_ => current);
        Settings.When(s => s.Save(Arg.Any<UserSettings>())).Do(c => current = c.Arg<UserSettings>());
    }

    protected string ScratchDir => save!.Dir;

    protected string SavePath => save!.Path;

    protected IDialogService Dialogs { get; } = Substitute.For<IDialogService>();

    protected IItemIconProvider Icons { get; } = Substitute.For<IItemIconProvider>();

    /// <summary>Whether Wartales runs; a test can start it after <see cref="Create"/>.</summary>
    protected IGameProcessGuard Guard { get; } = Substitute.For<IGameProcessGuard>();

    /// <summary>The installed game, for the versions shown; none by default.</summary>
    protected IInstalledGameService Installed { get; } = Substitute.For<IInstalledGameService>();

    /// <summary>The user's settings, kept in memory only.</summary>
    protected ISettingsService Settings { get; } = Substitute.For<ISettingsService>();

    public void Dispose()
    {
        save?.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>The smallest edit there is, to make the view model dirty.</summary>
    protected static void AddGold(MainViewModel vm) => vm.Wallet.Resources.First(r => r.Kind == "Gold").Count += 1;

    protected static UnitRow Fighter(MainViewModel vm, string name) => vm.Party.Units.First(u => u.Unit.Name == name);

    protected static UnitRow Party(MainViewModel vm) => vm.Party.Units.First(u => u.InParty && u.Unit.Traits.Count >= 3);

    /// <summary>Copies the fixture to a scratch folder the test may edit and save over.</summary>
    protected void Use(string fixture) => save = new(fixture);

    protected MainViewModel Create(GameCatalog? game = null, bool gameRunning = false, ISaveService? saves = null, ISaveLocator? locator = null)
    {
        Guard.IsGameRunning.Returns(gameRunning);
        SaveSummaryReader summaries = new(new HaxeSerializer());
        SaveSession session = new(saves ?? Fixtures.Service(game is null ? null : TestGame.With(game)), locator ?? TestDoubles.NoGame(), Installed, summaries, Guard, Settings);
        NotificationViewModel notifications = new();
        PartyViewModel party = new(Icons, Dialogs);
        InventoryViewModel inventory = new(new WalletViewModel(Icons), new ChestViewModel(Icons, new ItemEffectText(), Dialogs));
        WaysViewModel ways = new(Icons);
        CompendiumViewModel compendium = new(Icons);
        EditorViewModel editor = new(session, Icons, Dialogs, NullLogger<EditorViewModel>.Instance, notifications, party, inventory.Wallet, inventory.Chest, ways, compendium);
        LauncherViewModel launcher = new(session, Dialogs, NullLogger<LauncherViewModel>.Instance, notifications, editor);
        return new(Dialogs, NullLogger<MainViewModel>.Instance, notifications, launcher, editor, party, inventory, ways, compendium);
    }

    /// <summary>A view model with a scratch copy of the fixture already open.</summary>
    protected async Task<MainViewModel> OpenAsync(string fixture, GameCatalog? game = null)
    {
        Use(fixture);
        MainViewModel vm = Create(game);
        await vm.Launcher.OpenAsync(SavePath);
        return vm;
    }

    /// <summary>The save as it is on disk now.</summary>
    protected SaveDocument Saved(GameCatalog? game = null) => new(new SaveContainer().Read(File.ReadAllBytes(SavePath)), new ObjectWalker(), game ?? TestGame.Data);
}