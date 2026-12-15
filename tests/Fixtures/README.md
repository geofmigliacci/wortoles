# Test fixtures

Real Wartales saves, anonymized (save name `Save`, players `Player1..N`, user ids `S00000001..N`). Tests that edit a save work on a temp copy (`using TempSave save = new(fixture);`), never on the committed file.

There are two kinds of test on these saves:

- **Checks on every save** are a `[Theory]` over `Fixtures.All`. They assume nothing about what a save holds. `SaveHealthTests` makes one edit of each kind the editor offers, picked from whatever the save has, and each one must build or be refused with a clear message.
- **Feature tests** are a `[Fact]` that names one save (`Fixtures.ThreePlayers` or `Fixtures.Cavalier`) and checks exact behaviour. Adding a save never breaks them.

## When a save shows a bug

Add it with the tool below, put its name in `Fixtures.All` and run the tests. If a health check fails, that reproduces the bug. If they all pass (a wrong value rather than a broken save), write one `[Fact]` that names the save.

## Adding a save

Never commit a save as the game wrote it. Add it with the tool, from the repo root: it writes `tests/Fixtures/<name>.dat` with account ids, player names and the save name replaced, and never overwrites a file. It also removes the game's "last village" backup, a whole older save stored inside the save.

```sh
dotnet run --project tools/Wortoles.Tools -- add-fixture <save> <name>
```

It does not change the troop name or characters renamed in game: check those yourself.

## Naming

`v<gameVersion>_<N>players.dat`: the game version is not stored in the save header, so it lives only in the file name. `1.0.build<N>` means Steam build `<N>` (`buildid` in `steamapps/appmanifest_1527950.acf`), used when the game's own version number is not known. If the name is taken, add a number: `v<gameVersion>_<N>players_2.dat`.

The saves are named in `tests/Wortoles.Infrastructure.Tests/Fixtures.cs` (what each contains is in its doc comment). Every file must be listed in `Fixtures.All`; `Registry_ListsEveryCommittedSave` fails otherwise.

## Game files

`res.pak` and `assets.pak` are not committed. `tests/Fixtures/game/` holds a copy of what the tests read from them: the sheets `GameDataService` uses from `data.cdb`, and the English texts (`lang/export_en.xml`). `TestGame` wraps them in a throw-away pak, so the real-data tests and `SaveIdsTests` (every fixture only uses item, skill, trait and class ids the game knows) run without Wartales, on CI too.

Refresh them after a game update, or when a new save fails `SaveIdsTests`, with the game installed:

```
dotnet run --project tools/Wortoles.Tools -- extract-game-data
```

then look at `git diff`. Everything else builds a tiny pak in the test (`TestPak`).
