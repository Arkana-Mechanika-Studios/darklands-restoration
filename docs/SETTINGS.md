# Settings file

The SDL host (and, on request, the headless host) reads its options from a JSON file,
`walpurgis.settings.json`. Every key is optional; the commented template written on the first run
documents each one with its default and the equivalent command-line option.

## Format

Plain JSON with `//` and `/* */` comments and trailing commas allowed. Unknown keys and invalid
values are reported on the console (stderr) with the file name and the key, then ignored; a broken
file never stops the program (an unparsable file is reported and every setting ignored). The template
shows each default; `""` (empty text) means the default for text and paths, and a key left out takes its
default (`null`, found in files written by earlier versions, means the same). Relative paths are taken relative to the settings file's folder, and `%VARIABLES%`
in paths are expanded.

## Where it is looked for

First found wins:

1. `--settings <file>` (an explicit file that cannot be read is reported and the defaults are used);
2. `walpurgis.settings.json` next to the executable;
3. `%APPDATA%\Walpurgis\walpurgis.settings.json`.

With none of them, the first run writes the commented template next to the executable if that
folder is writable, else to `%APPDATA%\Walpurgis`, and says where. `--write-settings <file>`
writes the template to a place of your choice (it never overwrites an existing file).

**From 1.2 and earlier (the rename to Walpurgis).** Up to 1.2 the file was `darklands.settings.json` and the per-user
folder `%APPDATA%\DarklandsRestoration` (on Linux `~/.config/DarklandsRestoration`). On the first start of 1.3:

* a `darklands.settings.json` next to the program is renamed in place to `walpurgis.settings.json`, when no file of the new
  name is there yet; if both are there, the new one is used and the old one is left as it is. Where the program's folder
  cannot be written, the old file is read under its old name (between 2 and 3 above);
* when `%APPDATA%\DarklandsRestoration` holds something and `%APPDATA%\Walpurgis` is missing or empty, the whole folder
  (settings, `SAVES`, `reports`, `logs`) is copied into `%APPDATA%\Walpurgis`, the settings file under its new name. The old
  folder is never moved, changed or deleted.

Nothing is ever overwritten, and each step says what it did in one line (in the console and the session log). Going back to
1.2 in the same portable folder afterwards starts 1.2 with its default settings, as it looks only for the old name; your
saved games are not affected.

The headless host (a test and tooling program) reads only an explicit `--settings <file>`, so that
scripted runs never depend on a file found by chance; it never writes a template.

## Precedence

Command line > environment variables > settings file > defaults. A `--scale` or `--resolution` on the
command line replaces both display keys of the file; `--` followed by words replaces `startup.commandLine`.
The developer-only `local/paths.json` (`game`, `sdl`, `mt32roms`, `textfont`) is consulted only when nothing else names a path, and is
not meant for players.

## Keys

| Key | Default | Command line / environment | Meaning |
|---|---|---|---|
| `gameFolder` | searched (below) | first argument; `DARKLANDS_DIR` | folder with `DARKLAND.EXE` and the game data; the GOG or Steam install folder is fine (its `DARKLAND` subfolder is taken) |
| `savesFolder` | the game folder's `SAVES` (shared with the original); `%APPDATA%\Walpurgis\SAVES` when that cannot be written | `--saves`, `DARKLANDS_SAVES` | saved games; set a folder to keep this program's saves elsewhere |
| `display.scale` | 1 | `--scale N` | window = N x 720x400; larger than the screen: the largest scale that fits, the setting kept (the log says so) |
| `display.resolution` | | `--resolution WxH` | window size, e.g. `"1440x800"`; when set it replaces `scale` |
| `display.fullscreen` | false | `--fullscreen` | |
| `display.hdPack` | none | `--hd-pack <folder>` | a folder of replacement pictures (an HD pack, below); not part of the original, the game plays the same |
| `display.cleanDrawing` | false | `--clean-drawing` | false = the screens are drawn as in the 1992 game, including its drawing oddities; true = the cleaner drawing of 0.9.5 (the game plays the same) |
| `display.filter` | `"sharp"` | `--filter <name>` | how the 320x200 picture is drawn on a larger window: `sharp`, `even`, `soft`, `softcrt`, `hq`, `crt` or `crtplus` (below); only the window's picture changes (SDL host) |
| `display.crtCurvature` | false | | true: the CRT filters' picture (`crt`, `softcrt`, `crtplus`) slightly curved, as a tube's (below) |
| `display.modPictures` | `"full"` | `--mod-pictures full\|matched` | how a mod's own card pictures are shown (below; [MODS.md](MODS.md#pictures-picture-of-the-mods-own)): `full`, the mod's picture itself, sharp at the window's size; `matched`, the 320x200 picture in the game's colours the game makes from it, as the game's own cards look; the launcher's Advanced tab has its row ("Mod pictures: Full / Matched"); not part of the original: the game plays the same either way |
| `display.naturalTerrain` | true | `--no-natural-terrain` | with a picture pack that carries travel art ([PACKS.md](PACKS.md#travel-art-optional)): its taller terrain pictures; false = its standard ones; not part of the original: the game plays the same either way |
| `display.smoothTravel` | true | `--no-smooth-travel` | with such a pack: its traveller drawn from its atlas, moving smoothly over the map; false = the eight original frames in the original's order; the game plays the same either way |
| `display.travellerShadow` | true | `--no-traveller-shadow` | with such a pack: a soft shadow under its traveller; the game plays the same either way |
| `display.terrainLayering` | false | `--terrain-layering`, `--no-terrain-layering` | with such a pack that also carries foreground masks ([PACKS.md](PACKS.md#terrain-layering-optional)): the traveller walking behind a tree, a ridge or a roof is drawn behind it (a resting party fades into full view); needs `naturalTerrain` and `smoothTravel`; the game plays the same either way |
| `sound.card` | `"config"` | `--sound`, `--no-audio` (= `none`) | `config` (the card of CONFIG.DRK, as the original), `adlib`, `sb`, `sbpro2`, `mt32`, `cm32l`, `speaker` (not emulated: silent), `none` |
| `sound.mt32Roms` | `MT32_ROMS` next to the program | `--mt32-roms`; `DARKLANDS_MT32_ROMS` | MT-32 / CM-32L ROMs; without them the OPL3 FM drivers play instead, with a warning |
| `sound.audioPack` | none | `--audio-pack <folder>`; `DARKLANDS_AUDIO_PACK` | a folder of replacement music and battle effects (an audio pack, [PACKS.md](PACKS.md)); not part of the original, the game plays the same |
| `sound.soundFont` | `SOUNDFONT` folder next to the program | `--soundfont <file>` | the SoundFont (`.sf2`) that plays the audio pack's `.mid` files ([PACKS.md](PACKS.md)); a SoundFont named in the pack wins; none found: those cues are skipped |
| `sound.configDrk` | absent (commented out in the template) | | replaces CONFIG.DRK's words (below) |
| `startup.banner` | true | `--no-banner` | the BANNER.DAT banner and the start-up checks |
| `startup.intro` | true | `--no-intro` | the opening animation |
| `startup.commandLine` | `[]` | `-- <words>` | the game's own DOS command line (`-Q`, `-O`, `-A<letter>`), a list of words or one string |
| `textFont` | built-in | `--text-font`; `DARKLANDS_TEXT_FONT` | 4096-byte VGA BIOS 8x16 font dump, or its base64 |
| `text.languagePack` | none | `--language-pack <folder>`; `DARKLANDS_LANGUAGE_PACK` | a translation pack: a folder with a `pack.json` naming its language and Fluent `.ftl` files under `text/<language>/`, installed in `packs/languages` ([PACKS.md](PACKS.md#language-packs); making one: [LOCALISATION.md](LOCALISATION.md), in a release `Workshop/docs`); not part of the original: it changes words only, the game plays the same; the launcher's Advanced tab has its row |
| `text.fontPack` | none | `--font-pack <folder>`; `DARKLANDS_FONT_PACK` | a font pack: a folder with a `pack.json` saying `"fonts": true` and its fonts in `fonts/` ([PACKS.md](PACKS.md#language-packs)): the game's text, English included, drawn in them at the window's resolution; it combines with a translation pack (whose own fonts win for their slots); the program ships one, "HD fonts" in `packs/fonts/hd-fonts` (DejaVu Sans Mono and EB Garamond); not part of the original; the launcher's Advanced tab has its row |
| `screenshotsFolder` | current folder | `--screenshots` | |
| `mods` | `[]` | `--mod <folder or name>` (once per mod; replaces the file's list); `--no-mods` (none, whatever the file lists) | mods to play with, in load order (corrected for the mods each requires or loads after: [MODS.md](MODS.md#the-order-of-mods)); the launcher's Mods tab ticks and orders them ([MODS.md](MODS.md#the-launchers-mods-tab)): a mod's folder, a pack's folder (a cosmetic mod: [MODS.md](MODS.md#packs-as-mods)), a mod's zip, or the name of a folder or of a zip `<name>-<version>.zip` in a `mods` folder next to the program, in the game folder or next to it ([MODS.md](MODS.md)); not part of the original: a game with a gameplay mod plays differently and its saves get a companion file; a cosmetic one (pictures, sound, a translation, fonts) changes only what is seen and heard |
| `input.mouseWheel` | true | `--no-mouse-wheel` | older key, still read: the mouse wheel is part of the Comfort interface (below); `false` keeps it off there too. New settings files no longer have it (SDL host) |
| `interface.mode` | `"comfort"` | `--interface classic\|comfort` | the Interface switch (below): `comfort`, the comfort features; `classic`, keeps the 1992 map and saved-games screens; the game plays the same either way |
| `rules.preset` | `"fixed"` | `--rules fixed\|original\|restored` | the rules of new games (below): `fixed`, the original's gameplay bugs fixed ([FIXED.md](FIXED.md) lists them); `original`, the original's rules; `restored`, Fixed and the content the original never reaches ([RESTORED.md](RESTORED.md)); a saved game keeps the rules it was started with |
| `input.cardMenuKeys` | true | `--no-card-menu-keys` | older key, still read: the card menu keys are part of the Comfort interface (below); `false` keeps them off there too. New settings files no longer have it |
| `sdl.library` | the copy next to the program (`SDL3.dll` on Windows, `libSDL3.so.0` on Linux, both shipped), else the system's | `--sdl` | the SDL3 library to load (SDL host only) |
| `console.enabled` | true | `--no-console` | the developer console (SDL host; below) |
| `console.font` | the bundled DejaVu Sans Mono | | a TrueType (.ttf) file for the console, e.g. `"C:/Windows/Fonts/consola.ttf"` |
| `console.fontSize` | 14 | | the console's text height in pixels at the 720x400 window (6..64); it grows with the window |
| `dev.mode` | false | `--dev` | developer mode, for making mods (SDL host; [below](#developer-mode-sdl-host)): the inspector (F9) and the console's `rule` and `reload`; the launcher's Mods tab has its box; not part of the original, and the game plays the same unless `rule` is used |

### `display.hdPack`

A folder with one PNG per picture of the game it replaces, named after the picture's asset name (the scheme of
`IndexedImage.AssetName`) plus `.png`, `\` and `/` as folders and `:` as `_`, in any letter case:
`PICS/STARTSCR.PIC.png`, `COMMONSP.IMG#12.png`, `F01C.CAT/F01WKSW.IMC#3.5.png`, `dropcap_D.png`. An optional
`pack.json` names other files: `{ "assets": { "PICS\\STARTSCR.PIC": "title.png" } }` (paths relative to the pack).
A picture is stretched over the original's rectangle, so any size works (a multiple of the original keeps its
proportions); it shows only where the original picture is still seen, so menus, text and anything drawn over it stay as
they are. A replaced picture fades, greys or lightens with the original (the card's option fade); colour cycling and
recoloured figures do not change a replacement yet. Problems (a
missing folder, a broken PNG) are reported on the console and the original pictures are kept. The headless host takes
the same key from `--settings`, or the step `hdpack:<folder>`, and then also saves `<name>.hd.png` for each shot
(and `<name>.assets.txt`, the asset names on that screen). The guide for pack makers: [PACKS.md](PACKS.md).

### `display.filter`

How the SDL host draws the game's 320x200 picture on the window; the picture keeps its place and shape (the window size,
fullscreen and the black borders are as without a filter). In the game **Ctrl+F11** goes to the next filter for the
rest of the run (the setting in the file stays; the original never reads F11, so the game loses no key).

| Name | Launcher | Picture |
|---|---|---|
| `sharp` (default) | Sharp | each window pixel takes the nearest game pixel: hard pixels, as always; at sizes that are not whole multiples of 320x200 some columns and rows are one window pixel wider than others |
| `even` | Even | "sharp bilinear": the picture is enlarged by whole numbers with hard pixels, then smoothly to the window, so every game pixel is the same size and only the edges between pixels blend over one window pixel; at whole multiples it is the same as `sharp`. `smooth`, its earlier name, is still read |
| `soft` | Soft | as a 1992 VGA monitor drew it: each pixel a soft beam, wider across than down (Gaussian spreads 0.68 and 0.32 of a game pixel), so the game's dithering blends into the colours it stands for; the beam blends only near colours (within 0.4 of each other), so text, outlines and figures keep their edges and stay readable |
| `softcrt` | Soft CRT | `soft` with the scanlines and mask of `crt`: the softer CRT look |
| `hq` | HQ | pixel-art smoothing: where a staircase edge passes the corner of a pixel (the two pixels beside the corner and the one across it share another colour, and the staircase goes on), the corner is cut along the line through the middles of its sides, so diagonals and outlines are rounded; checkerboard dithering, straight edges, rectangle corners and lone pixels stay as they are (a rule in the spirit of the xBR level-1 filters, written for this project) |
| `crt` | CRT | as `even`, with scanlines between the picture's 200 lines and a light red/green/blue aperture mask, as on a VGA monitor, and part of the lost brightness given back. The scanlines fade out where a line is under three window pixels tall |
| `crtplus` | CRT+ | a richer CRT: each line a beam that grows taller with its brightness, a stronger aperture mask, and a slight glow (the picture blurred wide and added over it) |

With `display.crtCurvature` true the CRT kinds' picture is slightly curved, as a tube's (its corners black).

Only the picture shown in the window changes: the game, its timing, the screenshots (F12), the problem reports and
the frames the headless host and the oracles record are made before the filter and are the same with every filter. The
text screen of the program start keeps its sharp look. With an HD pack, the game's own pixels (the frame and the overlay
drawn over the replacements) go through the filter, the replacement pictures are drawn smoothly as before, and the CRT
kinds' scanlines and mask lie over everything, replacements included (the frame is drawn into a window-size texture first;
`crtplus` then draws its beams from that texture at the game's 320x200 grid, so a replacement's finer detail goes into the
beams as the game's pixels do).

How it is drawn: when a filter other than `sharp` is set as the program starts, the window opens on SDL's GPU renderer, and
a pixel shader of this project (`src/Darklands.Host.Sdl/Shaders/picture.frag.hlsl`, compiled by
`tools/shaders/build_shaders.py` to DXIL for Direct3D 12 on Windows and to SPIR-V for Vulkan on Linux and the Steam Deck)
draws the filter in one pass. As the window opens, one colour is drawn through the shader with every filter and read back.
Where that renderer cannot start or the shader does not draw (no Direct3D 12 or Vulkan, a driver that refuses it), or when a
filter is chosen in the game with Ctrl+F11 on another renderer, the filters are drawn with render targets and blend modes
instead: `even` and `crt` as the shader draws them (without the curvature; on SDL's software renderer the CRT is a little
darker), `soft` and `hq` as `even`, `softcrt` and `crtplus` as `crt`, and the log says so. The log also says which way is
used ("Picture filters: shaders on SDL's gpu renderer (vulkan)"). Every filter has a reference drawn on the CPU
(`PictureFilterReference`), and the shader is tested against it on Direct3D 12 and on Vulkan.

### `display.modPictures`

A mod may give its cards pictures of its own, PNG files of any size ([MODS.md](MODS.md#pictures-picture-of-the-mods-own)).
The game always makes a 320x200 picture in its 256 colours from such a file: that one is faded and greyed as the game's
own, and the replay, problem reports and the frames of the headless host see it. With `full` (the default; "Mod
pictures: Full" on the launcher's Advanced tab) the mod's file itself is drawn over it at the window's resolution, as a
picture pack's pictures are; with `matched` only the 320x200 picture shows, in the look of the game's own cards. A
picture pack that replaces the mod's picture by its name wins in both. Without a mod nothing changes. It takes effect at
the next start.

### `sound.audioPack`

A folder of `.ogg` or `.wav` files named after the game's pieces of music and battle effects (`travel-1.ogg`,
`battle-death.wav`, the catalogue in [PACKS.md](PACKS.md)), with an optional `audio.json`. The game's own sound drivers
keep running underneath, muted while a replacement plays, so the game's timing does not change. Problems (a missing
folder, an unknown name, a file that cannot be read) are reported on the console and the game's own sound plays there.
The headless host takes the same key from `--settings`, the environment variable, or the step `audiopack:<folder>`.

### `sound.configDrk`

An object `{ "card", "port", "irq", "dma" }`, each field optional. The four values stand for the four
16-bit words of CONFIG.DRK and are applied as if the file held them: a field left out keeps the real
file's word (without a CONFIG.DRK: card 0, port 220h, IRQ 7, DMA 1). The game's start-up, the choice of
driver files and the sound resources all read these words, so the override has exactly the effect of
editing CONFIG.DRK, without touching the game folder.

`card` is the install program's number or a name:

| Number | Name | Driver letter | Card |
|---|---|---|---|
| 0 | `adlib` | a | AdLib |
| 1 | `covox` | a | Covox Sound Master |
| 2 | `sb` | a | Sound Blaster |
| 3 | `sbpro` | a | Sound Blaster Pro |
| 4 | `sbpro2` | p | Sound Blaster Pro 2 |
| 5, 6 | `pas`, `pas16` | p | Pro Audio Spectrum (16) |
| 7 | `roland`, `mt32`, `cm32l` | r | Roland MT-32 / LAPC-I |
| 127 | `speaker` | i | PC speaker |
| other | `none` (65535) | n | no sound driver |

`port`, `irq` and `dma` are numbers, or text such as `"0x220"` / `"220h"`, from 0 to 65535. The driver
files are `<letter>SOUND.DLC` / `.DLB` in the game folder. `sound.card` (when not `config`) then picks the
emulation among them, taking port, IRQ and DMA from these words.

### Sound diagnostics (SDL host, environment only)

* `DARKLANDS_AUDIO_TRACE=<file>`: each call of the game to the sound (`call music 0E at <tick> …`), each
  number the drivers carry out (`request <tick> <frame> <number>`) and every MIDI byte the Roland driver
  sends (`midi …`), in the headless host's trace format.
* `DARKLANDS_AUDIO_RECORD=<file>`: exactly what the audio device is given, raw 16-bit little-endian
  stereo at 44,100 Hz.

Music is played only where the original plays it: a card starts its piece when it is shown (the
districts, the inn, the city outskirts …). The main street fades the music out (piece 6), and loading a
game plays nothing until such a card comes.

## Finding the game (SDL host)

When no game folder is set, the program looks, in this order, without scanning any disk: its own folder and the folder
above it; GOG's registration of Darklands (product 1207658972); Steam's libraries (app 327930); Windows' list of
installed programs (an entry named Darklands); then `C:\GOG Games\Darklands`, GOG Galaxy's and Steam's default folders, and
`DARKLAND`, `Darklands`, `Games\Darklands`, `GOG Games\Darklands` at the root of each fixed drive. A folder counts when it,
or its `DARKLAND` subfolder, holds `DARKLAND.EXE`. The folder found is written into the settings file's `gameFolder`, so
the next start goes straight there and the choice can be seen and changed.

When nothing is found, or the folder named does not hold the game, the launcher comes up (below) to ask for it. With
`--no-launcher` the program ends instead, with a message on the console.

## Launcher (SDL host)

The launcher is the settings screen shown before the game: the game folder, the window size, fullscreen, the picture
filter (its "Picture" row beside Fullscreen: Sharp, Even, Soft, Soft CRT, HQ, CRT, CRT+; ←/→ or Enter; while the row is
chosen or under the pointer, a preview over the left card shows a piece of one of your game's card pictures, the dragon over
the burning village, through that filter, about as the game window will show it, CRT curvature included when the settings
file sets it; the previews are drawn on the processor in the background from the launcher's first moment and kept, so
stepping through the filters never waits; nothing of the game is stored for them; without a game folder they show a
pattern drawn by the program), the HD pack,
the audio pack (both: None, the packs in a `packs` folder, or a folder browsed for or dropped; [PACKS.md](PACKS.md)),
the sound card and the Roland ROM folder (MT-32 and/or CM-32L; with a sound test: ten seconds of the game's music through the drivers the game
will use) and the start-up screen and opening animation. Its settings are on two tabs: **General** (the game folder, the
display, the sound card with its sound test, the packs) and **Advanced** (the Roland ROM folder, the SoundFont, the
start-up, the Interface switch, the rules, and "Mod pictures: Full / Matched", how a mod's own card pictures are shown); a click on a tab or Ctrl+Tab opens the other, and Tab or the arrows go on from one tab's rows into the other's.
Its window has no title bar: the painting fills it, a drag on the painting (or on the panels' bare parchment) moves it, its
edges resize it, and its own buttons at the top-right corner minimise and close it (Alt+F4 and Esc close it too; no
minimise button when the window fills the screen, as in the Steam Deck's Game Mode). The game's window, after Play, has
its frame again. Beside them: the release notes (`RELEASE_NOTES.md` next to the
program, copied there by the build from `releases/<version>/release-notes.md` when that is there), a link to the version's
page on GitHub (the only place the notes are when the file is missing), and a word on the project. It comes up:

* on the first run (no settings file was found);
* when the game cannot be found;
* when the game could not start (a damaged HD pack, a missing file …), with the reason;
* when started through `Walpurgis Launcher.exe` (Linux: `Walpurgis-Launcher`), the small program beside `Walpurgis.exe`
  that starts it with `--setup`; its Play starts the game;
* with `--setup`, or while **Shift** is held as the program starts;

`--no-launcher` turns it off. The game folder can be chosen with **Change…** (Windows' folder dialog; on other systems
Change… lets you type it), typed or pasted (Ctrl+V), dropped on the window, or chosen among the folders found with ←/→.
The Roland ROM folder is chosen the same way on its row on Advanced (Enter or its Change… opens the dialog) or by dropping the folder
with the ROM files on the window. The HD pack, the audio pack and the SoundFont rows: ←/→ (or a click on their ‹ ›) go
through the choices, Enter or the row's **Browse…** opens the system's dialog, and a dropped folder or `.sf2` file is
taken; a click on the row itself only chooses it. Under each folder and pack a line says what was found or what is wrong;
the pointer resting on a row, its line or a button (or the keyboard choosing it) shows a tooltip with the problem in full and
what it does. A notice over the buttons shows only while there is something to tell: why the game could not start, what
an action did. Rows and buttons light up under the pointer, and softly when chosen with the keyboard. The window can be made larger or
smaller, down to 960 x 540. **Play** and **Save and quit** write
the changed keys into the settings file, keeping its comments and everything else; closing the window or Esc saves as
well. A setting the command line or an environment variable overrides is shown but cannot be changed there (its
explanation says what sets it).

The launcher is its own project, `Darklands.Launcher`, which references `Darklands.Platform` only and draws into its own
pixels; the SDL host gives it the window (`SdlLauncherSurface`) and its services (`LauncherHost`). Another launcher fits
in by implementing `ILauncher`.

## The settings screen in the game (SDL host)

**Alt-T** opens the settings screen over the game, and so does the last line of the Game menu (F10, or the right button:
"Settings"), in both interfaces. The line comes after the 1992 lines, so none of them moves: the menu is one row taller, Down
from Quit to DOS reaches it. (The original never reads Alt-T: its Alt keys are
Q, O, P, S, D, F, L, C and M.) The game stands still while it is open: its clock, the music and sound, the
held keys; nothing of the game runs, and it goes on where it was when the screen closes. It is drawn in the game's own style
(the card window's rope frame on parchment, the game's fonts) over the game darkened, so it scales and filters like the game,
and a language pack translates its words (the Workshop lists them under the screen "Settings").

| Row | Key | Takes effect |
|---|---|---|
| Picture | `display.filter` | at once (as Ctrl-F11) |
| Window size | `display.scale` / `display.resolution` | at once |
| Full screen | `display.fullscreen` | at once |
| CRT curvature | `display.crtCurvature` | at once |
| Interface | `interface.mode` | at once (a screen picks it up when it next opens) |
| Rules for this game | none (not a file setting) | the game being played, after one question: a copy of the game is kept in `SAVES\rules-copies`, the game is switched and saved again as a new file; not in a battle ([ORIGINAL-VS-FIXED.md](ORIGINAL-VS-FIXED.md#changing-the-rules-of-a-game-you-are-playing)) |
| Rules for new games | `rules.preset` | for the next new game: a game being played keeps its rules until you switch it with the row above |
| Language, Fonts | `text.languagePack`, `text.fontPack` | at the next start |
| Sound card, Roland ROMs, Sound pack, SoundFont | `sound.card`, `sound.mt32Roms`, `sound.audioPack`, `sound.soundFont` | at the next start |
| Clean drawing | `display.cleanDrawing` | at once |

↑/↓ choose a row, ←/→ (Enter, Space, or a click on the row) change it; Esc, Alt-T or Close closes the screen. The note at
the foot says when the row's change takes effect. Every change is written to the settings file at once with the launcher's
keys, keeping its comments, so the launcher and the game always agree. The packs offered are those of the `packs` folders
(as on the launcher); a folder elsewhere is chosen on the launcher. A row the command line or an environment variable sets is
shown but cannot change (its note says what sets it).

The screen is the first view of the view registry (the 1.2 grounds of the modular interface): its rows are a list slot and
its Close button an area slot (`Darklands.Presentation.Views.SettingsLayout`), drawn and hit-tested from the same entries.

## Mouse (SDL host)

The system's mouse pointer is hidden over the window: the game draws its own (the gauntlet, the battle's hand) at the game
pixel under it, in any window size or fullscreen (`MouseMappingTests`). The game's pointer starts at the middle of the screen,
where the original's mouse reset puts it, until the mouse first moves over the window. When the game moves the pointer
itself (the cursor keys, a menu's default line) the system's pointer is moved with it.

While the mouse is outside the window the game's pointer is not drawn, and it comes back where the mouse enters the window
again (a host addition, not the original's: under DOS the mouse never leaves the screen). Only the picture changes: the game
keeps reading the mouse where it last was over the window, so nothing in the game and none of its random numbers depend on
it. With a button held the window still receives the mouse's moves outside it; the pointer stays hidden there too. The
headless host and the oracle tools always draw the pointer.

### The mouse wheel

Part of the Comfort interface (since 1.2; Classic leaves the wheel as the original, which has none): the wheel moves the selection as ↑ / ↓ do, as DOSBox-X maps it: a notch away from you is
one press of ↑, towards you one of ↓. It does so only where these keys move a selection: the card menus and their item and saint
boxes, the character sheet's open lists and pack, the shop, barter and loot lists, the load list, the camp, the inn's roster, the
alchemy list, the character creation menus and the menu bar's pull-downs in its keyboard mode. Everywhere else (the map, a battle, a
card's text, a message box, the character sheet with no list open, where ↑ / ↓ move the frame between the boxes) the wheel does
nothing. The game reads each notch as the key itself, a press and release a player could have made; nothing else changes. The
screens say whether a selection is up (`GameUi.SelectionList`), the window turns the wheel into the keys (`IInput.SelectionListActive`).
It has no row of its own on the launcher or the settings screen: the Interface row turns it on and off. The older key
`input.mouseWheel` (`false`) and `--no-mouse-wheel` (for one run) are still read and keep it off with Comfort too.

### Card menu keys

The original's card menus take ↑ / ↓ only while the pointer is over one of the menu's lines; elsewhere it drops them, and so
drops the wheel's notches too. With the Comfort interface (since 1.2), ↑ / ↓ put the pointer on the line they name, wherever
it is (from no highlight ↓ the first line, ↑ the last),
just past the end of the menu's widest line so the hand covers none of the words (since 1.2.0, GitHub issue 11), which the
menu then lights as it does for the mouse; and
the digits 1..9 choose the line of that number as a click on it does (in an item or saint box, the box's lines). An item or
saint line (a potion, a saint to call upon) opens its box as the mouse does, and the keys reach it (since 1.2.0): ↓ onto the
line opens the box, ↓ again lights its first entry and ↑ / ↓ go round its entries; ← leaves the box for the next line of the
menu, and ↑ with no entry lit for the line above. The hand waits in the box's top corner and then at its right edge, so it
covers none of the box's words nor the menu's. Reported and fixed by senner007 ([#15](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/15)).
The hand keeps these places also once the party has been on the map: the original draws the hand 5 pixels left of the
pointer from then on, and the game now draws it at the pointer again once the map is left, in every interface and rule set
([FIXED.md](FIXED.md), reported by senner007, [#11](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/11)). Everything is made of a player's own moves and clicks ([COMMANDS.md](COMMANDS.md)),
so the game plays the same. It has no row of its own on the launcher or the settings screen: the Interface row turns it on and
off. The older key `input.cardMenuKeys` (`false`) and `--no-card-menu-keys` (for one run) are still read and keep it off with
Comfort too.

### The rules preset

What the game decides: `rules.preset` is `"fixed"` (the default), `"original"` or `"restored"`; the launcher shows it on its
Advanced tab ("Rules: Original / Fixed / Restored", the arrow keys go round the three) and the settings screen (Alt-T) on its
row **Rules for new games**; `--rules fixed` (or `original`, `restored`) sets it for one run; another value in the file is reported and the
default kept, on the command line it is an error. **Fixed** is the original game with its gameplay bugs fixed, each behind its
own switch ([faithfulness/SWITCHES.md](faithfulness/SWITCHES.md)); [FIXED.md](FIXED.md) says in a line each what they
change. **Original** is the original game's rules, its bugs included. **Restored** (since 1.2) is Fixed and every restored
item together: content the original holds but never lets the player reach ([RESTORED.md](RESTORED.md) lists each, with its
page); the items are not chosen one by one. The Hussite band on the road is built but held out of 1.2's Restored (its war
never ends). All three fix the bugs that damage saved games (or end the program) and plain
display glitches.

The preset applies to **new games only**. A saved game keeps the rules it was started with: a game whose rules are not
Original keeps a small record of them inside its `.SAV`, in bytes the original game reads and ignores
([SAVES.md](SAVES.md#the-rules-record)), so the original game still loads it and a game without mods is one file. A game saved with Fixed (or Restored) records the preset's name, so it follows that preset in later versions: every gameplay fix a later version adds applies to it too, except any switch the record names as set by hand. A saved
game without such a record (the original's, one made before 1.2, a slot the original game saved over, an Original game's)
loads as Original, also when Fixed is chosen now (with Fixed or Restored chosen, a notice says once where to switch it). A record that cannot be read (a damaged file) loads as Original,
and a notice says so. A Restored game records Restored and loads back as Restored, whatever is chosen now. When a loaded game
recorded rules that differ from the preset chosen now (a Fixed game loaded with Original chosen, a Restored game loaded with
Fixed chosen), a notice says so once and where to switch it ("This game plays with the Restored rules. To switch it to Fixed, press Alt+T, then Rules for this game."; a program without the settings screen says only "This game keeps the rules it was started with: Restored."). The settings
screen's row **Rules for this game** switches the game being played to any of the three presets, between battles ([ORIGINAL-VS-FIXED.md](ORIGINAL-VS-FIXED.md#changing-the-rules-of-a-game-you-are-playing)): it asks once, keeps a copy of the game in `SAVES\rules-copies`, and saves the game again as a new file; nothing of it goes to the settings file. The
replays, the comparisons with the original and the headless host play the faithful game, whatever this key says.

A third preset, **Restored**, is Fixed plus the four restorations (the content the 1992 game holds but never offers:
[RESTORED.md](RESTORED.md)), all on together.

### The Interface switch

One of the three switches of the restoration (Rules: what the game decides; Presentation: what is seen and heard; Interface: how
the same orders are given). `interface.mode` is `"comfort"` (the default) or `"classic"`; the launcher shows it on its Advanced
tab ("Interface: Comfort / Classic", beside "Rules") and the settings screen (Alt-T); `--interface classic` (or `comfort`) sets it
for one run. **Classic** keeps the 1992 interface; the replays and the comparisons with the original game play Classic.
**Comfort** turns on
the comfort features, which change how orders are given and what a screen shows of them, never what the game decides (the saved
games are the same, and the original game loads them):

* **The saved games' list** (the load screen, Alt-L): every saved game on one line, the newest first. The buttons are narrowed
  to short labels ("Load Game", "Delete Game", "Main Menu", whose M works as well as R; a translation keeps its own labels and the
  buttons narrow only as far as they allow), and the list box is widened to them, fifteen rows instead of nine. A line holds the
  game's comment and, in one column at the right, the real date and time it was saved ("21 Nov 19:23": the file's time on this
  computer; the saved game itself holds only the game's date). Under the buttons, the highlighted game's place, the game's date
  and hour, and the whole real date ("Saved on 2026-11-21 19:23"). The keys, the scrolling, the highlight, the mouse and loading
  are the original's. A comment too long for its line is cut before the date column.
* **The mouse wheel** in the menus and lists, and **the card menu keys** (↑ / ↓ wherever the pointer is, 1..9 choose a line):
  above. Until 1.2 they were settings of their own.
* **Walking on** (the overland map): tap a direction key twice (two presses within 0.35 s, the key let go in between), or press
  it once with Shift, and the party walks on that way without the key held. It walks by the map's own command, the key a player
  would press, one a pass ([COMMANDS.md](COMMANDS.md)), so the rules, the time and the encounters are those of a held key. A
  direction key steers it (since 1.2, pull request 6 by senner007): the opposite key turns the walk around, a diagonal turns it
  that way, and the walk goes on without stopping. It
  stops at any other key (5, for example) or a click (which then does what it always does), at a step that does not walk on (blocked ground, a
  city or place reached, an encounter, a card or event), at a message on the map, and at the map's edge; it goes on through
  nightfall, and past an encounter roll that brings nothing (the map shows nothing then either). In the
  original the map's keys are only the plain direction keys (with or without Shift the BIOS gives the same codes, and its
  keyboard handler ignores Shift), so Shift with a direction did nothing of its own there. A recording of it (the keys, their
  presses and releases, the clock) plays back the same walk.

* **Shift with an arrow in a battle** (since 1.2, GitHub issue 13): it scrolls the view and leaves the pointer and the order
  cursor where they are, as Shift with the pointer at an edge does. In the original the held arrow moves the pointer as well, so
  the order cursor follows it onto another square (often one it cannot go to, which buzzes), and letting the key go clicks there.

* **The members' sheets from the trade pages** (since 1.2, GitHub issue 9): at a merchant's barter and at the inn's item store,
  F1 to F5 open a member's sheet, as a click on the party column does (the original opens them only with the click); Esc comes
  back to the page.
* **The members' sheets from the loot page** (since 1.2, GitHub issue 10): when the party shares out what it found, a click on
  the party column or F1 to F5 open a member's sheet, so you can see who can carry what before you take it (the original has no way
  to open a sheet there); Esc comes back to the loot.
* **Equipped items marked in the pack lists** (since 1.2, GitHub issue 4): at the barter, the item store and the loot page, an
  asterisk in the margin before a line shows a stack the member has equipped (its item and quality are those of the weapon, missile
  weapon, armour or shield the member uses), so that one key pressed too often does not sell or put away a worn item unseen. The lines
  do not move, and the mark only shows: selling the last of a worn item still takes it off, as in the original, which marks nothing.
  The character sheet's Pack list marks them the same way, so the sign means one thing everywhere (its Equipment box names the worn
  items but not which pack line, of two of a kind, is the one worn).
* **Reordering the Pack with the keys** (since 1.2, proposed by senner007, GitHub issue 18): on a character sheet with the
  Pack open, Shift+↑ / Shift+↓ move the lit item one line up or down, as dragging it does, and the highlight goes with it; the
  list scrolls when the item leaves the page. At the first item Shift+↑, and at the last Shift+↓, do nothing. In the original
  (and with Classic) Shift with an arrow is the plain arrow: the BIOS gives the same key, and the highlight moves alone.
* **Party creation** (since 1.2, GitHub issue 17): in the menu where characters are created and the party is put together,
  Delete from the Party and Kill Character stand right under Add to the Party (their keys and hot letters are unchanged);
  the commands that would do nothing are greyed (Add when the highlighted character is already in the party or the party is
  full; Heraldry, Select Character Image and the three colours until the character is in the party), and pressed they still
  do nothing, as in the original; ← and → do nothing (the original moves the highlight up with either). The inn's roster is
  unchanged. Reported by senner007 ([#17](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/17)).

`interface` is a section so that a feature could have its own key beside `mode`; there is none.

### Keys on other layouts

The game takes the characters your keyboard layout prints, as DOS did with its keyboard driver: on AZERTY Shift with the `=` key is
`+`, the `6` key is `-` and Shift with the top row gives the digits; on QWERTZ `+` is its own key. The keypad's `+` and `-` work on
every layout. In the character generator a right click on an attribute or skill row lowers it, as a left click raises it (the first
click selects the row); the 1992 game had no right click there.

## Developer console (SDL host)

**F11** opens and closes it (Esc also closes it). F11 is free: the original reads the keyboard through
the old BIOS call, which never reports F11 or F12, so the game loses no key. While the console is open
the game receives no keys or clicks; it is drawn over the window, outside the game's 320x200 picture,
in a TrueType font at the window's own resolution. Typing follows the keyboard layout (QWERTY, AZERTY ...).

Keys: Enter runs the line, Up / Down recall earlier commands, Left / Right / Home / End / Backspace / Delete
edit, PgUp / PgDn or the mouse wheel scroll.

Commands (`help` lists them, `help <command>` shows one):

| Command | What it does |
|---|---|
| `show time\|place\|party\|money\|state` | the date, the place and its reputation, the members' attributes, the purse |
| `time set <hour>` / `time advance <hours>` | sets the hour, or lets hours pass by the game's own time rules |
| `date set <month 1..12> <day> [year]` | sets the date |
| `money add\|set <florins> [groschen] [pfennigs]` | changes the purse |
| `reputation set <value>` | the party's reputation in the current place |
| `character <slot\|all> <attribute\|skill> <value>` | sets an attribute (raising its maximum if needed) or a skill |
| `prisoner <slot>` | the member is held in the current city's prison, as when the party leaves a city fight without them |
| `quests active\|resolved\|all` | the game's quests and where each is, seen from here |
| `heal [slot\|all]` | endurance and strength back to their maximums |
| `saint grant\|remove <slot\|all> <number>` | a saint known or forgotten |
| `item find <text>` / `item grant <slot\|all> <code> [quality] [count]` | finds item codes; puts items in packs |
| `music on\|off` | the game's music option (as Alt-M) |
| `report [text]` | makes a problem report (a zip) and opens its folder and the issue form; nothing is sent ([REPORTING.md](REPORTING.md)) |
| `clear` | empties the console |

The commands change the game being played between two frames; a screen shows a change the next time it
draws. The headless host runs the same commands with the step `console:<command>`.

In a developer build (a Debug build, or any build with `-p:DevTools=true`; never a player's release) the headless host also
takes `inspect:<x>,<y>`: it prints what drew that pixel of the last frame (the asset and its own pixel, the palette index) and
the number of steps taken before it. It only reads the frame. The window has the same inspector in developer mode (below).

## Developer mode (SDL host)

Since 1.3, for making mods ([MODS.md](MODS.md#developer-mode)): the box **Developer mode (for making mods)** on the launcher's Mods
tab, the setting `dev.mode`, or `--dev`. Off by default; with it off the game is as players have it. With it on:

* **The inspector.** Hold **F9** to see what drew the pixel under the pointer (the pixel framed): the asset and its own pixel, the
  palette index, the text a letter belongs to (the key of the original's string it was drawn from, its arguments, and the widest it
  was drawn) and, on a card, the card, its text block and the option line under the point. **Ctrl+F9** pins the box to that pixel
  and puts its lines on the clipboard; Ctrl+F9 again lets it go. F9 is then the inspector's, not the game's (the game has no use
  for it). It only reads the frame.
* **`reload`** in the console (F11): reads the packs and the played mods' pictures, sound, language and fonts again from their
  folders, so a change to a cosmetic mod shows without restarting. The screens show it as they draw again; a sound already playing
  ends as it was. A gameplay mod's cards, records and texts are read at the start only: `reload` says to restart for them.
* **`rule <switch id> on|off`** in the console: sets one gameplay switch of the game being played by hand
  ([SWITCHES.md](faithfulness/SWITCHES.md) lists the ids; `rule` alone lists the switches set by hand, `rule <id>` shows one).
  The game then plays as **Custom** ("Custom (Fixed, 1 switch set by hand)" in the log and the notices, "Custom (Fixed)"
  in the settings screen's row Rules for this game, whose note says how many), and its
  saves record the switch as set by hand ([SAVES.md](SAVES.md#the-rules-record)). The data-safety fixes and the drawing fixes
  cannot be set by hand: every game keeps them.

The session log and a problem report say whether developer mode was on (`Developer mode: on`).

## Logs and reports folders

Beside the settings file (or, when that folder cannot be written, in `%APPDATA%\Walpurgis`) the program keeps a `logs`
folder (one `walpurgis-<date>-<time>.log` per run, the newest 5) and a `reports` folder (the report zips, the newest 10);
`logs\session` holds the helper files of the reports (the last frame, the copy of the saved game last loaded). Nothing in them
is sent anywhere; see [REPORTING.md](REPORTING.md).

## Example

```jsonc
{
  "gameFolder": "C:/GOG Games/Darklands",
  "display": { "scale": 2 },
  "sound": {
    "card": "config",
    "configDrk": { "card": "sbpro2", "port": "0x220", "irq": 7, "dma": 1 },
  },
  "startup": { "intro": false, "commandLine": ["-Q"] },
  "interface": { "mode": "classic" },
}
```
