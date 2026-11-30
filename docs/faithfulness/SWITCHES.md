# The switch register

[switches.csv](switches.csv) lists every switch of the game: each place where the code can take the original's path or a
changed one, and the setting or flag that chooses. Nothing in the register changes the game; it records what the code has
today, and the few fixes already decided for a later step (`planned` rows). (Plan: the post-1.0 keyed flag table builds on it, so a
row's `id` is the key it will keep.)

The rules it serves: every departure from the original sits behind a switch with an id, and the original path stays beside it;
the faithful game stays the reference the oracles check; two kinds of fix are on in every player mode, each kept
exact behind its switch for the oracle (data-damaging bugs and plain visual glitches).

## Columns

| Column | Meaning |
|---|---|
| `id` | The stable key, lower case, dotted: `<family>.<area>.<name>`, words joined by hyphens. Never renamed once released. Families: `fix` (a fixed original bug), `restore` (content the original holds and never offers, [RESTORATION.md](RESTORATION.md)), `view` (what is drawn), `comfort` (how orders are given), `content` (mods and packs). |
| `kind` | `flag`: a property of `OriginalBehaviour` (`src/Darklands.Core/OriginalBehaviour.cs`), set per game. `setting`: a key of the settings file ([../SETTINGS.md](../SETTINGS.md)), set per player. `planned`: a fix decided for a later step of the plan and not in the code yet; its key is the flag it will be, and the row becomes a `flag` row when the flag is added. |
| `key` | The name in the code: the property (`FixFameCost`) or the settings key (`input.mouseWheel`). |
| `class` | The change class of the plan's table: `data-safety` (a bug that damages saved games or stores or ends the program: on in every player mode), `visual` (an evident drawing glitch: on in every player mode), `gameplay` (an original bug that changes what the game decides: in the Fixed rule set), `restoration` (content the original has and never reaches, restored: in the Restored rule set only, its `register` the row of [restoration.csv](restoration.csv)), `interface-comfort`, `presentation`, `content-mod`. (`new-capability` is allowed for later rows; none exist yet.) |
| `axis` | `Rules` (what the game decides), `Presentation` (what is seen and heard), `Interface` (how the same orders are given). |
| `presets` | The rules presets the switch is on in: `original`, `fixed`, `restored` joined by `;` (until 1.2 the first preset was called `classic`; the Interface switch keeps `classic` / `comfort`), or `any` for a choice independent of the rules preset, or `none` for a restoration held out of every player preset (built and tested, on only where the headless host turns it on). Restored always includes Fixed. For a flag the column is the code: `tools/faithfulness/rule_table.py` turns it into `src/Darklands.Core/RuleTable.Generated.cs`, the presets' table (`OriginalBehaviour.Of`). |
| `default` | The state in the player's game of this release: for a flag, whether a new game at the default rules preset (Fixed, `RulePresets.Default`) has it on; for a setting, the default of the settings file. A game with the Original preset (`OriginalBehaviour.DataSafe`) has the data-safety and visual flags on; the faithful game (`OriginalBehaviour.Faithful`, which the oracles and the headless host use) has every flag off. |
| `register` | The ids of the entries of [original_bugs.csv](original_bugs.csv) the flag fixes (`;` joined; their `fix_flag` column names the flag). For a `planned` row the bugs it will fix (kept as the original today: no fix flag, decision `later`, the note naming the planned flag). For a `restoration` flag the `R-` ids of [restoration.csv](restoration.csv) it restores (rows of status `built`; `waits` for one held out, `presets` `none`). Empty for settings. |
| `code` | The files where the code chooses between the two paths (up to three, `;` joined). A flag's name is in at least one of them. |
| `description` | One line: the original's behaviour and what the switch does. The long account is the flag's comment in the source and the register entries. |
| `bit` | A flag's permanent number: its place in a saved game's rules record ([../SAVES.md](../SAVES.md#the-rules-record)). Given once, never changed, never given to another flag, even after the flag is retired; a new flag takes the next number after the highest ever given, wherever its row stands. Only flags have one (settings are the player's, not the game's; a `planned` row gets its bit when it becomes a flag). The ledger `tools/faithfulness/switch_bits.csv` keeps every bit ever given; `tools/faithfulness/rule_table.py` (run by `registers.py`) adds a new flag's bit to it, and `registers.py --check` fails when a bit is reused or changed. |

## Counts (at the time of writing: 1.2.0 draft, master ca80dfdf)

110 flags, 12 settings and 1 planned fix, 123 rows:

| Class | Rows | Of which on in the player's game now |
|---|---|---|
| data-safety | 29 flags | 29: on in every rules preset, Original included |
| visual | 4 flags + 1 setting | the 4 flags, in every preset (the setting `view.clean-drawing` is off by default) |
| gameplay | 72 flags + 1 planned + 1 setting | the 72 flags in a new game with the Fixed preset (the default of `rules.preset`; none with Original); the player's list: [../FIXED.md](../FIXED.md). The setting is `rules.preset` itself |
| interface-comfort | 3 settings | 3 (the Interface switch is Comfort by default; the mouse wheel and the card menu keys are Comfort features that keep their old keys) |
| presentation | 6 settings | choices, none changes a rule |
| content-mod | 1 setting | no mods by default |
| restoration | 5 flags | none in a new game at the default preset; 4 with the Restored preset (offered since 1.2: [RESTORED.md](../RESTORED.md)); the Hussite band (`restore.travel.hussite-road-encounter`, `presets` `none`) is held out of every preset (the user's decision of 2026-11-29) |

Since 1.1.5 the register has grown from 73 rows to 123: the setting `rules.preset`; 49 new flags (42 gameplay fixes, from the
Fixed rules' first sets to F-1 set 3b; the Bowyers' teacher fix, a data-safety flag; the town hover on the party information's map,
a visual flag; and the 5 restorations); and 30 older gameplay flags that were off before and are on in a new game now, because
Fixed became the default. In 31 older rows (28 data-safety, 3 visual) the column `presets` reads `original;fixed;restored` where it
read `classic;fixed;restored`: the preset is named Original now.

## How it is kept true

`tests/Darklands.Core.Tests/SwitchRegisterTests.cs` fails when:

- a boolean `Fix…` or `Restore…` property of `OriginalBehaviour` has no row, or a row names a flag that no longer exists;
- a flag's `default` differs from its state in a new game at the default preset (Fixed), or its `presets` disagree with its class
  (only `data-safety` and `visual` fixes are on in `original`; every fix is in `fixed` and `restored`; a `restoration` is in `restored` only, or in `none`);
- the generated rule table (`RuleTable.Generated.cs`) differs from the flag rows (run `tools/faithfulness/rule_table.py`);
- a flag has no bit, shares one, or has another than the ledger `tools/faithfulness/switch_bits.csv` gave it, or a row that is
  not a flag has one;
- a flag's `register` ids differ from the entries of `original_bugs.csv` that name it, or (a `restoration`) from the `built` rows of
  `restoration.csv` whose note names it;
- a code location does not exist, or (for a flag) none of its files mentions the flag;
- a gameplay, data-safety or visual flag that is on in Fixed or Restored has no entry in `docs/FIXED.md` that names each of its
  register rows, says how a player notices it and since when (a setting that is on there must be in `docs/SETTINGS.md`); a
  restoration has no line in `docs/RESTORED.md` with a page of its own and a screenshot of it;
- a key of the table in `docs/SETTINGS.md` is neither a `setting` row nor on the test's short list of keys that are not
  switches (paths, window, sound hardware, start-up, developer console), so a new setting has to be decided;
- an id is malformed or repeated, or a class, axis or preset is not one of the allowed words;
- a `planned` row names a flag that already exists, is not off, or names bugs that are not kept as the original with a decision
  `later` and a note naming the planned flag.

To add a switch: add the flag (or settings key), give it a row here, keep the original path beside the changed one, and
run the test. A removed switch loses its row in the same change.

## Not switches (and not yet switchable)

Some departures from the original have no switch of their own. They are listed so the later flag table can decide each:

| Where | What it does | Note |
|---|---|---|
| `SdlHost.cs` (pointer outside the window) | The game's drawn pointer is hidden while the mouse is outside the window | host only, no game value depends on it |
| `CharacterGeneratorScreen.cs` | A right click on an attribute or skill row lowers it (the key `-`) | interface comfort, always on |
| `GameUi.cs` (pressed button) | A pressed button's picture is held a minimum time on fast machines | host timing, always on |
| `MessageBox.cs` | The restoration's own notices (a saved game whose mods are not loaded; a refused load or Put) | own text, shown only where a switch's fix refuses something or a mod is involved |
| `CardScreen.Menu.cs` | On a host that cannot move the pointer, the menu acts as if the pointer were on the chosen line | host only |
| `OriginalSaves.cs`, `SaveFolder.cs`, `DarklandsGame.cs` (mods) | Companion files for modded saves; card numbers above the original's are never written | part of `content.mods` |

The rules presets (`src/Darklands.Core/RuleTable.cs`, `RulePresets`):

| Preset | Flags on | Who gets it |
|---|---|---|
| Faithful | none | the oracles, the recorded sessions and the headless host; the testers' exact mode. Not a player's choice |
| Original | the data-safety and visual fixes | the player's reference: the 1992 rules. Offered to players |
| Fixed | Original and every gameplay fix | the default for new games. Offered to players |
| Restored | Fixed and the four restoration flags (the rows of `presets` `restored`; a row of `none` is on in no preset) | offered to players since 1.2 |

The flags are one table keyed by the `id`s above (`OriginalBehaviour.IsOn`). The player chooses the preset for new games with the
settings key `rules.preset` ([../SETTINGS.md](../SETTINGS.md)); a saved game keeps the rules it was started with: a game that is
not Original records them in the `.SAV` itself, in bytes the original game ignores ([../SAVES.md](../SAVES.md#the-rules-record)),
and a game with no record loads as Original.

Not in the code yet: the `planned` row `fix.battle.dissolve-lock-without-eater-water` (battle fixes are out of 1.2). docs/FIXED.md
lists it under "Planned, not in 1.2", not as a fix of Fixed.
