> **DRAFT: not the final release notes.** Written at the 1.3 version step (branch `release-1-3-0`, 2026-12-16) for
> 1.3.0-rc1 and the final 1.3.0. Every **[CHECK]** is a figure or a wording to confirm and every **[FILL]** a gap to
> fill before the release; remove this banner and the marks then.

Walpurgis 1.3 opens the game to mods. A mod can now add cards, change the game's items, cities, places, enemies,
formulae and saints, add new items, enemy types, saints and potions, start quests and meet the party on the road, and
redraw enemies for the battles; the launcher's new **Mods** tab ticks and orders them. Picture packs can redraw the travel
map, its tiles and the traveller. 1.3 fixes **26 more of the 1992 game's bugs**, almost all of them in battles: 20 in
the **Fixed** rules, and 6 that damage a game or stop it in every rule set; two mistakes of our own program are mended
too. And the program has a new name: **Walpurgis, a
native engine for Darklands** (below, "A new name").

**Your saved games and settings carry over.** On its first start 1.3 copies your settings and saves over from the old
name and says so; nothing is moved or deleted (below). A game saved with 1.2 loads with the rules it was saved with.

**Mods are new, and their format is in beta.** The mod format of 1.3 (the "spec 1") is provisional: a mod made now may
need a change before the format is final. A game played with a gameplay mod is a *modded* game: its saved games are
marked and stay loadable without the mod and by the 1992 game. Without a mod, nothing of this is used and the game plays
as before.

**You need your own copy of Darklands** (for example the GOG or Steam release, the English version 483.07). Nothing from
the game is included.

## What's new

### Mods

- **The launcher's Mods tab** lists every mod in the `mods` folders, the ticked ones first in the order they are played.
  Tick a mod with a click, Enter or Space; move it with its small arrows or Alt+↑ / Alt+↓. Each line says whether the mod
  is **gameplay** (it changes how the game plays) or **cosmetic** (only pictures, sound or text), and in red why the game
  would not play it. **Drop a mod's zip on the launcher**: it is checked, copied into `mods` and ticked. **Open mods
  folder…** and **Remove old copies** are under the list. Command line: `--mod <name>` (once per mod), `--no-mods`.
- **What a mod can do** (the guides: `docs/MODS.md` beside the program, and the modding guides in `Workshop/docs/modding`):
  - add new cards and replace the game's own, with their own pictures (any size, sharp at the window's size), music and
    sounds;
  - change fields of the game's **items, cities, places, enemies, formulae and saints** (a price, a shop's wares, an
    enemy's strength), without writing a card;
  - add **new items, enemy types, saints and potions**, give a card skill tests, standing and fame, keep its own state
    (flags, counters, dates) in the saved game, and run **quests**;
  - meet the party with its own **encounters** on the road and add lines to the game's menus (six ways in);
  - fight **battles** from its cards, and **draw enemy types anew** for the battles over the game's animations;
  - be translated: a mod's texts have their own keys, and a language pack can carry them.
- **Mods together.** A mod can require another or load after it; two mods that change the same card or field conflict,
  and the later one is not played unless it names the earlier. The launcher, the Workshop and `--check-mod` give the same
  check before the game starts.
- **Packs as mods.** A picture or sound pack put in `mods` is a cosmetic mod: ticked and ordered on the Mods tab, several
  at once, the later one winning a picture or a sound. Only one language and one set of fonts play at a time.
- **Zipped mods** (`<id>-<version>.zip`) play as they are: they are checked and unpacked once.
- **Saved games of a modded game** stay in the original format. A companion file beside the `.SAV` names the mods, their
  versions and what they changed; loaded without a mod, the game says which one is missing and goes on from the game's
  own cards. A modded save is marked in the load screen when the screens are drawn clean.
- **Mod pictures: Full or Matched** (launcher, Advanced tab; `display.modPictures`): a mod's large card pictures drawn
  sharp at the window's size (Full, the default), or only the 320x200 picture in the game's own look (Matched).
- **Developer mode, for making mods** (the box on the Mods tab, `dev.mode` or `--dev`; off by default): the inspector
  (hold F9) shows what drew the pixel under the pointer, `reload` in the console (F11) reads a cosmetic mod's files again
  without a restart, and `rule <switch> on|off` sets one rule by hand. A game with a rule set by hand plays as
  **Custom** ("Custom (Fixed, 1 switch set by hand)"), and its saves remember it.
- **Five example mods** come with the Workshop, in `Workshop/examples`: **the wayside shrine** (an old pilgrim's shrine
  on the road before a city's gate: new cards with their own picture and sound), **dearer roads** (travelling gear costs
  more, and one city's merchant and tinker keep better wares), **a tougher band** (the road's bandits and seven foes like
  them are tougher), **a cheaper brew and St. Edward's day** (a formula and a saint's feast day changed) and **the moved
  village** (a village moved three squares east, for new games).

### The travel map in picture packs

- **A picture pack can redraw the travel map:** its terrain tiles, the place icons, the party, the strip above the map
  and the clock, at a tile size of its own (from 8x6 up to 260x184 instead of the original 16x12), with season pictures
  (winter, spring, the autumn steps) or the original's season colours. Travel, encounters and saved games are the same
  with any pack: only the picture changes. Details: `docs/PACKS.md`, "The travel map".
- **Travel art** (optional, with a pack that carries it): taller terrain pictures that rise from their cells, a traveller
  that moves smoothly over the map, and a soft shadow under it. Three settings turn each off (`display.naturalTerrain`,
  `display.smoothTravel`, `display.travellerShadow`; `--no-natural-terrain`, `--no-smooth-travel`,
  `--no-traveller-shadow`). They change only the window: the game plays the same. The format is in `docs/PACKS.md`
  ("Travel art"); a small example pack is in the project's repository (`docs/travel-art-example`), not in the release.
- **Terrain layering** (optional, off by default: `display.terrainLayering`, `--terrain-layering`): with a pack whose
  taller pictures also carry foreground masks, the traveller walks *behind* a tree, a ridge or a roof instead of over it.
  A resting party fades into full view after a moment, so it is never lost on the map. It needs the taller terrain and the
  smooth traveller, changes only the window, and draws exactly as before without such a pack. The mask format is in
  `docs/PACKS.md` ("Terrain layering").

### Fixed: what changed

Fixed now mends **91 places** where the 1992 game does not do what its own texts, the manual or the clue book say: **19
more** than in 1.2 (20 bugs: one of them mends two), in **18 new entries** of [the list of fixes](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/FIXED.md).
Each entry says what the 1992 game does, why that is wrong, what happens now and where
to see it. Original keeps the 1992 behaviour for all of these.

**Battles (17 new entries, 24 in all)**
- Heavy blows in quick succession no longer heal, and a lock is picked with the best lock picks the picker carries.
- **Dissolve Lock** needs the Eater-Water, and works on the member's own lock.
- No more "rapid fire" with Flee: a shooter told to flee in the middle of aiming no longer fires his missiles at his hand
  weapon's rate.
- Doors no longer open by themselves in a fight, and a door the party opened or shut stays so while the enemies plan
  their way; an enemy caster throws his spells only at those he sees.
- A member on another floor no longer wakes hidden enemies, a member rejoining the party no longer makes its foes
  vanish, and a fallen leader no longer goes down the stairs by himself.
- Group and Single file come back after a member has left by the way out; a party moving in group mode lines up facing
  where it went; a fighter who finds a new way takes it from its first step.
- The relics of the Templars' monastery and of the mines are as good as the relics themselves; a castle corridor's wall
  decoration is on the corridor; throwing the last javelin trains Thrown Weapons, not Edged Weapons.

**Potions and saints (1 new entry)**
- Strongedge and Great Power no longer blunt a sharp weapon: the potion's penetration adds to the weapon's.

### In every rule set: saved games and the program

These mend bugs that damage a game, lose items or stop it, and our own mistakes. They are fixed in every rule set,
Original included; only the testers' exact mode keeps them.

- **A wave of reinforcements arrives on the party's level**, not on another member's floor, where an enemy could land
  inside a wall and the battle never end.
- **More than 255 equal items in a loot pile** are kept: the count no longer wraps round and loses arrows or bolts.
- **A castle attack that froze the game** now begins in the gate room.
- **Spare armour** sharing a line with the piece being worn keeps its quality, and is no longer thrown away with it.
- **A battle saved after its master fell** still ends with the victory when it is loaded.
- **A window larger than the screen** opens at the largest scale that fits, whole and centred; the setting is kept.
- **A burnt village on the map:** the travel map shows a place as it is now each time the party comes back to it (a
  burnt village, a closed mine), as the 1992 game does. Our program laid the icons only once per start. Wrong since 0.9.0.

### Restored

- **A prayer on the saint's own day** gives back half of the Divine Favor offered, as the manual and the clue book
  promise; the 1992 game never did ([how to see it](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/restored/saint-day-refund.md)).
  Restored now holds **5** things of the **96** the restoration register lists (5 built, 14 candidates, 61 need research,
  4 wait for something, 9 rejected for now, 3 fixed elsewhere). Original and Fixed are unchanged.

### The launcher and the program

- **The Advanced tab** has the **Mod pictures** row; the third tab is **Mods** (above).
- **Problem reports and logs** are named `walpurgis-report-…zip` and `walpurgis-…log`; those of 1.2 are kept and pruned
  with them.
- **Linux is tested;** the Steam Deck still needs testers.
- [FILL: anything else a player notices that is not above, e.g. from the RC test round]

## A new name: Walpurgis

From 1.3 the program is called **Walpurgis, a native engine for Darklands**, and the modding and translation tool is
**Walpurgis Workshop**. It is the same program, made by the same people, and it plays the same game: your saved games,
your settings, your packs and your mods carry over. The name **the Darklands Restoration Project** stays with the
research around the game: the FAQ, the file formats, Bugs & Oddities and the history series.

**What has a new name**

| Before (1.2) | Now (1.3) |
|---|---|
| `DarklandsRP.exe`, `DarklandsRP Launcher.exe` (Linux `DarklandsRP`, `DarklandsRP-Launcher`) | `Walpurgis.exe`, `Walpurgis Launcher.exe` (Linux `Walpurgis`, `Walpurgis-Launcher`) |
| `DarklandsWorkshop.exe` (in the `Workshop` folder) | `WalpurgisWorkshop.exe` |
| the downloads `DarklandsRP-1.2.0-win-x64.zip`, `DarklandsWorkshop-…` | `Walpurgis-1.3.0-win-x64.zip`, `WalpurgisWorkshop-1.3.0-beta.1-win-x64.zip` (and the Linux `.tar.gz`) |
| the settings file `darklands.settings.json` | `walpurgis.settings.json` |
| your folder `%APPDATA%\DarklandsRestoration` (Linux `~/.config/DarklandsRestoration`) | `%APPDATA%\Walpurgis` (Linux `~/.config/Walpurgis`) |
| the Workshop's folder `DarklandsWorkshop` | `WalpurgisWorkshop` |
| the window title "Darklands Restoration Project 1.2.0" | "Walpurgis 1.3.0" |

**What moves by itself, on the first start of 1.3**

- **A settings file next to the program** (the usual case: you unpacked 1.3 over your 1.2 folder) is **renamed** from
  `darklands.settings.json` to `walpurgis.settings.json`. If both are there, the new one is used and the old one is left
  alone.
- **Your folder in AppData** (`%APPDATA%\DarklandsRestoration`: the settings file when the program's folder could not be
  written, the saves when the game folder could not be written, the problem reports and the logs) is **copied** to
  `%APPDATA%\Walpurgis`, the settings file under its new name. It is only copied, never moved or deleted: the old folder
  stays exactly as it was. Nothing is ever written over: if `%APPDATA%\Walpurgis` already holds something, nothing is
  copied.
- **The Workshop's data** is copied the same way, from `DarklandsWorkshop` to `WalpurgisWorkshop`; its `workshop-data`
  folder next to the program keeps its name.
- Each of these says so in one line, in the console and in the session log (`logs` beside the settings file).

**What stays as it was**

- Your **saved games** in the game folder's `SAVES`: the same files, in the same place, shared with the 1992 game as
  before.
- Your **packs** (`packs`), **mods** (`mods`), **MT-32 ROMs** and **SoundFonts**: nothing in them names the program.
- The **environment variables** (`DARKLANDS_DIR`, `DARKLANDS_AUDIO_PACK` and the others) and the file formats keep their
  names.
- The icon, the website's address and the Discord.

**Good to know**

- If you unpack 1.3 over your 1.2 folder, the 1.2 program files (`DarklandsRP.exe`, `DarklandsRP Launcher.exe`, and in
  `Workshop` the old `DarklandsWorkshop.exe`) stay beside the new ones. Start `Walpurgis Launcher.exe` or `Walpurgis.exe`;
  you can delete the old files.
- **Going back to 1.2 in the same folder** starts 1.2 with its **default settings**: 1.2 looks only for
  `darklands.settings.json`, which 1.3 renamed. Your saved games are not affected. (A 1.2 that keeps its settings in
  `%APPDATA%\DarklandsRestoration` still finds them there, since that folder is left as it was.)
- On Linux, run `./install-desktop-entries` again: it replaces the 1.2 menu entries with the Walpurgis ones.
- Old links to the GitHub repository keep working.

## The Walpurgis Workshop (beta)

Version **1.3.0-beta.1**, in this release's files (below). It stays in beta. It plays with the game 1.3.0 or later: its
new Records page's **Try in the game** starts the game with options a 1.2 game does not know. With an older game beside it,
it says so and why, and which release to download, instead of starting a game that would quit at once.

- **The Records page (beta)**: every record of the game (items, cities, places, enemy types, formulae, saints) under
  readable names, and with a mod open it writes the mod's records for you: new values, a field of many records changed by
  a percentage, **new items, enemy types, saints and potions**, the mod's state, quests and encounters. **Check** gives
  the game's own messages, **Try in the game** starts the game with the mod at a shop, a card, a battle or a saved game,
  **Copy keys** gives the mod's texts to its translators, and **Pack…** makes the mod's zip.
- **The Pictures and Sounds pages (beta)**: a mod's own card pictures as the game will draw them and its sounds, with
  import and a check. An enemy type's form shows its battle figures and writes the game's frames as templates.
- **The Workshop is portable, as the game is:** its settings, card database and test copies live in `workshop-data`
  next to it (or in `%LOCALAPPDATA%\WalpurgisWorkshop` when that cannot be written); a 1.2 Workshop's data is copied over
  once.
- **An empty folder on the command line** no longer stops the Workshop at its start.
- What changed, in full: [the Workshop's notes](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/workshop-releases/1.3.0-beta.1.md).

## Faithfulness

The testers' exact mode still plays exactly as the original. All 1057 recorded battles and whole-game sessions were
replayed against this build and agree with the original. [CHECK: the count at the RC's gate] A test replay also shows
that the travel art and the travel-map packs change nothing the game does.

## Reporting a problem

If you find a crash, something that looks or sounds wrong, or anything that plays differently from the Darklands you
remember, report it. In the game, **Ctrl+F12** (or "make a problem report" in the launcher) packs the logs and your last
saved game into a zip and opens the GitHub issue form. Nothing is sent by itself. With a mod, say which one. Ideas and
impressions are welcome on the Discord (https://discord.gg/HjzWvmHhqZ).

## Thanks

Thanks to the players of the Darklands mailing list whose reports, some of them twenty years old, the new fixes answer
and credit: Chris Fincham and bemaddog (the relics), tiny2884 (Trevor Young) and tristan_list ("rapid fire" with Flee),
Sami R and merle (the javelin's training), Harry and merle (the spare armour), and, in fixes of 1.2 whose entries now
credit them, nech_neb, Carl H Howard, cjarvis and Opher Lubzens (the dwarf king's iron door), diogopdias, Matt Wirkkala
and thsimons (St. Polycarp) and Mary-Lou Quick (the D key). Each entry in
[the list of fixes](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/FIXED.md) links
their messages. [FILL: any GitHub issue or pull request of the 1.3 test round, with its link, as earlier notes do; none
so far]

## Getting started

1. Download `Walpurgis-1.3.0-win-x64.zip` (Windows) or `Walpurgis-1.3.0-linux-x64.tar.gz` (Linux and Steam Deck) and
   unpack it into a folder of its own, or over your 1.2, 1.1.x or 1.0 folder. On Linux, unpack with `tar` so `Walpurgis`
   stays executable.
2. Start `Walpurgis Launcher.exe` (Windows) or `./Walpurgis-Launcher` (Linux), choose the game folder and the settings,
   then press Play.
3. For MT-32 music, put your MT-32 or CM-32L ROM files in the `MT32_ROMS` folder.

To play with mods: put them in the `mods` folder and tick them on the launcher's **Mods** tab. To translate or make mods:
download the Workshop (`WalpurgisWorkshop-1.3.0-beta.1-win-x64.zip` or `WalpurgisWorkshop-1.3.0-beta.1-linux-x64.tar.gz`,
below) and unzip it into the same folder.

## Files

| File | |
|---|---|
| `Walpurgis-1.3.0-win-x64.zip` | Windows x64: the game, the launcher, the guides (`docs/`), the HD fonts pack (`packs/fonts`), and empty `mods`, `packs/languages` and `packs/audio` folders |
| `Walpurgis-1.3.0-linux-x64.tar.gz` | Linux x64: the same |
| `WalpurgisWorkshop-1.3.0-beta.1-win-x64.zip` | the Walpurgis Workshop (beta), Windows x64, with the example mods and the modding guides: unzip it into the game's folder |
| `WalpurgisWorkshop-1.3.0-beta.1-linux-x64.tar.gz` | the Workshop (beta), Linux x64 |
| `*.sha256` | the SHA-256 checksum of each package |

[CHECK: for 1.3.0-rc1 the files are named with `1.3.0-rc1`; the final with `1.3.0`, as pack.py names them]
