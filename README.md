<p align="center">
  <img src="src/Wortoles.App/Assets/wortoles.svg" width="96" alt="Wortoles icon">
</p>

<h1 align="center">Wortoles</h1>

<p align="center">A save editor for <a href="https://store.steampowered.com/app/1527950/Wartales/">Wartales</a>: edit your party, chest, Ways and Compendium.</p>

<p align="center">
  <a href="https://github.com/geofmigliacci/wortoles/actions/workflows/ci.yml"><img src="https://github.com/geofmigliacci/wortoles/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="https://codecov.io/gh/geofmigliacci/wortoles"><img src="https://codecov.io/gh/geofmigliacci/wortoles/graph/badge.svg" alt="Coverage"></a>
  <a href="https://github.com/geofmigliacci/wortoles/releases/latest"><img src="https://img.shields.io/github/v/release/geofmigliacci/wortoles?include_prereleases&sort=semver" alt="Latest release"></a>
  <a href="https://github.com/geofmigliacci/wortoles/releases"><img src="https://img.shields.io/github/downloads/geofmigliacci/wortoles/total?cacheSeconds=3600" alt="Downloads"></a>
  <a href="https://github.com/geofmigliacci/wortoles/releases/latest"><img src="https://img.shields.io/badge/VirusTotal-scanned-394EFF?logo=virustotal&logoColor=white" alt="VirusTotal: scanned, report in the release notes"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/geofmigliacci/wortoles?cacheSeconds=86400" alt="Licence"></a>
  <img src="https://img.shields.io/badge/.NET-11-512BD4" alt=".NET 11">
  <img src="https://img.shields.io/badge/platform-Windows%20x64-0078D4" alt="Windows x64">
</p>

<p align="center">
  <img src="docs/screenshots/party.png" alt="The Party page: a fighter's level, XP, attributes, base wage with what the game pays, and traits" width="720">
</p>

Wortoles is an unofficial fan project. It is not affiliated with or endorsed by Shiro Games.

## Download

**[Get the latest release](https://github.com/geofmigliacci/wortoles/releases/latest)**, then:

1. Download `Wortoles-vX.Y.Z-win-x64.zip` and check it against `SHA256SUMS.txt` (`certutil -hashfile <zip> SHA256`).
2. Unzip it anywhere and start `Wortoles.exe`. There is no installer and nothing to install: it is one self-contained executable.

The executable is not signed, so Windows SmartScreen warns the first time. Choose **More info**, then **Run anyway**.

Each release since v0.1.1 links its VirusTotal report in its notes. To check that the zip was built from this repository, use the [GitHub CLI](https://cli.github.com): `gh attestation verify <zip> -R geofmigliacci/wortoles`.

## What you can edit

| Page | What it does |
| --- | --- |
| **Party** | Each fighter's level, XP, attributes, traits, skills and specialization. Their base wage, with the wage the game pays at their level. Their profession and its level. Lycanthropy, as a wolf or a bear, with its injection and mutations. The cavalier's skills, with the objective that unlocks each one. |
| **Inventory** | The chest of each player in coop: add, delete and move items, change counts, stars and levels, find an item by name. A weapon or an armour shows its stats as in the game, the level it requires, its weight, base price and skill. Oils on weapons (up to 2) and reinforcements on armours (up to 3), shown as small icons on the tiles. The wallet: gold, influence, happiness, valour, Knowledge and Discovery, when the save has it. |
| **Ways** | Levels, XP, challenges and completion of each Way, and its Knowledge, with how much of it is learned. |
| **Compendium** | Unlock and learn recipes: search, hide the unknown or the learned, see your progress per tab, learn, unlock or reset a whole tab at once, reveal the hidden tabs. |

<table>
  <tr>
    <td><img src="docs/screenshots/inventory.png" alt="The Inventory page: the chest grid with oil and reinforcement icons on the tiles, and an armour with two reinforcements"></td>
    <td><img src="docs/screenshots/ways.png" alt="The Ways page: the four Ways with their levels, challenges and Knowledge, with the number learned"></td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/compendium.png" alt="The Compendium page: recipe tabs with their progress, a search box, and Learn all, Unlock all and Reset tab"></td>
    <td><img src="docs/screenshots/restore.png" alt="The Restore dialog: the open save, then each backup with what the game saved in it and how it differs"></td>
  </tr>
</table>

Shortcuts: `Ctrl+1` to `Ctrl+4` for the pages, `Ctrl+F` to search, `Delete` to remove the selected item, `Ctrl+S` to save.

## How to use it

1. Close Wartales. While it runs, a banner warns you and Save and Restore are off, because the game rewrites its save when it exits.
2. Start Wortoles and pick a save from the list.

   <img src="docs/screenshots/launcher.png" alt="The save list: each save with its troop, units, play time and backups, a Coop badge, and the game version at the bottom" width="640">

3. Edit what you want on each page.
4. Save. Wortoles first writes a backup to `<save folder>\backups`, and only writes what you changed.
5. Changed your mind? **Restore** (next to Save) lists the backups, each with what the game had saved in it and how it differs from the open save. Pick one and it replaces the open save. The file it replaces is backed up first, so a restore can be undone too.

## Your saves

Editing a save can break it. Keep your own copy of any save you care about, even though Wortoles makes a backup before every save.

## Requirements

- Windows x64.
- Wartales installed. The app looks for it in Steam, GOG, Epic Games and the Xbox app, in that order, or in the folder you choose. It lists the saves in the `save` folder of the game, and reads item names and icons from the game files. It also shows the installed game at the bottom: its version, as in the game's main menu, then the store's own number for it, which differs from store to store. That is the installed version, not the one that wrote the save: a save does not record it.

## Troubleshooting

- **"Wartales install not found; choose its folder.":** no store on this computer has the game on record. Use **Choose the Wartales folder...** to pick the folder that holds `Wartales.exe` and `res.pak`; Wortoles remembers it.
- **"Wartales is running" banner, or "Close Wartales before saving." / "Close Wartales before restoring.":** the game overwrites its save when it exits, so quit it completely (check the Task Manager); the banner goes away within a few seconds, then save or restore again.
- **"No backup of this save yet":** Wortoles makes one each time you save, so there is nothing to restore before your first save.
- **SmartScreen blocks the executable:** see [Download](#download). The file is unsigned, not malicious: compare its checksum with `SHA256SUMS.txt` if you want to be sure.
- **A bug or a save that fails to open:** [open an issue](https://github.com/geofmigliacci/wortoles/issues/new/choose) with what you did and the versions: **Copy versions** on the save list puts the Wortoles version, the game version, its store and your Windows and .NET versions on the clipboard (no save name or path).

## Build from source

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download) (version pinned in `global.json`).

```sh
dotnet run --project src/Wortoles.App
dotnet test -c Release
```

The tests run without the game installed; see [tests/Fixtures/README.md](tests/Fixtures/README.md). The solution is four projects, `Format`, `Domain`, `Infrastructure` and `App`, with dependencies pointing one way: see [CONTRIBUTING.md](.github/CONTRIBUTING.md).

## Contributing

Bug reports and pull requests are welcome: see [CONTRIBUTING.md](.github/CONTRIBUTING.md) and the [code of conduct](.github/CODE_OF_CONDUCT.md). To report a security problem, see [SECURITY.md](.github/SECURITY.md). The version history is in [CHANGELOG.md](CHANGELOG.md).

## Licence

The code is under the [MIT licence](LICENSE). Components shipped inside the executable are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

The files in `tests/Fixtures/game/` are Wartales game data, © Shiro Games. They are **not** covered by the MIT licence. Game art in the screenshots is also © Shiro Games.

The agent skills in `.claude/skills/` and `.agents/skills/` are third-party work from [github/awesome-copilot](https://github.com/github/awesome-copilot) and [dotnet/skills](https://github.com/dotnet/skills), under their own terms.

Built with [Avalonia](https://avaloniaui.net/) and [FluentAvalonia](https://github.com/amwx/FluentAvalonia). Wartales is made by [Shiro Games](https://www.shirogames.com/).
