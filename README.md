<p align="center">
  <img src="src/Wortoles.App/Assets/wortoles.svg" width="96" alt="Wortoles icon">
</p>

<h1 align="center">Wortoles</h1>

<p align="center">A Windows save editor for <a href="https://store.steampowered.com/app/1527950/Wartales/">Wartales</a>: edit your party, chest, Ways and Compendium, with the game's own names, pictures and rules.</p>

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
  <img src="docs/screenshots/inventory.png" alt="The Inventory page: the chest as in the game, with stars, oils and reinforcements on the tiles, the wallet, and the card of the selected bow" width="820">
</p>

- **Looks like the game.** Item cards, stats, skills and pictures are read from your own install.
- **Careful with your saves.** A backup before every save, a restore dialog, and only what you changed is written.
- **One file.** No installer, no account, nothing to set up.

Wortoles is an unofficial fan project. It is not affiliated with or endorsed by Shiro Games.

## Download

**[Get the latest release](https://github.com/geofmigliacci/wortoles/releases/latest)**, unzip `Wortoles-vX.Y.Z-win-x64.zip` anywhere and start `Wortoles.exe`.

The executable is not signed, so Windows SmartScreen warns the first time: choose **More info**, then **Run anyway**. To check the download first:

- compare its checksum with `SHA256SUMS.txt`: `certutil -hashfile <zip> SHA256`;
- read its VirusTotal report, linked in the notes of each release since v0.1.1;
- check that it was built from this repository, with the [GitHub CLI](https://cli.github.com): `gh attestation verify <zip> -R geofmigliacci/wortoles`.

## Requirements

- Windows x64.
- Wartales installed: Wortoles reads items, skills and pictures from the game files, and cannot open a save without them.

| Store | Status |
| --- | --- |
| Steam | Tested |
| GOG, Epic Games | The install is looked for, but this is untested |
| Xbox app, Game Pass | The install is looked for, untested; **Game Pass saves are not supported** |
| Any other install | Pick its folder with **Choose the Wartales folder...** |

Only `.dat` saves are supported. The list shows those in the `save` folder of the game; **Browse...** opens one kept elsewhere.

**Modded games are not supported.** If you play with mods, use Wortoles at your own risk.

## Your saves

> [!WARNING]
> Editing a save can break it. Keep your own copy of any save you care about, even though Wortoles makes backups.

- **Close Wartales first.** The game rewrites its save when it exits, so Save and Restore are off while it runs.
- **Every save is backed up** to `<save folder>\backups` before it is written. Wortoles never deletes these backups.
- **Restore** (next to Save) lists the backups, with what each holds and how it differs from the open save. The file it replaces is backed up too, so a restore can be undone.

## What you can edit

### Party

Add, remove or rename fighters and animals. Edit level, XP, attributes, base wage, traits, professions, skills and specialization, the cavalier's skills, lycanthropy (wolf or bear) with its injection and mutations, and the look: face, hair, tattoos and colours, or a horse's coat and marks, with a 3D preview.

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/party.png" alt="The Party page: a fighter's level, XP, wage, attributes and traits"><br><sub>Level, attributes, wage and traits</sub></td>
    <td width="50%"><img src="docs/screenshots/party-skills.png" alt="The Skills tab: the skills to pick at each level, and the specialization"><br><sub>Skills and specialization</sub></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/screenshots/party-appearance.png" alt="The Appearance tab of a fighter: a 3D preview of the head next to the sex, face, hair, tattoo and war paint with their colours"><br><sub>A fighter's look, with a 3D preview you can turn</sub></td>
    <td width="50%"><img src="docs/screenshots/party-appearance-horse.png" alt="The Appearance tab of a war horse: a 3D preview next to the coat, pattern, face mark and leg marks"><br><sub>A horse's coat and marks</sub></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/screenshots/party-cavalier.png" alt="The Cavalier tab: rows of skills with the objective that unlocks each"><br><sub>Cavalier skills and their objectives</sub></td>
    <td width="50%"><img src="docs/screenshots/party-lycanthropy.png" alt="The Lycanthropy tab: the form, the injection and the mutations"><br><sub>Lycanthropy</sub></td>
  </tr>
</table>

### Inventory

Edit the chest of each player in coop: add, move and remove items, change counts, stars and levels. Put oils on weapons (up to 2) and reinforcements on armour (up to 3), with their effects shown before you pick. The wallet holds gold, influence, happiness, valour, and Knowledge and Discovery when the save has them.

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/add-item.png" alt="The Add item dialog: a searchable list, and the card of the selected bow with its stats and skills"><br><sub>Add an item, with its stats at the chosen stars and level</sub></td>
    <td width="50%"><img src="docs/screenshots/inventory-reinforcements.png" alt="An armour with its stats and two reinforcements"><br><sub>An armour and its reinforcements</sub></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/screenshots/add-oil.png" alt="The Add oil dialog: each oil with its effect"><br><sub>Oils and what they do</sub></td>
    <td width="50%"><img src="docs/screenshots/add-reinforcement.png" alt="The Add reinforcement dialog: each reinforcement with its bonuses"><br><sub>Reinforcements and their bonuses</sub></td>
  </tr>
</table>

### Ways and Compendium

Edit the level, XP, challenges and Knowledge of each Way. Unlock and learn recipes one by one or a whole tab at once, hide the unknown or the learned, and reveal the hidden tabs.

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/ways.png" alt="The Ways page: the four Ways, with challenges and Knowledge"><br><sub>Ways</sub></td>
    <td width="50%"><img src="docs/screenshots/compendium.png" alt="The Compendium page: recipe tabs with their progress"><br><sub>Compendium</sub></td>
  </tr>
</table>

<details>
<summary><b>More screenshots</b>: saves, restore, warnings and other dialogs</summary>

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/launcher.png" alt="The save list: troop, place, units, play time and backups of each save"><br><sub>The save list, with the versions at the bottom</sub></td>
    <td width="50%"><img src="docs/screenshots/restore.png" alt="The Restore dialog: each backup with how it differs from the open save"><br><sub>Restore a backup</sub></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/screenshots/game-running.png" alt="The warning shown while Wartales runs, with Save and Restore off"><br><sub>Save is off while Wartales runs</sub></td>
    <td width="50%"><img src="docs/screenshots/choose-folder.png" alt="The notice shown when Wartales is not found, with a button to choose its folder"><br><sub>Wartales not found: choose its folder</sub></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/screenshots/add-fighter.png" alt="The Add fighter dialog: classes and animals, with a name and a sex"><br><sub>Add a fighter or an animal</sub></td>
    <td width="50%"><img src="docs/screenshots/inventory-oils.png" alt="A bow with its stats, its skill and an oil"><br><sub>A weapon, its skill and its oil</sub></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/screenshots/search-empty.png" alt="The Add item dialog when the search matches nothing"><br><sub>A search without result</sub></td>
  </tr>
</table>

</details>

## How to use it

1. Close Wartales, start Wortoles and pick a save.
2. Edit what you want on each page.
3. Save, then load the save in the game.

Shortcuts: `Ctrl+1` to `Ctrl+4` for the pages, `Ctrl+F` to search, `Delete` to remove the selected item, `Ctrl+S` to save.

## Troubleshooting

- **"Wartales not found":** choose the folder that holds `Wartales.exe` and `res.pak`; Wortoles remembers it.
- **"Wartales is running", but you closed it:** wait a few seconds, then look for it in the Task Manager.
- **A bug, or a save that does not open:** [open an issue](https://github.com/geofmigliacci/wortoles/issues/new/choose) with what you did. **Copy versions**, on the save list, copies the versions to paste in it (no save name or path).

## Build from source

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download) (version pinned in `global.json`). The tests run without the game installed.

```sh
dotnet run --project src/Wortoles.App
dotnet build -c Release
dotnet test -c Release
```

## Contributing

Bug reports and pull requests are welcome: see [CONTRIBUTING.md](.github/CONTRIBUTING.md), which also explains how the code is laid out, and the [code of conduct](.github/CODE_OF_CONDUCT.md). Report a security problem as [SECURITY.md](.github/SECURITY.md) says. The version history is in [CHANGELOG.md](CHANGELOG.md).

## Licence

The code is under the [MIT licence](LICENSE). Components shipped inside the executable are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

The files in `tests/Fixtures/game/` are Wartales game data, © Shiro Games. They are **not** covered by the MIT licence. Game art in the screenshots is also © Shiro Games.

The agent skills in `.claude/skills/` and `.agents/skills/` are third-party work from [github/awesome-copilot](https://github.com/github/awesome-copilot) and [dotnet/skills](https://github.com/dotnet/skills), under their own terms.

Built with [Avalonia](https://avaloniaui.net/) and [FluentAvalonia](https://github.com/amwx/FluentAvalonia). Wartales is made by [Shiro Games](https://www.shirogames.com/).
