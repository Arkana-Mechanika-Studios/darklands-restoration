# Picture and sound packs

A pack changes what the game looks or sounds like, never what it does: the game makes the same decisions, draws
the same random numbers and keeps the same timing with or without one. There are two kinds, and one folder can hold
both:

* a **picture pack** (HD pack): PNG files that replace the game's pictures and sprites;
* a **sound pack** (audio pack): OGG, WAV or MIDI (`.mid`) files that replace pieces of music and battle effects.

Packs are not part of the original game. With no pack set, the game looks and sounds exactly as before.

| | Picture pack | Sound pack |
|---|---|---|
| settings key ([SETTINGS.md](SETTINGS.md)) | `display.hdPack` | `sound.audioPack` |
| command line | `--hd-pack <folder>` | `--audio-pack <folder>`, `--soundfont <file>` |
| environment | | `DARKLANDS_AUDIO_PACK` |
| launcher | "HD pack" row | "Audio pack" and "SoundFont" rows |
| files | `*.png`, named after the asset | `*.ogg`, `*.wav`, `*.mid`, named after the cue (catalogue below) |
| manifest (optional) | `pack.json` | `audio.json` |
| headless step | `hdpack:<folder>` | `audiopack:<folder>`, `soundfont:<file>` |

Problems (a missing folder, an unknown name, a broken file) are written to the console at the start; whatever cannot
be used keeps the game's own picture or sound.

### The release's folders

```text
Walpurgis/
  Walpurgis.exe, Walpurgis Launcher.exe, …   (the program; on Linux Walpurgis, Walpurgis-Launcher, Walpurgis.png
                                                  and install-desktop-entries, which adds the game and the Workshop to the
                                                  desktop's menu)
  LICENSE, THIRD_PARTY_NOTICES.md, OFL.txt
  docs/            SETTINGS, PACKS (this guide), MODS, REPORTING
  packs/
    fonts/         hd-fonts (comes with the release)
    languages/     translations (yours; empty but for a README)
    audio/         sound packs (yours; empty but for a README)
  mods/            mods (yours; empty but for a README; a mod is played only when named)
  SOUNDFONT/, MT32_ROMS/
  Workshop/        the Walpurgis Workshop, if you downloaded it: WalpurgisWorkshop.exe, its guides in Workshop/docs,
                   and a read-only shelf of examples in Workshop/examples: example-audio-pack,
                   example-mod-wayside-shrine, sample-languages (the translation samples)
```

Everything you make or use lives in the game's folders (`packs\...`, `mods`); `Workshop\examples` is a shelf to copy
from, never changed. Since 1.1 the example sound pack and the example mod come with the Workshop, no longer in the game's
`packs` and `mods` folders; a 1.0 install keeps the copies it has.

Keep a zip of every pack you make (the Workshop's **… › Export texts…**, or zip its folder): deleting the game's folder deletes the packs in it. Unpacking a new version of the game over the old one leaves `packs\languages` (and your other packs and mods) alone.

The Workshop (the translators' and modders' editor) is a download of its own whose archive holds the `Workshop` folder:
unzip it into the `Walpurgis` folder and it lands there, finding the game one folder up.

### Choosing a pack in the launcher

Put each pack in a folder of its own inside a `packs` folder, in the subfolder of its kind (`packs/fonts`,
`packs/languages`, `packs/audio`; a picture pack, or any pack, may also sit straight in `packs`, as in release 1.0): next
to the program (the release's packs are there), in the game folder, or next to the game folder. The launcher's "HD pack" and "Audio pack" rows then go through None and
the packs found with ← and →; Enter (or a click) browses for a folder anywhere else, and a pack's folder dropped on the
launcher window is taken as the pack of each kind it holds. The row shows the pack's name, marked (!) when it cannot be
read as one; with the row chosen, the help line says how many pictures or sounds it replaces and whether its `audio.json` was read,
or what is wrong with it. None turns the pack off. The choice is written into the settings file (`display.hdPack`,
`sound.audioPack`); a pack given on the command line or by `DARKLANDS_AUDIO_PACK` is shown but cannot be changed there.
The launcher's "how to make a pack" link opens this guide.

### Several packs at once: packs as mods

Since 1.3 a pack folder put in a `mods` folder is also a mod: a **cosmetic** one (it changes nothing the game decides and
never marks a saved game), named by its folder, ticked and ordered on the launcher's **Mods** tab
([MODS.md](MODS.md#packs-as-mods)). Pictures and sound stack there: the pack chosen on the Advanced tab first, then each
ticked pack and mod in its order, the later one winning a picture or a cue. Only one language and one set of fonts play at a
time: the pack chosen on the Advanced tab, else the last one ticked; any other is not played, and the Mods tab says why.

## Picture packs

### Names

A replacement is found by the asset's name plus `.png`, with `\` and `/` as folders and `:` written as `_`, in any
letter case:

* `PICS/STARTSCR.PIC.png`: a whole picture file;
* `COMMONSP.IMG#12.png`: image 12 of a bank;
* `F01C.CAT/F01WKSW.IMC#3.5.png`: a frame of a battle animation (frame, facing);
* `BC/CAVE.FLC@1A40.png`: a battlefield sprite (member and offset);
* `dropcap_D.png`: a drop capital of the card text;
* `mod_wayside-shrine_pictures_shrine.png`: a mod's own card picture, `mod:wayside-shrine/pictures/shrine.png` (since
  1.3, [MODS.md](MODS.md#pictures-picture-of-the-mods-own)); the pack's file wins over the mod's own large picture;
* `PICS/MAPICON2.PIC#r12c9.png`: a cut picture of the travel map, its sheet's name, `#r` its row and `c` its column (since
  1.3, [The travel map](#the-travel-map)).

To find the names on a screen, take a shot with the headless host and any pack (an empty folder is enough):

```text
Darklands.Host.Headless <game folder> <output folder> hdpack:<pack folder> wait:200 shot:start
```

Besides `start.png` it writes `start.hd.png` (the frame with the replacements, `hdscale:<n>` times 320x200, default 4)
and `start.assets.txt`, one line per asset on the screen: its name, its own size, the pixels it shows and `replaced`
when the pack has it.

### Pictures

A picture replaces the whole asset: it is stretched over the asset's rectangle, so any size works, and a whole
multiple of the original size (2x, 4x ...) keeps its proportions. It shows only where the original asset is still seen,
so text, menus, the pointer and anything drawn over it stay on top.

A replaced picture follows the palette: it fades, greys or lightens with the original (the card option fade). Not
yet: colour cycling, and sprites drawn in other colours (recoloured figures, markers) keep the replacement's own
colours.

### The travel map

Since 1.3 (decisions PACKS-Q2 to Q7, MAPTILES-Q1 and Q2). Display only: the game's own view of the map keeps the original's
numbers, so travel, encounters and saved games are the same with any pack.

| Asset | File | Meaning |
|---|---|---|
| terrain codes 1..15 | `PICS/MAPICONS.PIC#r<row>c<column>.png` | row = the code (1..15), column = the neighbour mask (0..15) |
| terrain codes 16..31 | `PICS/MAPICON2.PIC#r<row>c<column>.png` | row = the code - 16 (0..15), column = the neighbour mask |
| place icons (codes 50 and up) | `PICS/MAPICON2.PIC#r12c0.png` .. `#r12c15.png` | code 28's row: one picture serves both |
| party | `PICS/CHARICON.PIC#r<direction>c<frame>.png` | direction 0 standing, 1 north .. 8 north-west, 9 waiting; frame 0..7 |
| header | `PICS/MAPHEADA.PIC.png` | the strip above the map |
| clock | `PICS/MAPBRS00.PIC.png`, `03`, `06` .. `21` | one picture every three hours |

The neighbour mask adds 1 (the diagonal neighbour up-left continues the tile), 2 (up-right), 4 (down-left), 8 (down-right).
The whole sheets `PICS/MAPICONS.PIC.png` and `PICS/MAPICON2.PIC.png` are never drawn: a picture of a whole sheet does
nothing.

The map's pictures are drawn in the original's order (row by row, the party between the rows the 1992 game draws it
between), each with its own outline (its alpha), not cut to the original icon's pixels; an icon the pack does not
replace takes its place in that order in its own pixels. What is drawn over the map (the pointer, boxes, text) stays on
top.

`pack.json` may give the map's tile size and how its pictures follow the seasons:

```json
{ "map": { "tile": [32, 24], "rowStep": 8, "oddShift": 16, "party": [26, 26], "seasons": "files" } }
```

* `tile`: `[width, height]` of a cell on the 320x200 frame; any even width and any height divisible by 3, from 8x6 to
  260x184. Without it the map is the original's 16x12.
* `rowStep` (default a third of the height) and `oddShift` (default half the width): the rows' distance and the odd
  rows' shift, for unusual art only.
* `party`: `[width, height]` of the party sprite (default 13/16 of the width and 13/12 of the height, rounded).
* `seasons`: `"files"` (the default) or `"palette"`, see below.
* A bad value is reported on the console and the map stays 16x12; an unknown key is reported and ignored. Of several
  packs played at once, the last that has a valid `map` wins.
* With a bigger tile, an icon the pack does not replace shows the original scaled up; the console lists the icons that
  have no picture when the pack is loaded.
* A recording keeps the tile size (`map.geometry`), and its replay draws the map at it whether the pack is there or not:
  a click on the map points where it pointed when it was recorded.

Seasons. With `"seasons": "files"`, a picture is never recoloured; the pack may give season files beside the base picture
`<name>.png` (the summer look):

| File | When |
|---|---|
| `<name>.winter.png` | December to March |
| `<name>.spring.png` | April |
| `<name>.autumn1.png`, `.autumn2.png`, `.autumn3.png` | September from the 3rd, the 5th, the 7th |
| `<name>.autumn.png` | October, 1 and 2 November, and any autumn step without its own file |
| `<name>.autumn4.png`, `.autumn5.png`, `.autumn6.png` | November from the 3rd, the 4th, the 5th |

The game takes the step's file, else the season's, else the base (the same month and day the original's season palette
reads). With `"seasons": "palette"` the base picture follows the season's palette change by the colour fit, as other
replaced pictures follow a fade: for packs drawn in the original's colours.

### Travel art (optional)

Since 1.3 (an optional extra of the renderer, not part of the mod spec). A picture pack may add, beside its `pack.json`, a
`travel-art.json` that makes the travel map look more natural: **taller terrain pictures** with room above their cell
(trees, roofs and peaks keep their proportions) and a **traveller** drawn from an atlas of walking poses, moving smoothly,
drawn over the map with a soft ground shadow. It is presentation only: travel, encounters, the camera, clicks, saved games
and recordings are the same with it, without it, and with another style; a recording replays whether the art is there or
not. Nothing in `pack.json` changes, so the pack stays an ordinary picture pack (and an ordinary cosmetic mod).

```text
my-map-style/
  pack.json                 the standard pack.json ("map": { "tile": [32, 24] } ...)
  PICS/                     the standard pictures: 96x72 terrain (at 32x24), 78x78 party poses
  travel-art.json
  travel-art/
    PICS/                   the taller terrain pictures only, under the same file names as in PICS/ (96x96)
    traveller.png           the traveller's atlas
  CONTENTS.sha256           (a zip's packing list, as any mod's)
```

```json
{
  "version": 1,
  "terrain": { "directory": "travel-art/PICS", "footprintPx": [96, 72], "extraTopPx": 24 },
  "traveller": {
    "atlas": "travel-art/traveller.png", "cellPx": [112, 128], "columns": 32, "rows": 9,
    "footPx": [56, 105], "anchorIn13": [6.38, 9.44], "pixelsPerUnit": 8, "scalePermille": 735,
    "layer": "aboveTerrain", "shadow": true
  }
}
```

* `version`: 1. A file of another version is ignored whole (said on the console).
* `terrain` (optional): `directory` holds taller versions of pictures of `PICS/`, under the same file names (season files
  included: `MAPICONS.PIC#r9c0.winter.png`). Each is the standard picture's `footprintPx` with `extraTopPx` more rows on
  top: the bottom `footprintPx` rows sit exactly where the standard picture does, the rows above rise out of the cell.
  At 32x24 a 96x96 picture is drawn 32x32, raised 8 pixels of the 320x200 frame; at 16x12 16x16, raised 4. Only the map's
  terrain and place icons (`MAPICONS`, `MAPICON2`) are looked up; draw order, outlines (alpha), neighbour masks, roads,
  bridges and places are the standard ones. The folder must be inside the pack and not `PICS` itself.
* `traveller` (optional): an atlas of `columns` walking phases (one whole walk cycle; a multiple of 8, every
  `columns / 8`-th column is one of the original's eight frames) by 9 `rows`: row 0 standing (column 0), rows 1 to 8 the
  directions north to north-west as the party's rows. The original's waiting row (9) keeps its standard frames. Each cell
  is `cellPx`, the boots at `footPx` of the cell. The figure's boots stand at `anchorIn13` of the original 13x13 marker,
  scaled to `scalePermille` / 1000 of a marker drawn `pixelsPerUnit` atlas pixels to a marker pixel, both ways alike. For a
  marker `S` wide at `(X, Y)`: `z = scale * S / (13 * pixelsPerUnit)`, the cell's corner at
  `(X + ax * S / 13 - footX * z, Y + ay * S / 13 - footY * z)`, its size `(cellW * z, cellH * z)`. `layer` must be
  `"aboveTerrain"`: the traveller is drawn once after all the map's pictures (in front of trees and roofs), under what is
  drawn over the map (boxes, text, the pointer). `shadow`: whether the pack allows its ground shadow.
* The atlas is used only when every party pose the packs replace comes from the pack that carries it (a later pack that
  replaces any pose keeps the standard poses), for a square party rectangle and a pose the pack replaces.

Which picture gets a taller version (the fallback rules):

1. The standard picture is chosen as ever: the step's season file, else the season's, else the base; of several packs the
   later one wins a name.
2. Only **the pack that supplied that picture** is asked for a taller version, and only under **that very name**: a later
   pack's standard picture wins over an earlier pack's taller one; a winter picture never gets a summer or another pack's
   taller version; a later pack that replaces other names leaves the pairing alone.
3. The standard picture is drawn instead when the taller one is missing, cannot be read, does not measure
   `footprintPx` plus `extraTopPx`, the cell has another shape than the footprint (or the raise would not be a whole number
   of frame pixels), or the pack's seasons are `"palette"` (a taller picture has no own colours to follow the palette).
4. A broken part of `travel-art.json` (a bad path, a missing file, a bad number, an atlas of the wrong size) is said once on
   the console and only that part is left out; the other part, the pack, its geometry and its standard pictures work as
   before. A bad atlas never shows a second traveller: the standard poses are drawn.

**Known limit:** at the original's 16x12 tiles, the top of a taller picture whose cell lies just below the map's area is not
shown (the original's own drawing is kept exactly at that size); at bigger tiles (`map.tile`) it is.

The player chooses in the settings file ([SETTINGS.md](SETTINGS.md); all on by default; each acts only with a pack that carries travel art; none of them
is a game rule, goes into a saved game or into a recording):

| Setting | Command line | Off |
|---|---|---|
| `display.naturalTerrain` | `--no-natural-terrain` | the standard terrain pictures |
| `display.smoothTravel` | `--no-smooth-travel` | the standard eight frames in the original's order (trees may hide the party again) |
| `display.travellerShadow` | `--no-traveller-shadow` | no shadow |

The traveller follows the game's own position: it walks towards each position the game has committed, over about one
movement step (1/18.2 s), so it is at most one step behind, never ahead; on a stop it settles on the marker; it jumps with
the marker (a camera shift, a load, a long pause). Screenshots (F12) and headless shots draw the committed position.

**Builds without travel art** read such a pack as a plain picture pack: they show the standard `PICS/`
pictures and the original eight frames, do not read `travel-art.json`, and never draw the `travel-art/` pictures (their
names are no game picture's). They do count and load them (more memory, a higher picture count in the launcher).

A minimal working example (16x12, one taller tree and a 9x8-cell traveller, all written by hand) is
`docs/travel-art-example/`.

### Terrain layering (optional)

Since 1.3, off by default (`display.terrainLayering`, `--terrain-layering`; [SETTINGS.md](SETTINGS.md)). With taller
terrain pictures and the smooth traveller, the traveller is always drawn over the map's pictures (`"aboveTerrain"`), also when
it walks behind a tree, a ridge or a roof. A pack may add **foreground masks** for its taller pictures; with the setting on,
the part of a taller picture that stands in front of the traveller's boots is then drawn over the traveller and its shadow:

```text
my-map-style/
  travel-art.json           unchanged (version 1, "layer": "aboveTerrain")
  travel-art/
    PICS/                   the taller pictures
    foreground-v1.bin       their foreground masks (optional)
```

* For each taller picture that has one, a mask gives per picture pixel its **coverage** (0: not part of a foreground object; up
  to 255: wholly) and its **root row**, the picture row where that object meets the ground (a clump of trees, a peak, a group
  of roofs; ground, roads and fields have coverage 0). The traveller is behind a pixel when that row lies below the row of its
  boots on the picture, eased over seven rows of a 96-row picture (a taller picture's rows count in proportion: fourteen at 192
  rows); a picture drawn later over it (a road, a lower row's tree) takes the cover away by its own alpha.
* The file, version 1 (little-endian): `WPFGMASK`, version (uint16, 1), 0 (uint16), the number of masks (uint32); then for each
  mask the name's length (uint16) and the name (UTF-8: the taller picture's file inside the terrain directory, `/` between
  folders, with `.png`: `MAPICONS.PIC#r9c0.winter.png`), its width and height (uint16 each: the taller pictures' size, at most
  2048), the SHA-256 of the decoded picture it was made for (32 bytes: its pixels row by row, 4 bytes each in the order blue,
  green, red, alpha), the length of the packed data (uint32) and the data: raw DEFLATE of the `width * height` coverage bytes
  row by row, then the `width * height` root rows (uint16 each, 0 to the height).
* A mask belongs to one taller picture under its exact name, size and pixels: a season file's picture needs its own mask (a
  winter picture never takes the summer one's), and a mask is used only when the traveller drawn comes from the same pack. A
  picture changed in place keeps no foreground (said once on the console) until its mask is made again.
* Without the file, with the setting off, with `naturalTerrain` or `smoothTravel` off, or for the waiting pose (the original's
  own frames), the drawing is exactly as without terrain layering. A file of another version, too large (over 64 MB, or masks
  that would take over 128 MB unpacked), or broken is said once on the console and not used; a mask that does not fit its
  picture is left out alone (one line says how many); the taller pictures, the traveller, its shadow and the pack work as before
  either way. A mask is unpacked only when terrain layering first draws its picture.
* A peak or a roof may hide the traveller wholly for a moment while it walks, as a tree in front of it would. **A resting party
  fades into full view**: about half a second after its last step the cover starts to fade, and half a second later the
  traveller and its shadow are drawn whole; when it walks on, the cover comes back over the same half second. This runs on the
  window's own clock and changes nothing in the game (a headless shot, which has no clock, draws the cover as the masks say).

**Builds without terrain layering** never read `foreground-v1.bin` (it is no picture: the launcher does not count it) and draw the
pack as before. In a zip, list it in `CONTENTS.sha256` like every other file; the pack's content hash then changes, as with any
added file.

### `pack.json`

Optional; it names files that are not called after their asset, and its entries win over the file names:

```json
{ "assets": { "PICS\\STARTSCR.PIC": "title.png", "COMMONSP.IMG#12": "icons/sword.png" } }
```

Comments and trailing commas are allowed; paths are relative to the pack folder. Its `map` key is the travel map's
([The travel map](#the-travel-map)).

## Sound packs

### How it works

The game sends numbers to its two sound drivers: pieces of music to the towns-and-map driver and effects to the battle
driver. The restoration runs the original drivers in an emulated PC, and their timer is the game's timer (the music,
the opening's animation and the battle's pace follow it). A sound pack therefore never replaces the drivers: they
keep running underneath, muted while a replacement plays, and every call the game makes reaches them unchanged. The
pack's files are mixed on top. What you hear changes; what the game does and when does not.

* A replaced **piece** starts when the drivers would start the original and owns the music until the next piece:
  the drivers stay muted also while their piece fades out after a stop or the game asks for silence.
  An unreplaced piece is heard as usual.
* A replaced **effect** mutes the drivers while it plays (an unreplaced effect sounding at the same moment is muted
  with it).
* Stop (the music fades over a second), silence (the city menus) and reset end the replacement; the game's pause
  (Alt-P) holds it and resume goes on. Entering a battle ends the music, as the drivers are swapped.
* The game's own choices stay: with music off in the game's options, no piece starts; with effects off, no effect
  (except the refused order, which the game always plays); the sound card chosen still plays everything the pack
  does not replace.

### Files

Name each file after its cue (the catalogue below) and put it anywhere in the pack folder: `inn-1.ogg`,
`music/travel-2.ogg`, `effects/battle-death.wav`. Formats:

* `.ogg`: Ogg Vorbis (decoded with NVorbis);
* `.wav`: PCM 8, 16, 24 or 32-bit, or 32-bit float;
* `.mid` (also `.midi`): a General MIDI file, played through a SoundFont (next section). Where one cue has a recording
  and a `.mid`, the recording is used.

Any sample rate (converted to the output's), mono or stereo (of more channels the first two are used). Pieces repeat
by default when the original's place does (a town, the map, camp: "loops" in the catalogue); cues of a scene (the
opening, the ending, an encounter) and effects play once. Files are decoded at the start, in the background.

Every number of a driver can also be named generically, `music-XX` or `effect-XX` with two hex digits: `music-19.ogg`
replaces piece 19h, which the game is not known to play. The driver commands (0 to 7: reset, stop, pause, resume,
current piece, silence, ready) cannot be replaced.

### MIDI files and the SoundFont

General MIDI is a fixed list of 128 instruments (piano, flute, strings ...) that every General MIDI file asks for by
number, so any General MIDI SoundFont plays any General MIDI file. A SoundFont (`.sf2`) holds the recorded sounds of
those instruments; the program renders each `.mid` through one into a clip, which then plays like a `.ogg` (loop,
volume, fade and pause as for any cue).

No SoundFont is part of the download: it is a separate file you put in place. The program uses the first it finds of:

1. the pack's own, named in the pack's `pack.json`: `{ "soundfont": "fonts/gm.sf2" }` (relative to the pack folder);
2. the one you chose: `--soundfont <file>` on the command line (headless: `soundfont:<file>`), or `sound.soundFont`
   in the settings file ([SETTINGS.md](SETTINGS.md)); the launcher's "SoundFont" row sets it (Enter chooses a file,
   or drop an `.sf2` on the window; ← and → go back to the default);
3. the default: the first `.sf2` (by name) in a `SOUNDFONT` folder next to the program, as `MT32_ROMS` is found.

A named file that does not exist is reported and the next one is tried. With no SoundFont found, the `.mid` cues are
skipped: the game's own music plays, and one message in the log and the developer console (F11) says where to put a
SoundFont. A `.mid` is rendered the first time its cue is needed, not when the pack loads: a long piece can take a
moment (the game's own piece is muted until it is ready, unless no SoundFont was found). A file longer than ten
minutes is refused.

Free General MIDI SoundFonts you can fetch yourself (the project does not include or redistribute them):

* FluidR3_GM, by Frank Wen: MIT licence;
* GeneralUser GS, by S. Christian Collins: check its terms on its own page before using or sharing it.

`.mid` files written for the Roland MT-32 sound wrong on General MIDI: the MT-32 has its own instrument list and its
own drum map, so a General MIDI SoundFont plays the wrong instruments. Use files made (or converted) for General MIDI.

### `audio.json`

Optional. It names files that are not called after their cue, and sets a cue's `loop` and `volume`; its entries
win over the file names. `volume` at the top scales every cue (0 to 4, 1 is the file's own level).

```jsonc
{
  "volume": 0.8,
  "cues": {
    "inn-1": "tavern.ogg",
    "travel-1": { "file": "music/road.ogg", "loop": true, "volume": 0.6 },
    "battle-death": { "volume": 1.5 }
  }
}
```

Comments and trailing commas are allowed; paths are relative to the pack folder.

### Music per card

A sound pack can also give music to a **card**, a scene of the game (an inn, a city gate, the map: the numbers are
those of `src/Darklands.Cards/CardTable.cs`, 0 to 365, with 12 the map). Put the card's number in hexadecimal in the
pack's `pack.json`, after `card:`, and name a file: any `.ogg`, `.wav` or `.mid`, anywhere in the pack, called anything.
The same value forms as `audio.json`: a file, or `{ "file", "loop", "volume" }` (a card's music repeats unless
`"loop": false`).

```json
{
  "card:29": "music/party-at-the-inn.ogg",
  "card:0C": { "file": "map.mid", "volume": 0.8 },
  "soundfont": "fonts/gm.sf2"
}
```

(`card:29` is card 41, the party at the inn, shown when a new game starts.) A mod can name music for its own cards
([MODS.md](MODS.md#music-music)); where a pack and a mod name the same card, the pack wins.

The rules:

* The file starts when the card is shown, and plays in place of the game's piece. The game's piece goes on underneath,
  muted, as with every replacement, and what the game asks for meanwhile is only remembered.
* The next card with the same file keeps it playing, without a restart. A card with another file changes to it.
* A card without a file brings the game's own current piece back (its replacement from `audio.json`, if the pack has
  one, else the original), the way the saint-prayer piece hands back.
* A battle ends it, as it ends the game's music. So does the game's own stop, silence or reset of its music.
* Ten cards silence the music as they open, so music given to them stops at once: 03 (city gate at night), 06 and 08
  (main street, by day and at night), 09 and 0A (side street, by day and at night), 16 (market at night), 19 (city
  square at night), 73 (before the city walls), 92 (the robber knight's men) and 115 (approaching a walled city).
* With music off in the game's options, no card music plays.
* Alt-P (pause) holds it; resume goes on.
* Loading a saved game shows its card again, so its music starts again; nothing is kept in the saved game.

The game gives the audio a read-only notice "this card is shown (number)" and nothing in the game reads anything back,
so the game does the same with or without card music. A `.mid` is rendered through the SoundFont when its card first
shows (the previous section); files named by `pack.json` are not reported as unknown cues.

### The example pack

[`docs/audio-pack-example`](audio-pack-example) (in a release: the Workshop's `Workshop/examples/example-audio-pack`)
replaces the map's travel pieces (also heard while creating the party)
with a soft generated drone and the battle's missed swing with a short generated chirp. It holds no music of the
game: both files are test tones made with ffmpeg from a formula. Choose it in the launcher's "Audio pack" row (or
copy it into `packs/audio` first, or start with `--audio-pack Workshop/examples/example-audio-pack`, or set
`sound.audioPack`) and create a party: the creation
screen's music is the drone; in a battle, a missed blow chirps.

## Language packs

A language pack (a translation) changes the game's words, and only its words: the game plays the same.

**To install one**, unzip it into `packs/languages`, so that its `pack.json` is in a folder of its own there
(`packs/languages/de/pack.json`). In the launcher's Advanced tab, the "Language pack" row then offers it with ← and →
(Enter browses for one elsewhere); None is the original English. The choice is the settings file's `text.languagePack`
([SETTINGS.md](SETTINGS.md)); `--language-pack <folder>` names one for a single run. A translation into letters the
game's fonts lack brings its own fonts. A language pack whose letters the original fonts lack and that brings no font of its own plays with the **HD fonts**: choosing it in the launcher turns the Fonts row to HD fonts by itself, with a line saying why ("Russian needs letters the original fonts don't have: HD fonts are on"); set Fonts back to None and the line warns that those letters show as '?'. The game started with `--language-pack` alone does the same, and says so in its log.

A **font pack** draws the game's text, English included, in TrueType fonts at the window's resolution: the release's
`packs/fonts/hd-fonts` ("HD fonts") is one, chosen in the "Font pack" row (`text.fontPack`). It goes with a language
pack, whose own fonts win.

To **make** a translation, use the Walpurgis Workshop (above: its `Workshop` folder); its guide, `LOCALISATION.md`, is in
`Workshop/docs` and in the repository's [`docs/LOCALISATION.md`](LOCALISATION.md). The Workshop makes new packs in
`packs/languages`.

### Trying a pack without playing

The headless host renders the drivers in step with a script and can write what was heard:

```text
Darklands.Host.Headless <game folder> <output folder> sound:sb audiopack:<pack folder> wav:heard.wav trace:heard.trace key:c wait:600
```

Add `soundfont:<file>` to play `.mid` cues without a default SoundFont; the `.mid` files are then rendered before the
run, so that a scripted run always mixes the same samples. `heard.wav` has the replacements mixed in; `heard.trace` lists the drivers' ticks and the numbers they carried out,
the same with or without the pack.

### Catalogue

The names are part of the pack format and do not change. "Where" says where the game plays the number (with the
original's code coordinates for those who look them up).

| Name | Kind | Number | Loops | Where |
|---|---|---|---|---|
| `church-district` | music | 08h | yes | the church district (cards R048+0x2504) |
| `inn-1` | music | 09h | yes | an inn at night, by day one of two at random; camp in a town, one of two |
| `inn-2` | music | 0Ah | yes | an inn by day, the other of two; camp in a town, the other of two |
| `marketplace` | music | 0Bh | yes | the marketplace by day (R049+0x05B2) |
| `crafts-quarter` | music | 0Ch | yes | the business district, the crafts quarter and the military crafts quarter |
| `saint-prayer` | music | 0Dh | yes | praying to a saint (the previous piece comes back afterwards) |
| `city-square-day` | music | 0Eh | yes | the city square by day (R048+0x1B18) |
| `university` | music | 0Fh | yes | the university (R056+0x088C) |
| `shell-game` | music | 10h | yes | the shell-game swindler in the market (R088+0x0B20) |
| `fortress-day` | music | 11h | yes | the city lord's fortress by day (R050+0x1CEE) |
| `party-death` | music | 12h | no | the whole party dies (R029+0x2278) |
| `travel-1` | music | 13h | yes | travelling on the map, one of two at random (R030+0x00A8) |
| `travel-2` | music | 14h | yes | travelling on the map, the other of two; also the character creation (R037+0x0000) |
| `camp-wilderness` | music | 15h | yes | camping in the wilderness (R036+0x0082) |
| `city-dungeon` | music | 16h | yes | the city dungeon (R047+0x01A6) |
| `grove-day` | music | 17h | yes | a grove outside the city by day (R052+0x104C) |
| `travel-notice` | music | 18h | no | the cue when the map travel notices a place |
| `city-walls-day` | music | 1Bh | yes | before the city walls by day (R045+0x04C0) |
| `city-walls-night` | music | 1Ch | yes | before the city walls at night (R045+0x04C0) |
| `grove-night` | music | 1Dh | yes | a grove outside the city at night (R052+0x164E) |
| `robbers-city` | music | 1Fh | no | robbers in a city street (R053+0x0000) |
| `ambush` | music | 20h | no | robbers or bandits on the road, a spider nest, schrats in the forest |
| `wild-hunt` | music | 23h | no | the Wild Hunt rides at night |
| `holzfrau` | music | 24h | no | a holzfrau's advice about the saints (R086+0x0C40) |
| `schrat-fruit` | music | 25h | no | a schrat's magic fruit; the Wild Hunt's quarry (R087+0x14EE, R086+0x084E) |
| `dream-1` | music | 26h | no | called in a dream, first part (R117+0x0896) |
| `dream-2` | music | 27h | no | called in a dream, second part (R117+0x0896) |
| `astrologer` | music | 28h | no | the astrologer's manor (R117+0x03AA) |
| `hamlet-square` | music | 29h | yes | a hamlet's square (R077+0x1320) |
| `templars-burning` | music | 2Ah | no | Templars burning a friar (R117+0x1152) |
| `ending-prelude` | music | 2Dh | no | the start of the ending (R133+0x186C; plays ENDDARK1.DGT's speech) |
| `opening-1` | music | 2Fh | no | the opening, first scene (root 03A1:000A; plays OPENDARK.DGT's clips) |
| `opening-2` | music | 30h | no | the opening, second scene |
| `opening-3` | music | 31h | no | the opening, third scene |
| `opening-4` | music | 32h | no | the opening, fourth scene |
| `opening-5` | music | 33h | no | the opening, fifth scene |
| `opening-6` | music | 34h | no | the opening, sixth scene |
| `opening-7` | music | 35h | no | the opening, seventh scene |
| `ending-1` | music | 36h | no | the ending, first scene (R133+0x186C) |
| `ending-2` | music | 37h | no | the ending, second scene |
| `ending-3` | music | 38h | no | the ending, third scene |
| `ending-4` | music | 39h | no | the ending, fourth scene (ENDDARK2.DGT's speech from here) |
| `ending-5` | music | 3Ah | no | the ending, fifth scene |
| `ending-6` | music | 3Bh | no | the ending, sixth scene |
| `battle-death` | effect | 0Ah | no | a combatant dies (R014+0x2324) |
| `battle-missile-heavy` | effect | 0Bh | no | a heavy missile is loosed (R018+0x0000) |
| `battle-cloud` | effect | 0Ch | no | a cloud or slowing spell or potion lands (R019+0x0000) |
| `battle-blast` | effect | 0Dh | no | a flash or blast lands (R019+0x0000) |
| `battle-ambush-seen` | effect | 0Eh | no | hidden enemies are spotted (R014+0x4442) |
| `battle-missile-light` | effect | 0Fh | no | an arrow or bolt is loosed (R018+0x0000) |
| `battle-knockback` | effect | 10h | no | a hit knocks the target back |
| `battle-swing` | effect | 11h | no | a melee swing that does not hit |
| `battle-refused` | effect | 12h | no | an order that cannot be carried out (R014+0x4694; plays even with effects off) |

Pieces the game is not known to play (19h, 1Ah, 1Eh, 21h, 22h, 2Bh, 2Ch, 2Eh) and the battle numbers 7 to 9 (allowed by
the game's sound options but not sent by the battle) can be given as `music-XX` / `effect-XX`.

### Limits (for now)

* A replacement starts within one audio block (a few milliseconds) of the original, not on its exact sample.
* The opening's and ending's pictures follow the drivers' timer, so a replaced opening piece does not set their pace.
* No checker for packs yet (the console lists the problems at the start); no text packs.

## Rights

Only put into a pack what you may share. The original game's music, sounds and pictures are not free; a pack of
your own work (or of works whose licence allows it) is. The example pack's two files are generated test tones and
part of this repository.
