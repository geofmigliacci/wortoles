using System.Collections;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;

using Wortoles.Domain.Players;

namespace Wortoles.App.Controls;

public partial class PlayerSwitcher : UserControl
{
    public static readonly StyledProperty<IEnumerable?> PlayersProperty = AvaloniaProperty.Register<PlayerSwitcher, IEnumerable?>(nameof(Players));
    public static readonly StyledProperty<IPlayerScoped?> SelectedPlayerProperty =
        AvaloniaProperty.Register<PlayerSwitcher, IPlayerScoped?>(nameof(SelectedPlayer), defaultBindingMode: BindingMode.TwoWay);

    public PlayerSwitcher() => InitializeComponent();

    public IEnumerable? Players { get => GetValue(PlayersProperty); set => SetValue(PlayersProperty, value); }
    public IPlayerScoped? SelectedPlayer { get => GetValue(SelectedPlayerProperty); set => SetValue(SelectedPlayerProperty, value); }
}