---
name: add-save-fixture
description: Anonymise a Wartales save and add it to the tests as a fixture. Use when a real save (yours or a player's) shows a bug, when asked to anonymise a save, or when a new game version needs a test save.
---

# Add a save as a test fixture

The repository is public and a save holds account ids and player names, those of co-op partners included. Never commit a save as the game wrote it. [tests/Fixtures/README.md](../../../tests/Fixtures/README.md) has the naming rule and the kinds of test.

1. **Copy the save** to a scratch folder and work on the copy. Never write to the game's `save` folder. A save's number is not its name: the game shows `gameName` from its header.
2. **Check that the bug is there** before anonymising, so you know what the fixture must still show.
3. **Anonymise it**, from the repo root:

   ```
   dotnet run --project tools/Wortoles.Tools -- add-fixture <copy> <name>
   ```

   It writes `tests/Fixtures/<name>.dat`: ids `S0000000N`, names `PlayerN`, save name `Save`, troop `Troop`, characters `N00001`..., embedded older saves removed. It never overwrites a file, and writes nothing if its own check still finds an identity. If it refuses, fix `IdentityRewriter`; do not work around the check.
4. **Look for what the tool cannot know.** Read the old ids, player names, save and troop names and the names of every character who was in a player's party (`allUnits` of each player, not only the host) from the original, then search the fixture's decoded header and body for each, ignoring case, as UTF-8, Latin-1 and UTF-16 (header names are URL-encoded). The file is compressed, so searching the `.dat` itself proves nothing. Text the game wrote around a character who left can still name them: look at the dialogs too.
5. **Register it** in `tests/Wortoles.Infrastructure.Tests/Fixtures.cs`: a constant whose doc comment says what the save holds, and an entry in `Fixtures.All`.
6. **Test it.** Run the tests: every theory over `Fixtures.All` now covers the save. A failure is either a bug in the editor (fix it) or a test that assumes something about a save: make that one name the saves it needs (`[InlineData(Fixtures.X)]`), never return early or drop the save from the list. Then add a `[Fact]` that names the save for the bug it shows, and check that it fails without the fix.
7. **Clean up and report**: delete the scratch copy, and tell the user what step 4 left in the file. Commit only when asked: once pushed, a fixture cannot be taken back.
