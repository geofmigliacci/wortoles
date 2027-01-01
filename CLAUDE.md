# Wortoles

A personal Wartales save editor: Avalonia 12 desktop app on .NET 11. Edits party, inventory/chest, Ways and Compendium of a save file.

## Commands

```
dotnet build -c Release          # must be 0 warnings
dotnet test -c Release           # all four test projects
dotnet format                    # fix style; CI runs: dotnet format --verify-no-changes
dotnet run --project src/Wortoles.App
```

- Commit messages: Conventional Commits, see `.github/CONTRIBUTING.md`. Do not commit unless asked.
- Warnings are errors in Release and CI. Fix the cause; do not suppress.
- Logging is `ILogger<T>` in the App (Serilog, `%LOCALAPPDATA%\Wortoles\logs`). Never log save content or full save paths.

## Architecture

| Project | Role |
| --- | --- |
| `src/Wortoles.Format` | Save container, Haxe serializer, hxbit reader/writer, HashLink bytecode cursor. No game knowledge. |
| `src/Wortoles.Domain` | Business model, rules and the game catalog. References no project or package: keep it that way. |
| `src/Wortoles.Infrastructure` | Save persistence, game data loading (`res.pak`/`assets.pak`), drawing 3D heads and horses (`Portraits/`). No UI. |
| `src/Wortoles.App` | Avalonia UI: view models, views, styles, services. |
| `tests/*` | xUnit v2 + AwesomeAssertions + NSubstitute, one project per source project; folders and namespaces mirror the source by feature. Shared support (`Fixtures`, `TestGame`, `TestDoubles`, `MainViewModelTestBase`) sits in the project root. |
| `tools/Wortoles.Tools` | Run by hand: `extract-game-data` copies the game data the tests need out of the install. |

Dependencies point one way: App -> Infrastructure -> Domain, and Infrastructure -> Format.

```text
SaveService.OpenAsync(path)         the only place that loads the game data
  catalog = IGameData.LoadAsync()   read once from res.pak; null without the game
  new SaveDocument(file, catalog)   -> new Campaign(catalog), filled by the mappers
ISaveSection.LoadAsync(doc.Campaign, doc.Catalog)   view models edit the campaign
SaveService.Save(path, doc)         writes what differs
```

- Domain keeps three things apart: `GameCatalog` only finds what the game defines; `Campaign` is the save being edited; rules are asked on the object (`unit.XpToNext`, `way.WhyNotLearn`), with the static `*Rules` classes behind.
- Edits are plain calls; setters validate and throw, including what the save cannot hold. What only the mappers set is `internal`.
- A `GameCatalog` only exists once loaded, so it is passed along, never injected. `Campaign` keeps it `internal`.
- A mapper (one `internal` per feature) reads the save into the model and writes only where the two differ; `Build` runs the writers again on the result to check it.
- View models never see `IGameData`. Something in the save (chest item, trait, way) exposes its own name, description and icon; a choice not in the save yet (picker entry, skill, recipe) comes from the `GameCatalog` handed to `ISaveSection.LoadAsync`.
- Each editable part of a save is an `ISaveSection`; its view models edit the campaign directly and hold only presentation. `EditorViewModel` loops over them.
- `MainViewModel` is the window's shell (pages, title, toasts). `LauncherViewModel` lists the saves and finds the game; `EditorViewModel` opens, saves, restores and closes one. The launcher knows the editor, never the reverse. View models are singletons, so all three share the same pages.
- Navigation is view-model first: `MainViewModel.Pages` + `PageIndex` drive an `FANavigationView` (all pages stay alive); implicit `DataTemplate`s in `MainWindow.axaml` map each view model to its view. A new page = a view model implementing `IPage`, a view, one template, one DI line.

## Code conventions

- One top-level type per file, named after the type.
- CRLF line endings, and no final newline in `.cs` files: a file written with LF fails `dotnet format`.
- Member order (StyleCop's default; nothing enforces it): fields (`[ObservableProperty]` ones too), constructors, events, properties, methods, nested types. Within a kind: public, internal, protected, private; constants, then static, then instance.
- View models use CommunityToolkit.Mvvm (`[ObservableProperty]`, `[RelayCommand]`). Compiled bindings are on by default.
- A list bound to the UI holds a typed row, with a common base class if it mixes kinds (the Compendium's `CompendiumEntry`); never `object`.
- Reuse before adding: look in `Common/`, `Controls/` and the existing helpers first.

## Save files are precious

- Never modify a real save. Tests and experiments use a temp copy (`TempSave` in tests); probes only read.
- The editor writes a backup to `<save>\backups` before saving and refuses while Wartales is running.
- Fixtures in `tests/Fixtures` are anonymised real saves; add new ones to `Fixtures.All`. Game data for tests is a committed copy in `tests/Fixtures/game` (`TestGame`), so tests need no install; refresh it with `dotnet run --project tools/Wortoles.Tools -- extract-game-data` (after a game update, or when a new save fails `SaveIdsTests`).

## UI and styling

Look: the stock FluentAvalonia theme, dark (the game's art is drawn for it), with the app icon's gold as accent (`CustomAccentColor` in `App.axaml`, the one hex colour). `App.axaml` only loads the theme and `Styles/AppStyles.axaml`, which holds only what the theme lacks.

- **Use a FluentAvalonia control before drawing anything** (`FANavigationView`, `FASettingsExpander`, `FANumberBox`, `FACommandBar`, `FAComboBox`, `FAInfoBar`, `FAContentDialog`...); stock Avalonia `ProgressBar`, `CheckBox`, `TextBox` otherwise. Custom only where nothing exists: the chest grid with drag and drop, skill tiles and Way banners (`Button.tile`), `ListRow`, `IconTile`, `PlayerSwitcher`, `NumberBoxGuard`, `PortraitView` (the 3D head or horse).
- Rely on FluentAvalonia: no app tokens, no layout classes.
  - Text: the theme's `ControlTheme`s. `SubtitleTextBlockStyle` (an entity's name), `BodyStrongTextBlockStyle` (a row's name), `CaptionTextBlockStyle` (small print); add `Classes="secondary"` for hint grey. A game description is italic.
  - Colours and corners: theme resource keys. Never a hex value or a hand-set font size.
  - Spacing and sizes: plain values in the view, on a 4 px grid (8 between controls, 12 between blocks, 16 from a surface edge).
    - 8 between cards and between buttons (4 in a long flat list), 12 between number boxes and between a picture and its text, 16 between the titled groups of one card and between a list and its details.
    - A row's name and the line under it touch (0); under a `SubtitleTextBlockStyle` name it is 4. Put the space on the panel, not in the items' margins.
  - A style in `AppStyles.axaml` only for what FluentAvalonia has nothing for (`Border.card`, tiles, chest grid, `.locked`, `.learned`, `.secondary`).
- Layout rules:
  - A list of things is an `FASettingsExpander` with one `FASettingsExpanderItem` each: what it is in the content, its number box or buttons in the footer. A long one (a Compendium tab) is instead a flat `ItemsControl` over a `VirtualizingStackPanel`, one itemless `FASettingsExpander` card per row (`Classes="itemless"`, or a new card shows its expand chevron for a frame): the expander builds all its items.
  - Two expanders side by side stack on narrow windows (`ContainerQuery` on the page's `ScrollViewer`, as in Party and Ways).
  - A learned thing shows `FASymbolIcon.learned`; one that is unavailable gets `.locked`.
  - A number is an `FANumberBox`; its size comes from the styles.
- If a block of XAML repeats, make it a control, not a copy.

### Avalonia and FluentAvalonia gotchas

- A local value beats a style setter; a style setter beats a ControlTheme setter.
- So never set a font on a bare `Button`: it replaces the icon font of glyph buttons such as the window's. Headless renders do not show the title bar.
- `IconSource` draws about 16-24px. For game art, put an `Image` in the content.
- A `ContentControl` showing a view model rebuilds its view on every visit, losing scroll and drop-down state.
- A bound list that is reassigned rebuilds every card and resets the scroll. Edit it in place (`ObservableCollectionExtensions.Update`).
- A two-way drop-down writes `null`, or the previous owner's item, while it switches owners: ignore those in the setter.
- Descendant selectors (space) walk the logical tree. `/template/` reaches one template level only.
- A missing `StaticResource`, bad `xmlns` or wrong `x:Class` fails only when the window loads, not at build. Always render to check.
- `ItemsRepeater` is not in core; `ContainerQuery` and `UniformGrid` are.
- A fixed-width column next to a `*` column collapses the `*` on narrow windows; size to content instead.

### Verifying UI changes

Build, then render headless instead of guessing, with a throwaway console project kept outside the repo (delete it when done):

1. It references the built App DLLs (`ManagePackageVersionsCentrally=false` in its csproj), uses `UseSkia().WithInterFont().UseHeadless(UseHeadlessDrawing=false)`, loads a fixture **copy**, sets `PageIndex`, and saves `window.CaptureRenderedFrame()` PNGs.
2. The launcher lists the real saves: clear `vm.Saves` before clicking anything there. Opening another save with unsaved changes waits on a dialog.
3. Never block on the UI thread. Start `OpenAsync` as a task and pump `Dispatcher.UIThread.RunJobs()` (then `AvaloniaHeadlessPlatform.ForceRenderTimerTick()`) until it completes; awaiting it on the main thread hangs.
4. Compare against earlier renders.

## Working agreements

- Say what you verified and what you could not (for example, game behaviour not covered by the fixtures).
- Plan first for anything that restructures files or changes how pages work; small fixes can go straight in.
