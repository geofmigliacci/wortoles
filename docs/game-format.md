# Game file formats

How Wartales stores the files Wortoles reads: the save (`.dat`), the game data (`.pak`) and the compiled code (`hlboot.dat`). There is no official documentation. This was worked out from the files, and holds for game version 1.0, save version 84 (Steam builds 27230233 and 27409922).

Integers are little endian unless stated otherwise. "Not known" means nobody has worked it out yet: please add what you find.

| File | What it is | Code |
| --- | --- | --- |
| `save/*.dat` | One save (`news.dat` is not one) | `src/Wortoles.Format`, `src/Wortoles.Infrastructure/Persistence` |
| `res.pak`, `assets.pak` | Items, skills, texts, pictures | `src/Wortoles.Infrastructure/Pak`, `GameData/Sheets`, `GameData/Texts` |
| `hlboot.dat` | The game's code, as HashLink bytecode | `src/Wortoles.Format/HashLink`, `Install/GameVersionReader.cs` |

## Save container

Code: `Container/SaveContainer.cs`.

| Part | Size | Content |
| --- | --- | --- |
| Magic | 4 | `WTA5` |
| Header | u32 length, then the bytes | Summary for the load list, as [Haxe text](#save-header) |
| Signature | u32 length (20), then the bytes | Computed from the body |
| Body | u32 length, then the bytes | The whole game, as [hxbit](#save-body-hxbit), usually compressed with zlib |

Bytes after the third section are kept as they are; the known saves have none.

**Cipher.** Each section is ciphered on its own. Every full 4-byte word is XORed with its offset in the section and with `0xCAFECAFE`; the last 1 to 3 bytes are left alone. The same operation ciphers and deciphers.

```text
word[offset] = word[offset] ^ offset ^ 0xCAFECAFE
```

**Compression.** Once deciphered, a body that starts with `0x78` is a zlib stream. Otherwise it is raw hxbit, which starts with `04 48 58 53` (the text `HXS`).

**Signature.** With `h` the SHA-1 of the uncompressed body:

```text
signature[i] = h[i] ^ h[i + 8]   for i from 0 to 11
signature[i] = h[i]              for i from 12 to 19
```

The header is not signed.

## Save header

Code: `Haxe/`. Text in [Haxe's serialization format](https://haxe.org/manual/std-serialization.html), one object. A string is stored URL-encoded and only once: later uses are a reference (`R` and its number).

| Key | Content |
| --- | --- |
| `gameName`, `troopName` | Names of the save and of the troop |
| `place`, `region` | Where the party is |
| `playTime` | Seconds played |
| `time` | Time in the game's world |
| `irlTime` | When it was saved, in Unix milliseconds |
| `unitCount` | Units in the party |
| `playerId` | Account id of the host |
| `multi` | `null` in solo; in coop, holds `players`, a list of `name` and `uid`. Newer saves list only the host |
| `difficulty` | `fight` and `sim` |
| `saveVersion`, `version`, `originalGameVersion` | `84`, `5` and `1.0` in the known saves |
| `cheatAllow`, `compressed`, `gameId`, `noScaling`, `saveId`, `saveMode`, `tags`, `wtdc` | Not used by the editor |

The game's own version is not in the save.

## Save body: hxbit

Code: `Hxbit/`. [hxbit](https://github.com/HeapsIO/hxbit) is the serialization library of the Heaps engine. The body describes its own classes, then holds one tree of objects that starts at `st.GameState`. It has no index: to find one object, everything before it must be read (`ObjectWalker`).

### Primitives

| Name | Bytes |
| --- | --- |
| Int | One byte for 0 to 127. Otherwise `80` and an int32, negative numbers included |
| Float | float32 |
| Bool | One byte, `0` or `1` |
| String | Int: length + 1, then UTF-8. `0` is null |
| Bytes | Int: length + 1, then the bytes. `0` is null |
| Array | Int: count + 1, then the items. `0` is null, `1` is empty |
| Map | Int: count + 1, then each key and its value. `0` is null |

### Schema

1. The string `HXS` and the byte `1` (version).
2. The class list. For each class: its name (String), its index (u16, **big endian**) and a 4-byte checksum. A null name (`0`) ends the list.
3. The length in bytes of what follows, up to the first object (Int).
4. For each class, in the same order: a number that is `1` in every known save (Int), whether it is final (Bool), the field names (array of String) and the field types (array of types).

For an enum, the names are its values and the types are their arguments (`0` for none).

**The schema differs from save to save.** A class or an enum is listed only if the save holds one. Fields also come and go with game versions. So always read the layout from the save, and refuse to write a class whose fields are not known.

A type is one byte, then its details:

| Byte | Type | Details |
| --- | --- | --- |
| 1, 2, 3, 4, 5 | Int, Float, Bool, String, Bytes | |
| 6 | Ser: an object | Class name |
| 7 | Enum | Enum name |
| 8 | Map | Key type, value type |
| 9, 12 | Array, Vector | Item type |
| 10 | Obj: an anonymous structure | Fields |
| 11 | Alias | The real type |
| 13 | Null: a value that can be missing | The real type |
| 15 | Dynamic | |
| 16 | Int64 | |
| 17 | Flags, stored as an Int | Enum type |
| 19 | SerInterface: an object known by an interface | Interface name |
| 14, 18, 20, 21, 22, 23 | Unknown, Custom, OldStruct, AliasCDB, NoSave, Struct | Read in the schema; the editor refuses a save that stores a value of one |

### Objects and references

Each object has a number of its own, its uid. It is written in full **the first time** it is mentioned, and as its uid alone after that:

```text
null                 00
first mention        uid (Int), class key (u16 big endian), then each field in schema order
later mentions       uid (Int)
```

The class key depends on the type of the field:

- **Ser**, when the declared class is final: no key.
- **Ser**, otherwise: a hash of the class name.
- **SerInterface**, and an object inside a Dynamic: the class index from the class list.

```text
v = 1;  for each character c:  v = v * 223 + c    (int32, wraps)
hash = 1 + (v & 0x3FFFFFFF) % 65423
```

This is what makes editing hard. Cutting an object out may remove the only full copy of something mentioned later. `SaveGraph.WouldDangle` detects this, and `Relinker` writes the object in full at its next mention instead.

### Other values

- **Enum:** one byte, `0` for null, otherwise the value's place + 1, then its arguments.
- **Null:** one byte, `0` or `1`, then the value when it is `1`.
- **Obj:** an Int, `0` for null, otherwise a mask + 1. The mask has one bit, lowest first, for each field that is optional or of a type that can be null; a field whose bit is off is not written. Then come the fields, in order.
- **Dynamic:** one byte for the kind, then the value:

| Byte | Value |
| --- | --- |
| 0, 1, 2 | null, false, true |
| 3, 4, 6, 8 | Int, Float, String, Bytes |
| 5 | Object: field count, then each name and Dynamic value |
| 7 | Array: count, then the Dynamic items |
| 9 | Object with a uid, as SerInterface |

The counts of 5 and 7 are the real count, not count + 1.

## Where things are in a save

Code: `src/Wortoles.Infrastructure/Persistence/Mappers`.

| What | Where |
| --- | --- |
| Host | `st.GameState.player`, an `ent.Player`. Every coop player has one |
| Party | `ent.Player.allUnits` of the host |
| Chest | `ent.Player.inventory`, one for each coop player |
| Wallet | An `st.Inventory` without an owner that holds `Gold` |
| Ways | `pathInfo` and `counters` (the challenges) of `st.player.Progress` |
| Knowledge | `learntMeta` of `st.player.Progress` |
| Compendium | `recipeStatus`, `recipeCraftedStatus` and `unlockedTools` of `st.player.Progress` |
| Difficulty | `st.GameState.options` |

### Units

An `st.Unit` holds the name, attributes (`upgrades`), traits, skills (`learntSkills`, `skillLevels`), equipment and wage. The rest hangs off `systemData`, in an `st.unit.UnitClassesData`:

- `base.kind`: the class; `base._progress`: level, XP and used upgrades. Older saves keep these on the unit.
- `horseman._progress`: the cavalier's skills and current objective.
- `werewolf.kind`: the lycanthrope's form, `Werewolf` or `WerewolfBear`. The unit's `status` list must hold the matching gene, `WerewolfGeneGamma` or `WerewolfGeneBeta`. An injection is one more status.

`name` can be shared by several units. The game's rename window takes 3 to 13 characters (UTF-16 units), removes ``! $ % ^ & * ( ) _ + | ~ = { } [ ] : ; < > ? . / \`` and keeps spaces. It ignores a typed character its font lacks, but not a pasted one; no font of the game (`ui/fonts/*.fnt` in `assets.pak`) has emoji, so the editor refuses them. In `flags`, bit 11 (`WasRenamed`) is set by a rename that changes more than the case, and bit 6 (`LockName`) forbids renaming. Messages already in the log keep the old name.

A person's look is `woman` and `skinData`, an object without a class. `face`, `hair` and `beard` are the number of the model less one (-1 for no hair or beard, -2 for a woman's beard); `tattoo` and `warpaint` are picture numbers, 0 for none. The face sets `skinPalette`, which decides the hair styles and the colours (`Look`). Saves from 2023 do not have all these fields.

A war horse's `skinData` has `coatColor` (1 to 13) and may have `coatPattern` with `patternColor` (another coat), `faceMark` and `legMark` (1 to 8 each); a missing field or null is none. A pony has no `skinData`: its coat is `skinTextureIndex`, 0 to 10 (`HorseLook`).

`job` points at the trait of the current profession, and `jobsLevel` holds the level of each one practised.

A trait has a `level`. It is 0 for most traits, 1 to 5 for a profession, and 0 to 3 for the traits only a war horse can have (`HorseOnly` in `gen`): the game shows those as 1 to 4 stars, and gives a war horse no other trait. They have `levels` or per-level `attributes` in `data.cdb` but no `hasLevel`, gain no `xp`, and are looked up by `level`, so a higher one is out of range.

A party member is named in four places: `allUnits`, `uiPrefs.orderedUnits` (the order shown, when present), `st.GameState.persistStates` and the `entries` of `st.player.Camp`. Adding or removing one must update them all (`PartyRecord` finds them, `UnitWriter` and `UnitRemover` write them).

### Items

| Class | Fields besides `kind` |
| --- | --- |
| `st.Item` | None the editor uses |
| `st.item.Weapon` | `quality` (stars), `level`, `oils` |
| `st.item.Armor`, `st.item.Helmet` | `quality`, `level`, `slots` (the reinforcements, as items). A shield is an armor |
| `st.item.Quality` | `quality`, `level` |
| `st.item.Consumable` | `usage` |

`kind` is the item's id in the game data.

### Inventory cells

`st.Inventory.content` is an array of cells, `width` to a row, null when empty. An item taller than one cell sits in its top cell, and the cells under it are null. A cell holds the item `k`, its `count` and `chk`, which protects the count:

```text
chk = salt ^ (31 * count)
```

The salt is `1533205357` in every known save. The editor still works it out from the save's own cells, in case it changes. A `chk` of `0` is also found, mostly on single items but on some stacks too.

### Compendium

`st.player.RecipeStatus` is `Unlocked` or `Learned`. A save that never held one does not list the enum in its schema, so it must be added there before writing the first (`CompendiumMapper`).

### The save inside the save

`st.GameState.backupData` can hold whole older saves, by key (`LastVillage`, `BattleBegin`, `RuinsEnter`, `IronMan`). Edits do not reach them, and they still hold account ids and player names: mind this before sharing a save.

## Game data: `.pak`

Code: `Pak/PakArchive.cs`. An archive of the Heaps engine.

| Part | Size |
| --- | --- |
| `PAK` and a version byte | 4 |
| Header size, then data size | u32 each |
| Directory tree | Up to the header size |
| File contents | The rest |

The directory is one root folder. Each entry is a name length (u8), a name and flags (u8), then:

- **Folder** (flag 1): u32 count, then its entries.
- **File:** offset (u32, or float64 with flag 2), u32 size and u32 checksum. The offset counts from the end of the header.

What the editor reads:

- **`data.cdb`:** the game's tables, as [CastleDB](http://castledb.org) JSON: `sheets`, each with a `name` and `lines`. The editor uses `item`, `itemType`, `attribute`, `skill`, `status`, `trait`, `unitClass`, `craft`, `counter`, `goal`, `bonus`, `constant` and `icon`. Its texts are in French.
- **`lang/export_en.xml`:** the English texts, by sheet and id.
- **The pictures** that `data.cdb` names.

### 3D models

Code: `Models/`. The `.fbx` files of `assets.pak` are HMD, the model format of the Heaps engine, and most `.png` files next to them are DDS textures (DXT1 or DXT5). `PortraitRenderer` (`Portraits/`) draws a head from `chars/Basemesh/ModelFace{n}`, `chars/Hair/Hair{n}`, `chars/Hair/Beard{n}` (a `W` ends the women's faces and hair), `chars/Face/Tattoo` and `chars/Face/Warpaint`. It draws a horse from `chars/WarHorse` or `chars/Horse`: the pattern and the marks are masks that show another coat, the white one for the marks.

## Game code: `hlboot.dat`

Code: `HashLink/HashLinkReader.cs`, `Install/GameVersionReader.cs`. [HashLink](https://hashlink.haxe.org) bytecode, some 20 MB. The editor only looks for the game's version (such as `1.0.49997`), which no other file holds.

1. `HLB` and a version byte.
2. **Only in Wartales:** the file size (u32) and a 16-byte hash. The standard format does not have these 20 bytes.
3. Flags, then the number of ints, floats, strings, byte blocks (from version 5), types, globals, natives, functions and constants (from version 4), then the entry point. All are packed integers.
4. The ints (4 bytes each), then the floats (8 bytes each).
5. The strings: a u32 size, the texts, each ended by a `0` byte, then the length of each as a packed integer.
6. Types, globals, natives and functions, which the editor does not parse.

A packed integer takes 1, 2 or 4 bytes, most significant first:

| First byte | Size | Value |
| --- | --- | --- |
| `0xxxxxxx` | 1 | 7 bits |
| `10sxxxxx` | 2 | 13 bits, negative when `s` is 1 |
| `11sxxxxx` | 4 | 29 bits, negative when `s` is 1 |

The version is built once, as `"1.0" + "." + revision`. `GameVersionReader` finds the place by the shape of its instructions, and gives no version when it does not find exactly one.

## Rules for writing a save

1. Never work on a real save: use a copy.
2. Change only the bytes that differ, and leave the rest as the game wrote it (`EditPlan`).
3. Fix every length and count around an edit: the array's count, the schema's length.
4. Give new objects a uid that no other object has.
5. Compute the signature again, then read the result back: the tree must end exactly at the last byte of the body.

## When the game changes

Add a save from the new version as a fixture, as [tests/Fixtures/README.md](../tests/Fixtures/README.md) says, and run the tests: they read every fixture to the last byte. Then update this page, with the build it was checked on.
