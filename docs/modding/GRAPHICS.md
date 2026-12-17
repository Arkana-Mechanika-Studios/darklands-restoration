# Making a picture pack

For artists. A picture pack ("HD pack") replaces the game's pictures and sprites with PNG files of your own. It changes only
what you see: the game decides, rolls and times everything exactly as before. With no pack the game looks as it always did.

This guide is the friendly path; the exact rules are in [PACKS.md](../PACKS.md#picture-packs), and the first-pack
walkthrough in [README.md](README.md#a-first-pack-in-ten-minutes) shows the whole loop in ten minutes.

## What you can replace

Anything the game draws from a picture file, as a whole picture or as one image of a bank:

* the **start screen**, the card pictures (cities, inns, gates, roads, encounters), and other full-screen pictures;
* **sprites and icons** from the image banks (small icons and the like);
* the **battle**: the animation frames of fighters and the sprites of the battlefield;
* the **drop capitals**, the big first letter of a card's text;
* the **travel map**: its terrain tiles, the place icons, the party's sprites, the header and the clock (since 1.3), and
  even the size of its tiles: see [The travel map](#the-travel-map).

What you replace is always an asset, a picture the game loads as one piece. The game draws the screen at 320x200; a
replacement is stretched over the rectangle its asset covers.

## What you cannot replace (yet)

* **Fonts and text.** The game's text is drawn by the game over your pictures; a picture pack does not change it. The
  letters themselves are changed by a font pack, and the words by a language pack
  ([LOCALISATION.md](../LOCALISATION.md#font-packs)). Only the drop capitals (`dropcap_A.png` to `dropcap_Z.png`) are
  pictures.
* **Menus, boxes and the pointer** stay as they are, drawn over whatever you replaced. That is deliberate: a replaced
  picture shows only where the original picture is still visible.
* **Colour cycling** (palette animation) does not carry over to a replacement.
* **Recoloured figures and markers**: sprites the game draws in other colours (for example coloured markers) keep the
  colours of your PNG, and are not recoloured.
* **Changing size or layout.** Your picture is fitted to the original's rectangle. You cannot make a picture bigger on
  screen, move it, or add a new one. The one exception is the travel map, whose tiles a pack may draw bigger
  ([The travel map](#the-travel-map)).
* **One enemy type's figures.** A picture pack replaces an animation file, so every type drawn with it changes, and only in
  the window's picture layer. A mod draws one type's figures (a new type of its own, or a kind of the game's) in the game's
  own frame: [FIGURES.md](FIGURES.md).

## How a file is named

A replacement is found by the asset's name plus `.png`. Folders are written with `/` (or `\`), a `:` in a name becomes `_`,
and capital letters do not matter. These are the forms of name:

| Asset | Example file |
|---|---|
| a whole picture file | `PICS/STARTSCR.PIC.png` |
| one image of a bank (index after `#`) | `COMMONSP.IMG#12.png` |
| a battle animation frame (`#frame.facing`, inside an archive) | `F01C.CAT/F01WKSW.IMC#3.5.png` |
| a battlefield sprite (`@` and the offset in hex) | `BC/CAVE.FLC@1A40.png` |
| a drop capital | `dropcap_D.png` |

Card pictures are files called `PICS/<name>.PIC`, so the picture `aproch1` (a city gate) is `PICS/APROCH1.PIC.png`. The
names of the card pictures are listed, by number, in `src/Darklands.Cards/PictureNames.cs`.

Put the files anywhere inside your pack folder; only the file name counts. The folder form above (`PICS/...`) is a
convenient way to keep order, not a requirement.

### Finding the name of a picture you see

This is the one step that needs a tool you build yourself. The headless host (`Darklands.Host.Headless`, in the source
tree; the release does not include it) takes a screenshot of a scripted run and writes a list of the assets on the screen. Any pack
will do, even an empty folder:

```text
Darklands.Host.Headless <game folder> <output folder> hdpack:<pack folder> wait:200 shot:start
```

It writes `start.png` (the plain frame), `start.hd.png` (the frame with your replacements, `hdscale:<n>` times 320x200,
default 4) and `start.assets.txt`. Each line of that last file is one asset on the screen:

```text
PICS/STARTSCR.PIC	320x200	64000 px	replaced
```

The columns are the asset's name (use it for your file), its original size, how many pixels of it show on this screen
and, once your pack has it, `replaced`. If you cannot build the tool, use the example names above and the names of the
card pictures.

## Sizes and scale factors

A picture is stretched over its asset's rectangle, so any size works. A whole multiple of the original size (2x, 4x,
8x) keeps its proportions and stays sharp:

| Original asset (example sizes) | At 2x | At 4x |
|---|---|---|
| 320x200 (a full screen) | 640x400 | 1280x800 |
| 64x48 | 128x96 | 256x192 |

The game window is by default 720x400 at scale 1 (`display.scale` multiplies it, `display.resolution` sets it
directly; [SETTINGS.md](../SETTINGS.md)), so the game is shown at about twice the original size, more in a larger window.
A 4x picture is a good target: it looks right in a large window and is not wasteful. A picture may have up to about 67
million pixels.

## Colours, palette and transparency

* **Format.** Ordinary PNG: grey, colour, palette, with or without alpha (or a `tRNS` chunk), 8 bit (16 bit is read at 8).
  **Interlaced PNG is not supported**; save without interlacing.
* **Transparency.** Where your picture is transparent, the frame behind shows through. For sprites you do not need to
  draw the outline: the game already knows which pixels belong to the sprite, and the replacement shows only there.
  Soft or anti-aliased edges are cut to that shape, so keep the sprite's important parts inside its original silhouette.
* **Fades.** A replaced picture follows the palette of the original: when the game fades a picture out, greys the options
  or lightens it, your picture fades, greys or lightens with it. You do not draw those states.
* **Use true colour.** You are not limited to the original's 256 colours.

## The folder

A minimal pack is just a folder of PNG files named after assets:

```text
my-first-pack/
  PICS/
    STARTSCR.PIC.png
    APROCH1.PIC.png
  COMMONSP.IMG#12.png
  dropcap_D.png
```

### `pack.json` (optional)

Use it only if you want file names of your own. Its entries win over the file names. Comments and trailing commas are allowed,
and paths are relative to the pack folder:

```json
{
  "assets": {
    "PICS\\STARTSCR.PIC": "title.png",
    "COMMONSP.IMG#12": "icons/sword.png"
  }
}
```

The keys for pictures are `assets`, an object of asset name to file, and `map`, the travel map's tile size and seasons
([The travel map](#the-travel-map)). In JSON, write a `\` in a name as `\\`. A pack's
`pack.json` may also hold the sound pack's `soundfont` and `card:` keys ([AUDIO.md](AUDIO.md)); the picture loader leaves
those alone, and any other unknown key is reported and ignored.

## The travel map

Since 1.3 a pack can replace every picture of the travel map, and draw its tiles at a bigger size. The map is still the
game's: where the party goes, what it meets and how long it takes are the same whatever the pack (the game's own view of
the map keeps the original's numbers; only the drawing changes).

### The names

The map's pictures are cut from three sheets; each cut picture is named after its sheet, its row and its column
(`#r<row>c<column>`). The whole sheets (`PICS/MAPICONS.PIC.png`, `PICS/MAPICON2.PIC.png`) are never drawn as they are,
so a picture of a whole sheet does nothing.

| What | File | Count |
|---|---|---|
| terrain codes 1 to 15 | `PICS/MAPICONS.PIC#r<code>c<mask>.png` (rows 1..15) | 15 x 16 |
| terrain codes 16 to 31 | `PICS/MAPICON2.PIC#r<code - 16>c<mask>.png` (rows 0..15) | 16 x 16 |
| the place icons (villages, castles, lairs...) | `PICS/MAPICON2.PIC#r12c0.png` to `#r12c15.png` | 16 |
| the party | `PICS/CHARICON.PIC#r<direction>c<frame>.png` | 10 x 8 |
| the header strip | `PICS/MAPHEADA.PIC.png` | 1 |
| the clock (every three hours) | `PICS/MAPBRS00.PIC.png`, `MAPBRS03`, `06` ... `21` | 8 |

* A terrain tile's **column is its neighbour mask**, which of its four diagonal neighbours continue it: add 1 for the
  one up-left, 2 up-right, 4 down-left, 8 down-right. A road with neighbours up-left and down-right is column 9.
  Rivers continue into rivers, fords and bridges; lakes into lakes; the road into anything from the road up.
* The **place icons** are row 12 of the second sheet, which is also terrain code 28's row: one picture serves both.
* The party's **direction** row is 0 standing, 1 north, 2 north-east ... 8 north-west, 9 waiting; the **frame** 0..7
  is the step of its walk.
* Not every mask of every code is drawn on the map; a picture of one never seen is simply unused.

`start.assets.txt` of a shot on the map lists the names it shows (the map's background colour is listed as
`map:background`; it is not a picture).

### Your own outlines, in the original's order

On the map, each of your pictures is drawn with its own outline (its alpha), not the original icon's: a tree may be taller
or wider than the original's, inside its cell's rectangle. The tiles are drawn in the original's order, row by row from the
top, so a row in front covers the row behind it, and the party is drawn between the rows exactly where the 1992 game
puts it (behind a tree it walks behind, in front of the field it stands on). An icon your pack does not replace is drawn
in its place in the same order, in its own pixels. Everything drawn over the map (the pointer, a message box, the
coordinates) stays on top.

### Bigger tiles

The original's tiles are 16x12 on the 320x200 frame, rows 4 pixels apart, odd rows shifted 8 to the right. A pack may
declare another size in its `pack.json`:

```json
{ "map": { "tile": [32, 24] } }
```

* Any **even width** and any **height divisible by 3** (24x18, 32x24, 40x30 ...), from 8x6 up to the map's area (260x184).
* Bigger tiles mean fewer of them in the map's area: at 32x24 the window shows a quarter of the cells, and the view
  follows the party. Your pictures are then stretched over a 32x24 rectangle of the frame; draw them at 2x or 4x of that
  (64x48, 128x96) for a sharp window.
* An icon your pack does not replace shows the original **scaled up**. The console lists the icons that have no picture
  when the pack is loaded, so you can make a pack a few tiles at a time.
* `rowStep` (default a third of the height) and `oddShift` (default half the width) are for unusual art only;
  `party: [w, h]` sets the party's size (default 13/16 of the width by 13/12 of the height: 26x26 for 32x24).
* A recording (a problem report) keeps the tile size, so a replay plays the clicks on the map the same, with or without
  your pack.

### The seasons

The original turns the map's seasons by changing its palette (snow in winter, autumn colours from September). A PNG has no
palette, so by default your pictures are **never recoloured**: you draw the seasons yourself, as extra files beside the
base picture.

| File | When |
|---|---|
| `<name>.png` | the base picture: summer, and any season you give no file for |
| `<name>.winter.png` | December to March |
| `<name>.spring.png` | April |
| `<name>.autumn.png` | October, and 1-2 November; also any autumn step you give no file for |
| `<name>.autumn1.png`, `.autumn2`, `.autumn3` | September from the 3rd, from the 5th, from the 7th |
| `<name>.autumn4.png`, `.autumn5`, `.autumn6` | November from the 3rd, from the 4th, from the 5th |

The game picks the step's file, else the season's (`autumn` for the six steps), else the base. Without any season file a
tile stays as drawn all year. A pack drawn in the original's own colours (touched-up originals) may instead follow the
palette as the original does:

```json
{ "map": { "seasons": "palette" } }
```

Then the base picture alone goes through the season's colour change.

### Taller trees and a walking traveller (optional)

A pack can also carry **travel art**: taller terrain pictures whose upper part rises above the cell (so a tree or a
church keeps its proportions instead of being squeezed into the cell) and a traveller drawn from an atlas of walking
poses, moving smoothly with a soft shadow. Keep your standard pictures as they are in `PICS/` (older builds show those);
put the taller ones, under the same file names, in a separate folder such as `travel-art/PICS/`, and describe them in a
small `travel-art.json` beside `pack.json`. Never put a taller picture in `PICS/` under a standard name: a build without
travel art would squeeze it into the cell. The file's format, the atlas layout and the fallback rules are in
[PACKS.md, "Travel art"](../PACKS.md#travel-art-optional); a minimal example is in `docs/travel-art-example/`.
Such a pack may also carry foreground masks for its taller pictures (`travel-art/foreground-v1.bin`), so that a player who
turns on terrain layering sees the traveller walk behind trees, ridges and roofs (a resting party fades into full view); see
[PACKS.md, "Terrain layering"](../PACKS.md#terrain-layering-optional). Make a picture's mask again whenever you change the picture.

Draw a taller picture as the standard one with room above it: the bottom part (96x72 at 32x24) must match the cell
exactly, the extra rows on top (24 for 96x96) are for crowns, roofs and peaks, transparent where the ground shows.

### Known limits

* The party and the place icons are not changed by the seasons in the original either; the party's sprites keep your
  colours.
* With season files the map's pictures do not fade with the palette.
* The header and the clock keep their size and place whatever the tile size.
* Travel art: with `"seasons": "palette"` taller pictures are not used; at the original's 16x12 the top of a taller picture
  whose cell lies just below the map's area is not shown (at bigger tiles it is).

## Step by step: a new title screen

1. **Make the folder.** Inside `packs` (next to the program) create `title-pack`.
2. **Find the size.** Run the headless host as shown above and read `start.assets.txt` (or assume the original is
   the full 320x200 frame, and check the first time you try it).
3. **Paint.** Work at 1280x800, four times the frame. Keep the title's name, buttons and the lettering of the
   menu entries in their original places: the menu text is drawn by the game over your picture, so a picture
   with a different layout would put the text on the wrong spot.
4. **Save** as `title-pack/PICS/STARTSCR.PIC.png` (non-interlaced).
5. **Choose it.** In the launcher's **HD pack** row choose `title-pack`, or put
   `"display": { "hdPack": "packs/title-pack" }` in `walpurgis.settings.json`, or start with
   `--hd-pack packs/title-pack`.
6. **Start the game.** The title screen is yours. The menu entries are still the game's. Check the console for problems
   (a broken PNG is reported, and that picture keeps its original pixels).

## Tips

* **Keep the original framing.** A picture is stretched over the original's rectangle, so keep the original's
  composition, field of view and proportions. A picture of other proportions is squashed to fit.
* **Mind the overlays.** The game draws text, option lines, boxes, the party's panels and the pointer over your picture.
  Keep the places where text appears calm (low contrast, no fine detail), or it becomes hard to read. Compare with a
  screenshot of the original screen (F12) to see where the text lands.
* **Align on whole pixels.** Draw on a grid of the scale factor (4 original pixels = 16 pixels at 4x), so edges of the
  original that line up with the screen still do.
* **Sprites at the same anchor.** A battle sprite is placed by its original rectangle; keep your figure in the same
  position inside the picture, with the same feet line, and animation frames will not jitter.
* **One facing, one frame.** Battle frames are named `frame.facing`; replace all of an animation's frames, or the
  unreplaced ones will show the old art between yours.
* **Work in layers.** Keep the originals' proportions in a template over your file (made from your own screenshot) and hide it on export.
* **Test small first.** Replace one picture and look at it before painting fifty.

## How to check in the game

1. Choose the pack and start the game (the launcher's help line for the HD pack row says how many pictures it replaces).
2. Go to the screen: Quickstart or Create a New World from the start screen, then walk to a city or a map.
3. Press F12 to save a screenshot of the window to compare with one taken without the pack.
4. Look at the fades: leave and enter a card, or open a menu, and check your picture fades with the game's.
5. Read the console messages for a file that could not be read.

## Rights

Paint your own pictures. Do not trace, scan or re-export the game's own art into a pack you share: it is not free.
A pack made of your own work, or of work whose licence allows it, may be shared with its licence stated. Pictures are only ever
loaded and drawn; a pack cannot run anything.
