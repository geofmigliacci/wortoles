# Contributing

Bug reports and pull requests are welcome. Please follow the [code of conduct](CODE_OF_CONDUCT.md). Security problems go through [SECURITY.md](SECURITY.md), not a public issue. Open an issue before starting a large change.

## Setup

You need the .NET 11 SDK (version in `global.json`). The app is Windows x64; the tests run without the game installed.

```sh
dotnet run --project src/Wortoles.App
```

## Before a pull request

```sh
dotnet build -c Release          # must be 0 warnings
dotnet test -c Release
dotnet format Wortoles.slnx
```

CI restores in locked mode, so if you change a package, commit the updated `packages.lock.json` files.

## Code

- `src/Wortoles.Format` (file formats), `src/Wortoles.Domain` (business model), `src/Wortoles.Infrastructure` (save persistence and game data) and `src/Wortoles.App` (Avalonia UI). Dependencies point one way: App -> Infrastructure -> Domain, and Infrastructure -> Format. Tests mirror these under `tests/`. The game's file formats are described in [docs/game-format.md](../docs/game-format.md).
- One top-level type per file, namespace matching the folder, no `var`, braces always. `.editorconfig` enforces the style.
- Warnings are errors in Release and CI: fix the cause rather than suppressing it.

## Save files

- Never test on a real save. Tests that edit one work on a temp copy (`TempSave`).
- Anonymise a save before committing it as a fixture; see [tests/Fixtures/README.md](../tests/Fixtures/README.md). A save you attach to an issue holds your account id and player names: attach one only if you accept that. It may then be anonymised with `tools/Wortoles.Tools add-fixture` and added as a fixture.

## Commits: Conventional Commits

`type(scope)?: subject`, for example `feat(core): read item icons from the pak` or `fix: keep chest order on save`.

| Type | Use | Version bump |
| --- | --- | --- |
| `feat` | new feature | minor |
| `fix` | bug fix | patch |
| `perf`, `refactor` | no behaviour change | none (listed in changelog) |
| `docs`, `test`, `build`, `ci`, `chore` | everything else | none (hidden) |

Add `!` after the type (`feat!:`) or a `BREAKING CHANGE:` footer for a breaking change (major; minor while 0.x).

There are no git hooks. CI enforces the format on the PR title (the PR is squash-merged, so the title becomes the commit message) and runs `dotnet format --verify-no-changes`. Run `dotnet format Wortoles.slnx` before pushing.

## Releasing

1. Work tree clean, on `main`, tests green.
2. `dotnet tool restore` then `dotnet versionize` (preview first with `--dry-run`). It bumps `<Version>` in `Wortoles.App.csproj`, updates `CHANGELOG.md`, commits and tags `vX.Y.Z`.
3. `git push --follow-tags`. The tag triggers `.github/workflows/release.yml`, which uses that version's changelog section as the release notes.
