# Walpurgis

**Walpurgis, a native engine for Darklands.** *Darklands* — MicroProse's 1992 role-playing game of 15th-century Germany, its saints, alchemy,
witches and robber knights — rebuilt to run on today's Windows and Linux (the Steam Deck still needs
testers), without DOSBox, and to play exactly like the original.

**[Download the latest release](https://arkana-mechanika-labs.github.io/download/)** · [Website](https://arkana-mechanika-labs.github.io/) · [Discord](https://discord.gg/HjzWvmHhqZ)

<p>
<img src="docs/screenshots/game/start-screen.png" width="49%" alt="The start screen" />
<img src="docs/screenshots/game/city.png" width="49%" alt="An evening in a Gasthaus, the party's oath" />
<img src="docs/screenshots/game/world-map.png" width="49%" alt="The world map" />
<img src="docs/screenshots/game/battle.png" width="49%" alt="A fight in real time with pause" />
<img src="docs/screenshots/game/character-sheet.png" width="49%" alt="A character sheet" />
<img src="docs/screenshots/game/camp.png" width="49%" alt="Camping in the wild, the hourglass of passing time" />
</p>

<sub>The game as it plays (`docs/screenshots/game`): the start screen, a Gasthaus in Strassburg, the world map, a
battle, a character sheet, a night's camp. More there: character creation and an inn's choices.</sub>

<p>
<img src="docs/screenshots/launcher.jpg" width="49%" alt="The launcher: game folder, display, picture filter, sound card and packs" />
<img src="docs/screenshots/battle-crt-filter.jpg" width="49%" alt="A battle drawn with the CRT+ picture filter, slightly curved" />
</p>

<sub>Around the game: the launcher, a settings screen before you play, and a battle drawn with one of the picture
filters (CRT+, curved like a tube). The game's own pictures are unchanged; only how they are drawn on a large window.</sub>

This is not a remake and not an emulator. Every rule of the original — combat, prices, saints,
alchemy, the cards of every city and encounter, the generators of castles, mines and battlefields —
has been rewritten in C# from the original program, and checked against that program running
function by function. The screens, the music and the sound are the original's, drawn and played from
your own copy of the game.

**You need your own copy of Darklands** (version 483.07, for example the GOG release). Nothing from
the game is included here: the program reads your installation.

Up to 1.2 the program was the Darklands Restoration Project's `DarklandsRP`; since 1.3 it is called Walpurgis, and its
first start copies your settings and saves over from the old name (the release notes say what moves). The name the
Darklands Restoration Project stays with the research around the game: the FAQ, the file formats, Bugs & Oddities and
the history series.

## Darklands in your language: language packs and the Walpurgis Workshop

Since 1.1, language packs can change the words the game writes: the card texts, the screens, the names of items,
places and saints, and the battle messages. They work in Latin, Greek and Cyrillic letters, and in Chinese, Japanese
and Korean, with fonts in the game's own pixel style or in sharp TrueType, wider labels where a language needs room,
and their own decorated capitals. Put a pack in `packs/languages` and choose it in the launcher (Advanced tab, the
**Language** row). No full translation ships yet: they come from translators.

<p>
<img src="docs/screenshots/workshop-samples.jpg" width="49%" alt="The Walpurgis Workshop's start page, with its sample packs in seven languages" />
<img src="docs/screenshots/game/church-korean-sample.jpg" width="49%" alt="The city church card in Korean, from a sample pack" />
</p>

**The Walpurgis Workshop** is the translators' editor, a separate download:
**[Workshop 1.3.0-beta.1](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/releases/tag/v1.3.0)**,
in the files of the 1.3.0 release; it needs the game 1.3.0 or later (Windows; Linux experimental). Unzip it into the
game's folder; it makes a `Workshop` folder there. It:

- shows every text of the game, grouped by screen and by card, and draws your translation as the game will, in your
  pack's fonts, with a bar that says whether it fits its box;
- checks the pack with the game's own check, and opens the game at the text you are translating (**Play in game**);
- builds a pixel font for your alphabet in the game's style, from your copy of the game;
- keeps a glossary and pack variables (pronouns), exports and imports texts (JSON, CSV, XLIFF 2.0), and works with an
  AI translator (**Copy for AI**, **Paste result**);
- has a **Cards** page that shows how the game's cards fit together (their texts, exits and the world's state, as a
  graph and card by card) and starts the game at a chosen card (**Play this card**); its database is built from your own
  game folder and stays on your computer;
- (since 1.3, beta) has a **Records** page for mods that change the game's items, cities, places, enemies, formulae and
  saints or add new ones, with the game's own check, **Try in the game** and **Pack…**, and **Pictures** and **Sounds**
  pages for a mod's own card pictures and sounds;
- comes with short samples of the game's opening in French, Spanish, Polish, Russian, Greek, Japanese and Korean, to
  play or to start your own pack from, the translator's guide, and the example sound pack and mod.

Watch the **[video tutorial](https://youtu.be/tPzPl-0qWg4)** (4½ minutes). The website's
**[Workshop page](https://arkana-mechanika-labs.github.io/workshop/)** has it all in one place. The formats are in
[`docs/LOCALISATION.md`](docs/LOCALISATION.md). If you would like to translate Darklands, say hello on the
[Discord](https://discord.gg/HjzWvmHhqZ).

## Getting started

1. Get a release (`Walpurgis.exe` and `Walpurgis Launcher.exe` with `SDL3.dll`, `libmt32emu.dll`, `RELEASE_NOTES.md`,
   the HD fonts in `packs/fonts`, and empty `packs/languages`, `packs/audio`, `mods`, `MT32_ROMS` and `SOUNDFONT`
   folders) and unpack it into a folder of its own.
2. Start **`Walpurgis Launcher.exe`** (on Linux `Walpurgis-Launcher`), a settings screen before the game. It
   finds your Darklands by itself (GOG, Steam, or a folder next to it); check the game folder, the window and picture
   filter, the sound card and the Roland ROM folder, try the sound, then press **Play**. The choices go into
   `walpurgis.settings.json`, next to the program.
   Once set up, `Walpurgis.exe` goes straight to the game (on its very first run it opens the launcher itself; hold
   **Shift** while it starts, or start it with `--setup`, to get the launcher again). If the game can't be found or
   can't start, the launcher comes up by itself and says why.
3. Play. It starts like the original: the banner, the opening, then the start screen with Quickstart,
   a new world or a saved game.

Saved games go to the game folder's `SAVES`, the same place the original uses, so the two share their
saves both ways. If that folder can't be written (a game under Program Files, as GOG Galaxy installs
it), the saves go to `%APPDATA%\Walpurgis\SAVES` instead and a line at start-up says so; copy
your existing saves (`DKSAVEn.SAV` and `.BSV`) there to keep playing them, or set `"savesFolder"` to
another folder you can write to.

## Playing

The keys and the mouse are the original's:

| Keys | What |
|---|---|
| right mouse button, F10 | the menu bar |
| F1–F5, F6 | a character sheet; the party |
| Ctrl-F1–F5 | choose the leader |
| Alt-S, Alt-L | save, load |
| Alt-P, Alt-O | pause; the marching order |
| Alt-D, Alt-M, Alt-F | difficulty; music; sound effects |
| Alt-Q | quit |

With the **Comfort** interface (the default; the launcher's Interface row), tap a direction twice on the world map, or
hold Shift with it, and the party walks on until something happens; the saved-games list shows one line a game, the
newest first, with its date. **Classic** keeps the 1992 map and saved-games screens. Neither changes what the game
decides.

And this program's own:

| Keys | What |
|---|---|
| F12 | save a screenshot (the game's 320x200 picture; four times larger when a picture pack's or a mod's large picture, or a font pack's letters, are on the screen) |
| F11 | a developer console over the game (`help` lists its commands: time, money, attributes, saints, items...) |
| Ctrl-F12 | make a problem report (below) |
| Ctrl-F11 | change how the picture is drawn on a large window: sharp or even pixels, a soft VGA-monitor look, smoothed pixel art, or CRT looks (`display.filter`, [SETTINGS.md](docs/SETTINGS.md)) |
| Alt-T | the settings screen, with the game paused: the picture, the window, the Interface switch, the rules for new games, the packs and the sound ([SETTINGS.md](docs/SETTINGS.md)); also the last line of the Game menu |

## Reporting a problem

Something crashed, or differs from the original? The program writes a log of every run, and can pack it with your settings,
the saved game, a screenshot and a recording of your inputs since the program started (so the run can be played again; inputs
only) into a zip you attach to a GitHub issue: type `report` in the console (F11), press Ctrl-F12,
or use "make a problem report" on the launcher; after a crash the program offers it. Nothing is sent anywhere by the program.
How, and what the zip holds: [docs/REPORTING.md](docs/REPORTING.md). To watch the program's messages as it runs, start it
from a terminal, or with `--log-window` for a window of their own (Windows; no such window opens otherwise).

## Sound and music

The game's own sound drivers play, as on a 1992 PC: by default the card set up in your copy's
`CONFIG.DRK`, usually a Roland MT-32 for music with a Sound Blaster for speech. For the MT-32 put your
MT-32 or CM-32L ROM files in the `MT32_ROMS` folder that comes with the program, or choose their folder in the
launcher (it shows whether the ROMs of the chosen module are there). Without them the Sound Blaster Pro's FM music
plays instead, and the program says so. The launcher's sound card (`"card"` in the settings) chooses another card:
AdLib, Sound Blaster, Sound Blaster Pro 2, MT-32 or CM-32L.

## Picture and sound packs

A pack replaces pictures (PNG files) or music and battle sounds (OGG, WAV or General MIDI files) without changing how the game plays.
Put a pack's folder in the `packs` folder next to the program and choose it in the launcher's "HD pack" or "Audio pack"
row (or drop the folder on the launcher). A pack (or a mod) can also give music to a card of the game. MIDI music needs a General MIDI SoundFont (`.sf2`) of your own, in a `SOUNDFONT` folder next to the program or chosen in the launcher's "SoundFont" row; none is included. A small example (generated test tones) comes with the Workshop, in
`Workshop/examples/example-audio-pack` (copy it into `packs/audio` to try it). How to make your own, with the names of all the game's music and sounds: [`docs/PACKS.md`](docs/PACKS.md),
also beside the program and linked from the launcher ("how to make a pack").

## Mods

A mod adds new cards (scenes with a text and choices) or replaces one of the game's: unlike a pack it changes the game,
so its saved games are marked modded (a companion file beside the `.SAV`, which itself stays loadable by the original
game). Mods are played only when named: ticked on the launcher's **Mods** tab (since 1.3), `--mod <name>` or `"mods"` in
the settings. Since 1.3 a mod can also change the game's records (items, cities, places, enemies, formulae, saints), add
new ones and draw enemies anew for the battles (`docs/modding`). A small example comes with
the Workshop, `Workshop/examples/example-mod-wayside-shrine` (copy it into `mods` as `wayside-shrine`); how to write one, card by card: [`docs/MODS.md`](docs/MODS.md), also beside the program.

## Settings

`walpurgis.settings.json`, next to the program, is commented and shows every default. The ones you may
want:

| Setting | What |
|---|---|
| `gameFolder`, `savesFolder` | where your Darklands is; where the saves go |
| `display.scale`, `display.resolution`, `display.fullscreen` | a bigger window (`2` = 1440x800), any size (`"1600x1000"`), full screen |
| `display.filter`, `display.crtCurvature` | how the picture is drawn on a large window: `sharp` (default), `even`, `soft`, `softcrt`, `hq`, `crt`, `crtplus`; a curved CRT picture |
| `sound.card`, `sound.mt32Roms` | the sound card; where the MT-32 ROMs are |
| `display.hdPack`, `sound.audioPack`, `sound.soundFont` | a picture pack, a sound pack, the SoundFont for its `.mid` files (`docs/PACKS.md`) |
| `display.cleanDrawing` | false: drawn as the 1992 game, oddities included; true: the cleaner drawing of 0.9.5 |
| `mods` | mods to play with (`docs/MODS.md`); none by default |
| `text.languagePack`, `text.fontPack` | a language pack; the fonts (`hd-fonts`: English in sharp, high-resolution fonts) |
| `interface.mode` | `comfort` (default) or `classic` |
| `startup.banner`, `startup.intro` | skip the banner or the opening |

Everything else is in `docs/SETTINGS.md`, which also lists the command-line forms (`--fullscreen`,
`--scale 2`, `--no-intro` and so on).

## Status: version 1.3.0

1.3 opens the game to mods: a mod can add cards, change the game's records and add new items, enemies, saints and
potions, quests and encounters, and the launcher's new **Mods** tab ticks and orders them; picture packs can redraw the
travel map, its tiles and the traveller. The Fixed rules mend more of the battles, a few bugs that damage a saved game
or stop the program are fixed in every rule set, and the program is now called Walpurgis (its first start copies your
settings and saves over from the old name). 1.2 brought the rules presets: **Fixed**, the default for new games, mends
the 1992 game's gameplay bugs so that it does what its own texts and the manual say; **Original** keeps the 1992 rules;
**Restored** adds things the 1992 game holds but never lets you reach. A game saved before 1.2 loads with the Original
rules and can be switched in the settings screen (Alt+T). 1.1 made the game translatable (language packs, the Workshop
beta) and added HD fonts for English and the Interface switch. The release notes are in
[`releases/1.3.0`](releases/1.3.0/release-notes.md).
The whole game plays: character creation, cities and their streets, inns and shops, guilds, banks and
churches, the world map and its encounters, battles, camping, saints and alchemy, saving and loading.
If anything plays differently from what you expect, please report it (above, "Reporting a problem").

With the Original rules, the original's bugs are part of Darklands and are kept, with one exception: the few that
damage a saved game or lose your items (the inn's item stores, a member leaving the party, a damaged saved file...)
are fixed, and the saved games stay readable by the original. A handful of plain drawing glitches are fixed too.
Every one of these, and everything else that is knowingly different from the original, is listed with its reason in
`docs/faithfulness` (the bugs: [ORIGINAL_BUGS.md](docs/faithfulness/ORIGINAL_BUGS.md)); what the Fixed rules change is
in [FIXED.md](docs/FIXED.md). The tests still play the fully faithful game,
every bug included, against the original. Things not done yet are listed where they belong (battles:
`docs/BATTLES.md`).

## License

Walpurgis is free software: you can redistribute it and/or modify it under the
terms of the GNU General Public License as published by the Free Software Foundation, either version 3
of the License, or (at your option) any later version. See `LICENSE`.

This covers the project's own code only. *Darklands* itself (© 1992 MicroProse) is not part of it and
not licensed by it; you need your own copy of the game. Third-party components keep their own licences
(see `THIRD_PARTY_NOTICES.md`).

## Community

News, devlogs and the research behind the restoration: https://arkana-mechanika-labs.github.io/ —
questions, bug reports and discussion on the Discord: https://discord.gg/HjzWvmHhqZ

---

## Technical section

### Building

Requirements: the .NET 10 SDK. On Windows the SDL host ships SDL 3; elsewhere install SDL 3 (3.2 or later) or name the
library in the settings file.

```
dotnet build
dotnet run --project src/Darklands.Host.Sdl -- "C:/GOG Games/Darklands"
```

A release for Windows (`Walpurgis.exe`, self-contained, with `Walpurgis Launcher.exe`, `SDL3.dll`, `libmt32emu.dll`,
`RELEASE_NOTES.md` and empty `MT32_ROMS` and `SOUNDFONT` folders beside it, in `artifacts/win-x64`; no .NET installation
needed to run it). `Walpurgis Launcher.exe` (`src/Darklands.Host.Launcher`) only starts `Walpurgis.exe --setup`; it is
built for the .NET Framework that every Windows 10 and 11 has, so it stays a few kilobytes. The Linux release has the
script `Walpurgis-Launcher` in its place:

```
dotnet publish src/Darklands.Host.Sdl -p:PublishProfile=win-x64
```

A release for Linux x64 (also the Steam Deck: desktop mode and Steam as a non-Steam game; keyboard and mouse as on Windows) is built the same way, with `libmt32emu.so` and `libSDL3.so.0` beside the program (`artifacts/linux-x64`):

```
dotnet publish src/Darklands.Host.Sdl -p:PublishProfile=linux-x64
```

The Linux release ships SDL 3.4.20 as `libSDL3.so.0` beside the program, built on Ubuntu 22.04 from SDL's source release (`src/Darklands.Host.Sdl/Native/linux-x64`, made by `tools/linux/build_sdl3.sh` in an `ubuntu:22.04` container), so it runs on Ubuntu 22.04 and later, Debian 12 and later and SteamOS, including systems that have no SDL3 of their own such as Ubuntu 24.04. The copy beside the program is loaded first; without it the program uses the system's `libSDL3.so.0` (SDL 3.2 or later: Debian 13 / Ubuntu 25.04 and later `libsdl3-0`, Fedora `SDL3`, Arch and SteamOS `sdl3`; the Steam Linux Runtime has it). Pack it with `tar` so `Walpurgis` stays executable (or `chmod +x Walpurgis`). `./install-desktop-entries` (beside the program)
adds the game, and the Workshop when it is in the `Workshop` folder, to the desktop's application menu with their icons
(`Walpurgis.png`, `Workshop/WalpurgisWorkshop.png`); `--remove` takes them away. Without a game folder named, the program looks in Steam's libraries (including the Deck's SD card), Heroic's installed games, the usual GOG/Lutris folders and Wine prefixes (`~/.wine`, `WINEPREFIX`, Lutris, Heroic, Bottles, Proton) before asking. The workflow `.github/workflows/build.yml` builds, tests and publishes both systems.

The launcher shows the release notes: write `releases/<version>/release-notes.md` (beside the repository) before
publishing, and the build puts it next to the program as `RELEASE_NOTES.md`; without it the launcher only links to the
release's page, `releases/tag/v<version>` on GitHub, so tag each release `v<version>`.

The version is set once, in `Directory.Build.props` (`Walpurgis --version` prints it).

The release's folders (docs/PACKS.md, "The release's folders"): the program, `docs`, `packs/fonts` (HD fonts),
`packs/languages`, `packs/audio` (the example), `mods`, `SOUNDFONT` and `MT32_ROMS`. The Workshop
(`dotnet publish src/Darklands.Workshop -p:PublishProfile=win-x64`) is published into `artifacts/workshop-win-x64/Workshop`
and archived with that `Workshop` folder as its root, so it unzips into the game's folder.

### How it is made

The game logic is a C# reimplementation of `DARKLAND.EXE` 483.07, kept apart from the screens, the
sound and the host: `ARCHITECTURE.md` describes the layers. Each reconstructed operation cites the
place in the original program it reproduces, by its coordinates in the executable
(`docs/TRACEABILITY.md`), and the faithfulness registers in `docs/faithfulness` list every deliberate
difference, every original bug kept, and every open question, each with its reason.

The rules are checked against the original itself: original-byte oracles run each original function
(from your `DARKLAND.EXE`, in an emulated processor) and the C# on the same inputs, over tens of
thousands of cases, and every card of the game runs against its original. A static check compares
every cited function's calls, constants and branches with the executable's bytes, and whole scripted
game sessions run in the original and in the rewrite side by side, compared after every step. See
`docs/faithfulness/SUMMARY.md`.

### Layout

| Folder | What |
|---|---|
| `src/Darklands.Core` | the domain model and the rules, battles included (no I/O) |
| `src/Darklands.Cards` | the card engine and every card script |
| `src/Darklands.Content`, `src/Darklands.Persistence` | the game files; saved games |
| `src/Darklands.Simulation`, `src/Darklands.Presentation` | the game loop; the screens |
| `src/Darklands.Audio`, `src/Darklands.Audio.Mt32` | the sound drivers in an emulated PC; MT-32; sound packs (docs/PACKS.md) |
| `src/Darklands.Platform`, `src/Darklands.Host.*` | host interfaces and settings; the SDL and headless hosts |
| `src/Darklands.DevConsole` | the developer console |
| `src/Darklands.Rendering` | replacement graphics (HD packs) drawn over the game's frame, for any host |
| `tests/` | unit tests, original-byte oracles, card traces |
| `tools/` | oracle corpus builders, faithfulness reports, visual and timing comparisons |
| `docs/` | architecture details, traceability, faithfulness registers, settings, saves, battles, screenshots |

### Tests

```
dotnet test
```

Tests that need the original game read its folder from `DARKLANDS_DIR` (or the executable alone from
`DARKLANDS_EXE`); without them those tests pass without checking anything. The oracle corpora in
`tests/Darklands.Oracle.Tests/Corpus` were produced by running the original functions (`tools/oracle`).

### Third-party components

SDL 3, mt32emu, StbTrueTypeSharp, DejaVu Sans Mono and a VGA text font; in the Workshop, Avalonia, AvaloniaEdit, Roslyn,
Microsoft.Data.Sqlite with SQLitePCLRaw and SQLite, Inter, Noto Sans CJK and Lucide: see `THIRD_PARTY_NOTICES.md`.
*Darklands* is a 1992 MicroProse game; this project contains none of its files.

## Dedication

This project is dedicated to the memory of Arnold Hendrick, and to everyone at MicroProse who made such a great game possible.
