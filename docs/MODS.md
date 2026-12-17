# Mods: adding a card

A mod adds to what the game does: new cards (scenes with a picture, a text and choices), or a different card in place
of one of the game's. Where a [pack](PACKS.md) only changes what the game looks or sounds like, a mod changes the game
itself, so a game played with a mod is a *modded* game: its saved games are marked (below) and it no longer plays as
the 1992 game would.

Without a mod nothing of this is used: the game runs exactly its own 366 cards, which stay the permanent
reference the restoration is checked against.

A mod is data: one `mod.json` file in a folder of its own, with texts, choices and a few effects. Reading a mod never
runs anything from its folder, so a mod cannot harm your computer or your saved games.

A mod may also change fields of the game's items, cities, places, enemies, formulae and saints, with `records/items.json`,
`records/cities.json`, `records/places.json`, `records/enemies.json`, `records/formulae.json` and `records/saints.json` in its folder (release 1.3, beta; the format is provisional): see [modding/RECORDS.md](modding/RECORDS.md#changing-records-with-a-mod)
for the rules and [modding/DATA-MODS.md](modding/DATA-MODS.md#changing-the-games-items-and-cities) for an introduction. A mod
of records only needs no `cards`.

## Playing with a mod

Name the mod when the game starts:

* the launcher's **Mods** tab (since 1.3: [below](#the-launchers-mods-tab)): tick it;
* command line: `Walpurgis --mod wayside-shrine` (one `--mod` per mod; they load in that order, corrected for the mods
  each one [requires or loads after](#the-order-of-mods));
* settings file ([SETTINGS.md](SETTINGS.md)): `"mods": ["wayside-shrine"]`;
* headless host (for testing): the step `mod:<folder or name>`.

A name is looked up as a folder first, then as a folder of that name in a `mods` folder: next to the program, in the
game folder, or next to the game folder; then as a zip `<name>-<version>.zip` in one of those `mods` folders (since 1.3:
[Zipped mods](#zipped-mods)). The release's `mods` folder is empty but for a README; your mods go there. The
example of this guide comes with the Workshop, on its read-only shelf `Workshop/examples/example-mod-wayside-shrine`
(since 1.1; a 1.0 install keeps its `mods/wayside-shrine`): copy that folder into `mods` **as `wayside-shrine`** (a mod's
folder name is its id: `--mod wayside-shrine`, and its saved games name it so). It is not played unless named.

### The launcher's Mods tab

The launcher's third tab, **Mods** (since 1.3), lists every mod in the `mods` folders: the ticked ones first, in the order
they are played, then the others by name. Each line shows the mod's name and version and whether it is **gameplay** (it
changes how the game plays; its saved games name it) or **cosmetic** (only its pictures, sound or text).

* Click a line, or press Enter or Space on it, to tick or untick the mod; a mod ticked is played after the ones above it.
* The small arrows of a ticked line, or Alt+↑ / Alt+↓, move it earlier or later.
* Under a line, in red, the reason the game would not play the mod ([the mod check](#the-mod-check)'s first problem: a mod
  it requires is not ticked, it needs a later program, two mods change the same card ...). When the game plays a ticked mod
  elsewhere in the order (after the mods it requires or loads after), the line under it says so.
* Drop a mod's zip (`<id>-<version>.zip`) on the launcher's window: it is checked, copied into the `mods` folder next to the
  program (or the first `mods` folder that can be written) and ticked.
* **Open mods folder…** opens the `mods` folder next to the program (made when missing). **Remove old copies** removes the
  unpacked copies of zips that are gone or changed ([Zipped mods](#zipped-mods)); the zips stay, and are unpacked again
  when played.

The ticks and their order are the settings file's `"mods"` list ([SETTINGS.md](SETTINGS.md)), written when you press Play or
Save and quit. Mods named on the command line (`--mod`) are shown but cannot be ticked there.

Under the list, the box **Developer mode (for making mods)** turns on [developer mode](#developer-mode) (the setting `dev.mode`).

Keep a zip of every mod you make: deleting the game's folder deletes its `mods` folder. Unpacking a new version of the game
over the old one leaves `mods` alone.

At the start the program writes a line for every card a mod adds or replaces, and for every card it refuses, with the
reason, to the console (the error output):

```text
card 2 (0x2): mod "The wayside shrine" 1.3.0 (wayside-shrine) overrides the game's card $CityG01
card 366 (0x16E): added by mod "The wayside shrine" 1.3.0 (wayside-shrine) (saved games name card 2 (0x2) in its place)
```

## How cards are found

The game moves from card to card: each card returns the number of the next one. The game's cards are numbered 0 to
365 (`src/Darklands.Cards/CardTable.cs`); 12 is the travel map, 98 the end of the game.

* **New cards** take numbers from 366 up (to 32767).
* A mod card with one of the game's numbers **overrides** that card, and only when it says so (`"overrides": true`);
  otherwise it is refused. The card under it stays available to the override (`"next": "original"`): the game's own card,
  or the card of a mod it [lays over](#two-mods-on-one-card-or-one-field).
* The game's table itself is never changed: a registry holds it apart and looks a number up among the mods' cards first,
  then among the game's.
* Two mods that override the same game card **conflict**: the later one is not played, unless it names the earlier in its
  `loadAfter` or `requires`; then it lays its card over the earlier's ([below](#two-mods-on-one-card-or-one-field)). Two
  mods can never add the same new card. (Until 1.3 the later mod won.)
* 12 (the map), 98 (the end of the game) and negative numbers (battles, quitting) are not cards and cannot be added or
  overridden. A card may still lead to them.

An override changes what a game card itself does. This one sends the party to a mod's card 366 one time in four when it
comes to a city gate by day, and otherwise (or when it comes back from 366) runs the game's own gate:

```json
{
  "number": 2,
  "overrides": true,
  "name": "$MyGate0",
  "pages": [
    { "id": "start", "ifPreviousCard": [2, 366], "next": "original", "otherwise": "roll" },
    { "id": "roll", "chance": 25, "next": 366, "otherwise": "original" }
  ]
}
```

To only add a choice to a game card's menu, a mod needs no override: an [attachment](#attachments) adds a line and leaves
the card as it is, beside other mods' lines.

## mod.json

Comments (`//`, `/* */`) and trailing commas are allowed. Since 1.3 a mod.json is written for spec 1 of the
[mod specification](modding/SPEC-DRAFT.md) (a public draft: its details may still change after the review):

```json
{
  "spec": 1,
  "id": "wayside-shrine",
  "name": "The wayside shrine",
  "version": "1.3.0",
  "description": "What the mod does, in a sentence.",
  "authors": ["..."],
  "licence": "CC-BY-4.0",
  "engine": ">=1.3.0 <2.0.0",
  "kinds": ["cards", "records", "pictures", "sound"],
  "requires": { "other-mod": ">=2.0.0" },
  "loadAfter": ["some-mod"],
  "conflicts": { "bad-mod": "*" },
  "languages": ["en", "de"],
  "state": { ... },
  "cards": [ ... ]
}
```

* `spec` (required): 1.
* `id` (required): the mod's id, 3 to 40 lowercase letters, digits and `-`. It must be the name of the mod's folder.
* `name` (required), `description`: as players see them. `version` (required): a [semantic version](https://semver.org),
  three numbers (`1.3.0`), perhaps with a pre-release (`1.3.0-beta.1`, which comes before `1.3.0`).
* `authors`, `licence` (an SPDX id such as `CC-BY-4.0`, or `proprietary`), `homepage`: for people and sites; the mod check
  warns when the first two are missing.
* `engine` (required): the program versions the mod runs on, as a range (below). A program outside it does not play it.
* `kinds` (required): what the mod holds, among `pictures`, `sound`, `fonts`, `text`, `interface`, `cards`, `records`,
  `rules` and `world`. It must name every kind the mod holds, or the mod is not played: cards in `cards`; record changes in
  `records/`; pictures in `pictures/` or a card's picture of the mod; sound in `sound/` or a card's `music` or `sound`; text
  in `text/`; fonts in `fonts/` or `capitals/`; `interface/`. A kind named with nothing behind it is only a warning.
  `rules` and `world` are not read yet: a mod that holds or names them is not played. A mod with `cards`, `records`, `rules`
  or `world` is a *gameplay* mod: it marks the saves it plays in. The others are *cosmetic*.
* `requires`: mods that must be played too, at the versions given; this mod is played after them. `loadAfter`: mods it is
  played after when they are played too (nothing is required). `conflicts`: mods it is never played with, at the versions
  given. See [The order of mods](#the-order-of-mods).
* `languages`: the languages its own text exists in ([Translating a mod](#translating-a-mod)); the first is the one it was
  written in.

A **range** is `*` (any version) or comparisons joined by spaces, all of which must hold: `>=1.3.0 <2.0.0`, `>2.0.0`,
`<=1.5.0`, `=1.2.0` (or `1.2.0` alone).

Keys a spec-1 mod.json does not know are reported by the mod check and not read. A mod's folder may also hold `README.md`,
`LICENSE` and `tests/` for people; files the game does not know are reported as a warning and not read.

**An older mod.json** (before 1.3: no `spec`) keeps working as before: its id is its folder's name, it runs on any program,
and its kinds are taken from what it holds. Only `name`, `version` and `description` are its own; the mod check suggests
the upgrade. Older mods' versions need not be semantic versions.

`name` and `version` are shown in the log and recorded with modded saves; the mod's id (its folder's name) may not
be one of the kinds of record (`item`, `city`, `place`, `formula`, `saint`, `enemy`, `enemy-template`). `cards` may be left
out by a mod that only changes records. `state` (optional) declares what the mod remembers in a game
([Mod state](#mod-state)).

### A card

| key | |
|---|---|
| `number` | the card's number: 366 and up for a new card, 0..365 with `overrides` |
| `overrides` | `true`: replaces the game's card of that number |
| `savesAs` | **new cards only, required**: the game's card a saved game names in this card's place (below) |
| `name` | the card's text name, 1 to 12 characters without spaces (`"$Shrin00"`), not one of the game's; default `$Mod<number>` |
| `picture` | a card picture: one of the game's by its number (the list in `src/Darklands.Cards/PictureNames.cs`, e.g. 4 is `aproch1`, a city gate) or its name, or a picture of the mod's own, `"mod:<id>/pictures/<file>.png"` (below); default: none (an override takes the picture of the card it replaces) |
| `pictureFallback` | with a picture of the mod's own: the game's picture (number or name) shown if the file cannot be used; default: none |
| `smallPicture` | with a picture of the mod's own: a hand-made 320x200 version of it, `"mod:<id>/pictures/<file>.png"` (below) |
| `lightText` | with a picture of the mod's own: `true` writes the card's text in white, for a dark picture; default `false` (black) |
| `music` | a sound file of the mod (`.ogg`, `.wav` or `.mid`), `"mod:<id>/sound/<file>.ogg"` or a path relative to the mod's folder, that plays while the card is shown, in place of the game's piece (below) |
| `pages` | the card's pages, the first one first |

### The mod's own files (`mod:` names)

Since 1.3 a mod names its own pictures and sounds as `mod:<id>/<path>`: the mod's id (its folder's name), then the
file's path inside the folder with `/`, e.g. `"mod:wayside-shrine/pictures/shrine.png"`. A name only reaches a file inside
the folder of the mod that writes it: another mod's id, `..`, a drive or a path from the root is a problem, and the mod
is not played. The id is the folder's name, so a mod copied under another name (the Workshop's
`example-mod-wayside-shrine`) must be named back (`mods/wayside-shrine`) for its `mod:` names to work. The files are only
read (shown or played), never run. Nothing of them goes into saved games: a game saved on a card with a mod's picture or
sound names only the card, as it always did.

### Pictures (`picture` of the mod's own)

A card may show a picture of the mod's own, a PNG file in the mod's folder:

```json
"picture": "mod:wayside-shrine/pictures/shrine.png",
"pictureFallback": 4
```

* **Size.** Any size up to 2560x1600. The advised size is **1280x800**, four times the game's 320x200 screen; other
  proportions than 16:10 are stretched to it. A PNG must not be interlaced.
* **The left of the picture is covered.** The game draws the party's column over the left 60 of 320 pixels (240 of
  1280) on every card; put nothing there that matters.
* **The game makes the small picture itself.** The game's screen is 320x200 in 256 colours. From the PNG the game makes
  that picture: shrunk to 320x200 (each pixel the average of those under it), then given 96 colours of its own, as
  the game's own card pictures have (palette entries 160 to 255, repeated in 32 to 127 as theirs are, so that the card's
  options appear when the picture fades; the other entries keep the colours all the game's card pictures share: the
  text, the card's frame, the drop capitals, the party's column), each pixel the nearest of them, with no dithering. A
  picture of many colours loses fine shading there; the large picture keeps it. The game fades and greys this picture as it does its own. It is the same on every machine,
  and it is what the replay, the plain game's screenshots (F12 without a picture pack or a mod's large picture) and
  problem reports see.
* **Or by hand.** `"smallPicture": "mod:<id>/pictures/<file>.png"` names a hand-made version, exactly 320x200: the game
  takes it in place of the one it makes (its colours still go to the 96 entries of the palette). One of another size is
  said in the log and the game makes its own.
* **The large picture.** With the player setting *Mod pictures: Full* (`display.modPictures` `"full"`, the default,
  [SETTINGS.md](SETTINGS.md)) the PNG itself is drawn over the small one, sharp at any window size, as a
  [picture pack](PACKS.md#picture-packs)'s pictures are; with *Matched* the card shows the small picture, as the game's own cards are.
  A picture pack may replace a mod's picture too, by its name (its file named `mod_<id>_pictures_<file>.png`, the name
  in capitals with `:` and `/` as `_`, as the pack's names are kept).
* **The text.** The card's text is written in black over the picture; `"lightText": true` writes it in white, for a dark
  picture, and the picture fades toward dark when the options come, as the game's dark pictures do. Keep the part under the text (the top of the card window) plain enough to read.
* **When it cannot be shown.** A file that is not there, is not a PNG, is interlaced or is larger than 2560x1600 is
  said once in the log, and the card shows `pictureFallback` (one of the game's pictures), or no picture without one.
  The mod is still played.
* Two cards that show the same picture give it the same `pictureFallback`, `smallPicture` and `lightText`.

The Workshop's Pictures page (beta) shows each picture of a mod as the game will draw it, imports new ones and checks
them ([modding/DATA-MODS.md](modding/DATA-MODS.md#pictures-and-sounds-of-your-own)).

### Music (`music`)

A card may name a piece of music of the mod's own: `"music": "mod:wayside-shrine/sound/shrine.ogg"` (or, as before 1.3,
a path relative to the mod's folder: `"music": "sound/shrine.ogg"`). It plays while the card is shown, in
place of the game's piece, under the rules of [PACKS.md](PACKS.md#music-per-card): it starts when the card shows, the
next card with the same file keeps it playing, a card without music brings the game's piece back, a battle ends it,
music off in the game's options means none, and Alt-P holds it. A `.mid` file is played through the SoundFont
([PACKS.md](PACKS.md#midi-files-and-the-soundfont)); without one it is skipped. The file must be inside the mod's
folder; it is only played, never run. A [sound pack](PACKS.md) that maps the same card (`"card:<hex number>"` in its
`pack.json`) wins over the mod's music; of two mods the later one wins. Nothing of this goes into saved games: loading
a game shows its card again and its music starts again. The music works with or without a sound pack.

### Pages

A card runs its pages one after another until one leads to another card. A page is one of seven kinds:

```json
{ "id": "start", "text": "Some text.", "next": "more" }
{ "id": "ask", "text": "A question?", "options": [ ... ] }
{ "id": "roll", "chance": 25, "next": 366, "otherwise": "original" }
{ "id": "back", "ifPreviousCard": [2, 366], "next": "original", "otherwise": "roll" }
{ "id": "light", "if": { "not": { "knows": "saint:22" } }, "next": "saint", "otherwise": "vigil" }
{ "id": "climb", "test": { "attribute": "Agility" }, "next": "top", "otherwise": "fall" }
{ "id": "fight", "battle": { "foes": [ { "enemy": "enemy:7", "count": 4 } ] }, "won": "won", "beaten": "beaten" }
```

* **Text**: shown over the picture; the player reads it and continues to `next`.
* **Options**: the text with option lines under it; each option leads somewhere (below).
* **Chance**: no text; `next` with that chance in 100, else `otherwise`. It uses the game's random numbers.
* **ifPreviousCard**: no text; `next` when the card shown before this one is one of the numbers, else `otherwise`.
* **if**: no text and no `do`; `next` when the `if` holds (money, items, saints, an expression:
  [Conditions](#conditions-if)), else `otherwise`.
* **test**: no text and no `do`; a skill or attribute test ([Skill tests](#skill-tests)): `next` when it passes, else
  `otherwise`.
* **battle**: no text; a fight, then the page of its result ([Battles](#battles)).

`id` names a page for `next` (default `page1`, `page2` ...). A text page may also set its place on the picture:
`x`, `y` (pixels from the card window's corner, default 10, 10) and `width` (default 232).

### Options

```json
{ "text": "...drop a groschen into the bowl.", "if": { "groschen": 1 }, "do": { "groschen": -1 }, "next": "gift" }
```

* `text`: the option line.
* `if` (optional): what the party must have ([Conditions](#conditions-if)). Without the money the line is shown but
  cannot be chosen; when an item or saint test fails the line is left out. At least one option of a page has no `if`.
* `do` (optional): what choosing it does. A text page can have a `do` too.
* `next`: where it leads.
* `ifNoRoom` (optional, with a `giveItem`): where it leads instead when an item it gives found no member with room
  ([Items and saints](#items-and-saints)). A text page with a `giveItem` in its `do` may have one too.
* `test` and `otherwise` (optional, together): a skill or attribute test made when the option is chosen, after its `do`
  ([Skill tests](#skill-tests)): `next` when it passes, `otherwise` when it fails. Shift over the line shows its chance.

### Effects (`do`)

| key | |
|---|---|
| `florins`, `groschen`, `pfennigs` | money the party gets (negative: pays; never below nothing). 1 florin = 20 groschen, 1 groschen = 12 pfennigs |
| `hours` | hours that pass (up to 168), with everything the game does as time passes |
| `sound` | a sound of the mod's own, `"mod:<id>/sound/<file>.ogg"` (`.ogg` or `.wav`), played once when the page shows or the option is chosen (below) |
| `giveItem`, `takeItem`, `loseItems`, `keepItems`, `teachSaint` | an item or saint action ([Items and saints](#items-and-saints)); one in a `do` object |
| `addSkill`, `addAttribute`, `practice`, `injure`, `heal`, `days`, `until` | a change to the members or the time ([Skills, wounds and time](#skills-wounds-and-time)); one in a `do` object |
| `reputation`, `fame` | the party's standing at a place or its fame ([Standing and fame](#standing-and-fame)); one in a `do` object |
| `set`, `clear` | a value of the mod's own state ([Mod state](#mod-state)); one in a `do` object |
| `rejoin`, `dropAway` | after a battle, the members who left the field come back, or are lost ([Battles](#battles)); `true`, one in a `do` object |
| `startQuest`, `journal`, `endQuest` | a quest of the mod starts, moves its journal on, or ends ([Quests](#quests)); one in a `do` object |

A `do` object is done in this order: the money, the hours, then its one action. For more than one action, or
another order, `do` may be a list of such objects (up to 20), done one after another, with one `sound` in all:

```json
"do": [ { "takeItem": "item:58" }, { "hours": 1 }, { "teachSaint": "saint:22" } ]
```

A `sound` plays once, over the game's music and sounds (it does not stop them), when *Sound effects* are on in the game's
options. It needs no sound pack. A file that is not there or is larger than 200 MB is said in the log and nothing plays;
a sound may be at most 30 minutes long (the Workshop's check says so). The replay and saved games do not see it.

### Where a page leads (`next`, `otherwise`)

| value | |
|---|---|
| `"gift"` | the page of that id in this card |
| `366`, `2`, `12` ... | that card (a new card, one of the game's, the map) |
| `"original"` | the game's own card this card overrides, as if the mod were not there (overrides only) |
| `"previous"` | the card shown before this one |

### Battles

A battle page starts a fight inside the card, as the game's own road ambushes do: the battle is fought, and the card goes
on at the page of its result.

```json
{ "id": "fight",
  "battle": {
    "field": "road",
    "foes": [ { "enemy": "enemy:7", "count": { "from": 3, "to": 5 }, "quality": "lore / 4 + 1" } ]
  },
  "won": "won", "fled": "fled", "beaten": "beaten", "surrendered": "surrendered" }
```

| key | |
|---|---|
| `field` | where: `"road"` (the default: the road ambush's field), `"roadside"` (a stop on the road), `"camp"` (a camp in the open), `"street"` (a city street at night), `"alley"` (a city chase), or the game's field number 0 to 137 (`0x2F` is the road) |
| `foes` | one to three groups, each `{ "enemy": "enemy:<number>", "count": ..., "quality": ... }` |
| `enemy` | an enemy type, `enemy:0` to `enemy:81`; a mod that changes the type ([Enemies](modding/DATA-MODS.md#enemies)) changes these foes too. Or a mod's [new enemy type](#new-enemy-types) by its id, `"wayside-shrine:road-robbers"` |
| `count` | how many, 1 to 8; the groups together at most 8 |
| `quality` | 1 to 9 (default 1): the game's quality of the band, which picks the type's better or worse men and gear |
| `won`, `beaten` | where it leads after a won fight and after a lost one (needed) |
| `fled`, `surrendered` | where it leads after the party left the field, or gave up (optional: without one, `beaten`) |

**Amounts.** `count` and `quality` are each a whole number, an [expression](#expressions) (`"lore / 4 + 1"`), or a range
`{ "from": 3, "to": 5 }`, rolled with the game's random numbers just before the battle (3, 4 or 5, each as likely). A
number out of its limits is kept within them; a group that would go past 8 in all gets what is left, and a group with
nothing left is not fought. The check says when the highest counts together can pass 8: a battle holds the party's 5
places and 8 enemies, and more are not placed.

**The field.** The five names are fields the game's own cards fight on. Another number is allowed; the check warns when
that field has a setup of its own that a card's battle does not give it (a timer, reinforcement waves, the sabbat's
places, a mine's builder, or no map at all). Only two kinds of enemy can be drawn in one battle: three groups of three
different looks (their first figure and weapon) get a warning, as the third is drawn with another's figures.

**The result.** A won fight leads to `won`; a beaten party (everyone down, someone still breathing) to `beaten`; a party
that left the field through its edge to `fled` (also a battle that ended at the field's time or through a pit, as the
game's cards count them); a surrender to `surrendered`. When the whole party dies, the game is over, as in a battle of the
game's own.

**Members who left.** A member who left the field through its edge is away from the party, as in the game's ambushes. A
page after the battle says what becomes of them: `{ "rejoin": true }` brings them back (after a won fight, a flight, a
surrender), `{ "dropAway": true }` loses them for good (after a beaten fight the game's cards drop them). If the card
ends with members still away, they come back: the check and the Workshop warn about a result that reaches the end of
the card with neither.

**No save in the fight.** As in the game's ambushes, the battle's Game menu does not offer *Save Game*: the battle is
not kept on the disk, and a saved game is never in a card's fight. Saved on the result's page, the game saves as on any
page of a new card (its `savesAs`).

**In the Workshop.** The Records page of an enemy type lists the battles of the open project's cards that fight it, each
with its field, groups and results and a *Play card* button that starts the card at a city (a scenario, as for a try of
the type).

### Items and saints

A card gives, takes and tests the game's own items and saints by their ids: `item:<number>`, the item's number in the
game's list (`item:0` to `item:199`), and `saint:<number>` (`saint:0` to `saint:135`; a mod's [new saint](#new-saints) by its id). The names are not written in the
mod: they are the game's text, in the player's language. The Workshop's Records page lists every item and saint with
its number, and its Check names each id a mod uses, from your own game files. Each action runs the game's own rule for
it, under the rules preset being played, so a mod's candle is the game's candle and its Fixed fixes (an item given to the
whole party once, the chance of keeping each stack) apply as to the game's own cards.

| in `do` | example | |
|---|---|---|
| `giveItem` | `{ "giveItem": "item:58", "count": 2, "quality": 30, "to": "leader" }` | gives `count` (1 to 255, default 1) in one stack, of `quality` (1 to 99, default the item's own) |
| `takeItem` | `{ "takeItem": "item:58", "count": 1, "from": "anyone" }` | takes up to `count` (default 1); what is not carried is not taken and the card goes on |
| `loseItems` | `{ "loseItems": "leader" }` | the game's "things lost": heavy stacks always, light ones by Agility and Stealth; `"party"` also empties the purse, as in the game |
| `keepItems` | `{ "keepItems": "party", "percent": 50 }` | each stack is kept with that chance in 100 (the others are lost) |
| `teachSaint` | `{ "teachSaint": "saint:22", "to": "leader" }` | the member learns the saint (one known already: nothing) |
| `teachFormula` | `{ "teachFormula": "formula:12", "to": "best:Alchemy" }` | the member learns the formula: a game formula, `formula:0` to `formula:65`, or a mod's [new potion](#new-potions) by its id with a `grade` 1 to 3 (one known already: nothing) |

**Who.** `to`, `from` and the value of `loseItems` and `keepItems` name the member: `"leader"` (the default),
`"party"` (each present member: give, lose, keep, teach), `"anyone"` (take: from the first present member who has
one), a member's number 1 to 5 in the party's order (a member who is not there gets and loses nothing), or a member a
test picked: `"best:Religion"`, `"worst:Agility"` (the able member with the highest or lowest skill or attribute) and
`"chosen"` (the member the card's last test or pick chose, [Skill tests](#skill-tests)).

**A full pack.** A pack holds 64 stacks. When the member's pack has no room for the item (64 stacks and none it joins),
the item goes to the next present member with room, in the party's order. When nobody has room it is not given, and the
option's (or the page's) `ifNoRoom` leads on instead of `next`; without one the card goes on as written. (The game's own
cards lose such an item without a word; a mod's never does.)

**$ItemName.** After a `giveItem`, a `takeItem` or a `has`, the text may say `$ItemName`: the item's name in the
player's language. A saint has no such name: write it in the mod's own words.

### New items

A mod can add items of its own, in its `records/items.json` beside any changes to the game's items. A new item is one of
the game's items, its **stand-in**, under the mod's own name and fields. It keeps the stand-in's type and kind bits: what
it is (a weapon of a kind, an armour, a tool), and what it does in a battle or on a member. Its id is the mod's id, a
colon and a name of lower-case letters, digits and `-`:

```json
// records/items.json of the wayside shrine
{
  "wayside-shrine:pilgrim-badge": { "standIn": "item:60", "name": "Pilgrim's badge", "shortName": "Badge", "value": 8, "notTraded": true }
}
```

| field | | |
|---|---|---|
| `standIn` | required | the game item it stands in for, `"item:<number>"` |
| `name` | required | 20 letters at most |
| `shortName` | | 10 letters at most; without it, the name's first 10 |
| `value`, `weight`, `quality`, `rarity` | | as the game's items ([RECORDS.md](modding/RECORDS.md#items)); without them, the stand-in's |
| `notTraded` | | `true`: shops neither buy nor sell it; `false`: they do; without it, as the stand-in |

* **Not every item can stand in.** The game and its cards test some items by their number: the ropes (15 and 59), the
  lockpick (64), the horse (67), the alchemy ingredients (72 to 94), the potions (95 to 116), the guilds' papers (120 to
  128), the quest items (129 to 149) and the relics (150 to 171); 172 to 199 are empty slots. A new item has its own
  number, so it would never do what they do, and without the mod the stand-in would suddenly start doing it: the check
  refuses them. Every other item can stand in. (A mod cannot set a new item's `type`, `kinds` or `tradeBits`: those are
  the stand-in's.)
* **Its number.** The game numbers new items from 200 on, in the played mods' load order, 55 in all at most (the game's
  item list holds 255). A mod whose new items would pass 55 is left out whole, with a line in the log.
* **Its cards.** Cards name it by its id: `{ "giveItem": "wayside-shrine:pilgrim-badge" }`, `{ "has": "wayside-shrine:pilgrim-badge", "who": "anyone" }`,
  `takeItem`. A card may name another mod's new item; the mod is then played only with that mod before it. An
  [expression](#expressions) cannot name a new item yet (`has(anyone, item:58)` takes only the game's items): use `has` in an `if`.
* **Where it is found.** Only the mod's cards give it (and the Workshop's Try): shops never stock a new item and random loot
  never draws one. Once given it is an item like any: it can be carried, dropped, stored, sold (unless not traded), used
  in a battle as its stand-in is, and lost.
* **Its name in other languages.** The name and short name are texts of the mod: `mod-<mod>-item-<name>-name` and
  `-short` in the mod's translation (`mod-wayside-shrine-item-pilgrim-badge-name = …`); the Workshop's *Copy keys* lists them.
* **Saved games.** A `.SAV` holds the stand-in wherever the new item is (a pack, a city's store, a battle's loot), and the
  companion file where the new item is. Loaded with the mod, the new item is back; without it, the stand-in is there (the
  badge is an iron spike), and the game plays on ([Saved games of a modded game](#saved-games-of-a-modded-game)).

**In the Workshop.** On the Records page, with the mod open, *Items* ends with **New items**: each of the mod's new items
with its fields (empty: the stand-in's), its stand-in picked by name (the items that cannot stand in are greyed, with the
reason), *Remove*, and *Carry it there*, which starts the game with the first member carrying it at a city's gate or at one
of the mod's cards. *Add a new item* makes one standing in as the item chosen in its *Stand-in* list, which starts at the
iron spike (`item:60`, the example's: an ordinary item), never at the item shown; the line under the list says what the
chosen stand-in makes the new item (a hand weapon fights as one, an armour is worn as one). *Load a saved game without the mod* and
*…with the mod* open the game's load screen on the Try's saved games, so a game saved while carrying the item can be
loaded both ways.

### New enemy types

A mod can add enemy types of its own, in its `records/enemies.json` beside any changes to the game's enemies. A new type is
one of the game's types, its **base**, with sheets of its own: copies of the base's sheets, one per variant. It keeps what
the base looks like and how it fights (its figures and colours, the weapons it may carry, whether it shoots or casts
spells); the mod gives its name and the numbers on its sheets. Its id is the mod's id, a colon and a name of lower-case
letters, digits and `-`:

```json
// records/enemies.json of the wayside shrine
{
  "wayside-shrine:road-robbers": { "base": "enemy:7", "name": "Road robber", "attributeAgility": 22, "armourQuality": 15,
                                   "variants": { "3": { "armourQuality": 25 } } }
}
```

| field | | |
|---|---|---|
| `base` | required | the game type it copies, `enemy:0` to `enemy:81` |
| `name` | required | 20 letters at most |
| the numbers of an enemy's record | | `attributeStrength`, `skillEdgedWeapons`, `armour1`, `weapon1`, `weaponQuality` … as the game's enemies ([RECORDS.md](modding/RECORDS.md#enemy-types)); on every sheet; without them, the base's |
| `variants` | | `{ "<n>": { <numbers> } }`: numbers for one variant's sheet only, `"1"` to the base kind's number of variants |

* **Its own sheets.** A change to a game enemy reaches every type that shares its kind; a new type's sheets are its own, so
  its numbers change no game enemy, and another mod's change to the base does not reach it. The rules the game ties to a
  sheet's number (which troops keep their missiles, the training of the monks, alchemists, dwarves and the Overseer, the
  Hell Locust's potion, the knights' mark on one battlefield, one Leader's colours) treat the copies as the base's sheets,
  so a new type fights exactly as its base. (A mod cannot set a new type's `template`, `weapons`, `usesMissiles` or
  `castsSpells`: those are the base's.)
* **Its number.** The game numbers new types from 82 on and their sheets from 71 on, in the played mods' load order. A
  battle keeps a kind's sheet number in one byte, so all the played mods' new types may take 185 sheets; a type takes one
  per variant of its base's kind (1 to 5). A mod whose types would pass it is left out whole, with a line in the log naming
  how many sheets it needs.
* **Its cards.** A battle page names it by its id: `{ "enemy": "wayside-shrine:road-robbers", "count": 3 }`. A card may name
  another mod's new type; the mod is then played only with that mod before it. Each new type is a look of its own in a
  battle (the battle shows two enemy looks at once).
* **Where it fights.** Only in the mods' cards' battles (and the Workshop's Try): the game's own encounters and battles never
  bring a new type.
* **Its name in other languages.** The name is a text of the mod: `mod-<mod>-enemy-<name>-name` in the mod's translation
  (`mod-wayside-shrine-enemy-road-robbers-name = …`); the Workshop's *Copy keys* lists it. The battle's information screen
  (E) shows it.
* **Saved games.** Nothing of a new type is written into the `.SAV`. A card's battle is fought inside the card and cannot be
  saved in the middle, as the game's road ambushes cannot, so no saved battle holds one.

**In the Workshop.** On the Records page, with the mod open, *Enemy types* ends with **New enemy types**: each of the mod's
new types with its name, its base picked by name (with the sheets a copy takes), the sheet its numbers go on (every sheet,
or one variant's), every number in a box (empty: the base's, shown beside it), *Remove*, and *Fight a band*, which starts the
game in a battle on the road against a band of it. *Add a new enemy type* makes one copying the type shown.

**Its figures.** A new type looks like its base until the mod draws it anew: a `figures/` folder holds, for the new type
and for any of the game's types the mod redraws, one PNG per animation, laid out as the game's frames and drawn in the
game's colours. Only the pictures change: the type fights as before. The Workshop writes the game's frames as templates
to draw over. All of it is on [modding/FIGURES.md](modding/FIGURES.md).

### New saints

A mod can add saints of its own, in its `records/saints.json` beside any changes to the game's saints. A new saint is on one
of the game's saints, its **base**: a prayer to it does what a prayer to the base does, under the base's own conditions. The
mod gives its name, short name, description, one of the prayer screen's pictures and its numbers. Its id is the mod's id, a
colon and a name of lower-case letters, digits and `-`:

```json
// records/saints.json of the wayside shrine
{
  "wayside-shrine:travellers-patron": { "base": "saint:81", "name": "St. Wayfarer", "shortName": "Wayfarer",
                                        "description": "Patron of those on the roads.", "feastDay": 200, "background": 3 }
}
```

| field | | |
|---|---|---|
| `base` | required | the game saint whose prayer it has, `saint:0` to `saint:135` |
| `name` | required | 23 letters at most |
| `shortName` | | 12 letters at most (the prayer pop-up's line); without it, the name's first 12 letters |
| `description` | | 348 letters at most, shown on the prayer screen; without it, none |
| `background` | | the prayer screen's picture, 0 to 13, as the game's saints have them; without it, the base's |
| `feastDay`, `minFavor`, `maxFavor`, `minVirtue`, `baseChance` | | as for a game saint ([RECORDS.md](modding/RECORDS.md#saints)); without them, the base's |

* **The base's prayer.** What a prayer does, whom it may be said for, and its conditions are the base's: a saint on saint 2
  still needs an able woman in the party, one on saint 27 or 30 teaches the other of the two, and one on a saint whose
  prayer differs between the rules presets follows the preset as the base does. Two saints on one base share what the base
  keeps running (a second prayer renews it, as praying to the base again would). The Workshop's Check notes each of these.
  (A mod cannot set `use`: whom the prayer is for is the base's.)
* **Its own record.** The numbers it does not set are the base's as the game has them: another mod's change to the base
  does not reach it.
* **Its number.** The game numbers new saints from 136 on, in the played mods' load order. A character's known saints are
  160 bits, so all the played mods may add 24 saints; a mod whose saints would pass it is left out whole, with a line in the
  log.
* **Its cards.** `teachSaint` and the `knows` test name it by its id: `{ "teachSaint": "wayside-shrine:travellers-patron" }`,
  `{ "knows": "wayside-shrine:travellers-patron" }`. A card may name another mod's new saint; the mod is then played only
  with that mod before it. An [expression](#expressions)'s `knows(m, saint:N)` takes the game's saints only: use the `knows`
  test for a new saint.
* **Where it is known.** Only where the mods' cards teach it: the game's monasteries, hermits, libraries and new characters
  never give one. A member who knows it finds it on the character sheet's Saints scroll after the game's saints, and prays to
  it there, on the prayer screen as for a game saint. Without a mod that adds saints the scroll is as the game's.
* **Its name in other languages.** Name, short name and description are texts of the mod:
  `mod-<mod>-saint-<name>-name`, `-short` and `-desc` in the mod's translation; the Workshop's *Copy keys* lists them.
* **Saved games.** The `.SAV` never holds a new saint ([Saved games](#saved-games-of-a-modded-game)).

**In the Workshop.** On the Records page, with the mod open, *Saints* ends with **New saints** (how many the mod adds, of
24): each with its name and id, its base picked by name, the notes on its base, its texts and numbers in boxes (empty: the
base's, shown beside it), *Remove*, and *Pray at the church*, which starts the game at a city's church with the first member
knowing the saint and praying to it, on its feast day if asked. *Add a new saint* makes one on the saint shown.

### New potions

A mod can add potions of its own, in its `records/formulae.json` beside any changes to the game's formulae. A new potion is on
one of the game's potions, its **base** (items 95 to 116): drunk or thrown in battle, it does what the base does. Its item is
the base's under its own name, short name, value and weight, and it has three formulae of its own, grades 1 to 3. Its id is
the mod's id, a colon and a name of lower-case letters, digits and `-`:

```json
// records/formulae.json of the wayside shrine (the grades shortened here)
{
  "wayside-shrine:pilgrims-draught": { "base": "item:115", "name": "Pilgrim's draught", "shortName": "Draught", "value": 360,
    "grades": [ { "mysticNumber": 71, "risk": 0, "ingredient1Count": 1, "ingredient1Item": 77, "ingredient2Count": 1, "ingredient2Item": 83 },
                { "mysticNumber": 80, "risk": 0, "ingredient1Count": 1, "ingredient1Item": 77 },
                { "mysticNumber": 88, "risk": 0, "ingredient1Count": 1, "ingredient1Item": 83 } ] }
}
```

| field | | |
|---|---|---|
| `base` | required | the game potion whose effect it has and whose item record it takes, `item:95` to `item:116` |
| `name` | required | 20 letters at most |
| `shortName` | | 10 letters at most; without it, the name's first 10 letters |
| `value`, `weight` | | as for an item; without them, the base's |
| `grades` | required | a list of three formulae, grades 1 to 3, as below |

Each grade is a formula, with the numbers of a game formula ([RECORDS.md](modding/RECORDS.md#formulae)): `mysticNumber`
(required), `risk` (0 to 2, required), and up to five ingredients, `ingredient1Count` and `ingredient1Item` to
`ingredient5Count` and `ingredient5Item` (items 72 to 94, the slots filled in order, at least one). It may also give a `name`
(26 letters; without it, the potion's name), a `shortName` (11 letters; without it, the potion's short name) and a
`description` (79 letters, shown at the bench; without it, none).

* **The base's effect.** What it does is the base's: a potion on a drunk potion is drunk from the character sheet, one on a
  thrown potion (95 to 104, not 97) has its own line in the battle's Throw list after the game's and throws the base's
  effect, and one on potion 97 does nothing when used, as the base. Two potions on one base share what the base keeps
  running. Where what the base does differs between the rules presets, the potion follows the preset as the base does. The
  Workshop's Check notes each of these.
* **An item too.** Each new potion is also one of the played mods' [new items](#new-items), numbered after its own mod's
  other new items, and counts against their 55. A card gives, takes and tests it by its id, as a new item.
* **Its formulae.** The game numbers new formulae from 66 on, three to a potion, in the played mods' load order: 20 potions
  in all. A mod whose potions would pass it, or whose items would, is left out whole, with a line in the log. The game's own
  random formulae (alchemists, new characters) never give one.
* **Its cards.** `teachFormula` and the `knowsFormula` test name a new potion by its id and a `grade` 1 to 3:
  `{ "teachFormula": "wayside-shrine:pilgrims-draught", "grade": 1, "to": "best:Alchemy" }`. A game formula is
  `formula:N`, without a grade. A card may name another mod's new potion; the mod is then played only with that mod before
  it. An [expression](#expressions) has no formula test: use `knowsFormula`.
* **Where it is known.** A member knows new formulae in a list of their own, beside the game's: the alchemy bench and the
  character sheet's Formulae scroll list them after the game's, and knowing one counts as knowing alchemy at camp.
* **Its names in other languages.** The potion's name and short name are texts of the mod as a new item's
  (`mod-<mod>-item-<name>-name`, `-short`); each formula's name, short name and description are
  `mod-<mod>-formula-<name>-<grade>-name`, `-short` and `-desc`. The Workshop's *Copy keys* lists them.
* **Saved games.** The `.SAV` never holds a new potion or a new formula ([Saved games](#saved-games-of-a-modded-game)).

**In the Workshop.** On the Records page, with the mod open, *Formulae* ends with **New potions** (how many the mod adds, of
20, and how many items they and its new items take, of 55): each with its name and id, its base picked by name, the notes on
its base, its item's fields and its three formulae in boxes (the base's beside each), *Remove*, and *Open the alchemy bench*,
which starts the game at the first member's bench knowing the potion's formulae and carrying a grade's ingredients. *Add a
new potion* makes one on the potion of the formula shown, its formulae the base's to start with.

### Conditions (`if`)

An option's `if` and an `if` page ask what the party has. An `if` is an object, whose keys must all hold, or an
[expression](#expressions) in quotes that says yes or no (`"if": "fame >= 100 and skill(leader, Religion) > 30"`;
when it says no, the line is left out):

| key | example | holds when |
|---|---|---|
| `florins`, `groschen`, `pfennigs` | `{ "groschen": 1 }` | the party has that much money (an option is then shown greyed without it) |
| `has` | `{ "has": "item:58" }` | the member carries one (a potion's known formula does not count) |
| `count` | `{ "has": "item:58", "count": 3 }` | ... at least that many, all stacks together |
| `quality` | `{ "has": "item:58", "quality": 30 }` | ... the best of them at least that quality |
| `knows` | `{ "knows": "saint:22" }` | the member knows the saint (a game saint, or a mod's [new saint](#new-saints) by its id) |
| `knowsFormula` | `{ "knowsFormula": "wayside-shrine:pilgrims-draught", "grade": 1 }` | the member knows the formula (a game formula `formula:N`, or a mod's [new potion](#new-potions) by its id with its `grade`) |
| `state` | `{ "state": "blessed" }`, `{ "state": "blessed", "at": "city:7" }` | a flag of the mod's state is yes (here, or at a place: [Mod state](#mod-state)) |
| `not` | `{ "not": { "knows": "saint:22" } }` | the opposite of one test (`has`, `knows`, `knowsFormula` or `state`) |
| `who` | `{ "has": "item:58", "who": "anyone" }` | whose: `"leader"` (default), `"anyone"` (one present member has them all), a member's number 1 to 5, `"best:<skill>"`, `"worst:<skill>"` or `"chosen"` |

### Skill tests

A test asks one member's skill or attribute, as the game's own cards do:

```json
{ "text": "...kneel at the shrine and pray a while.",
  "test": { "skill": "Religion", "who": "best", "chance": "skill(chosen, Religion) + 15" },
  "next": "blessed", "otherwise": "prayer" }
```

| key | |
|---|---|
| `skill` or `attribute` | what is tested: one of the game's skills (`EdgedWeapons`, `ImpactWeapons`, `FlailWeapons`, `Polearms`, `ThrownWeapons`, `Bows`, `MissileDevices`, `Alchemy`, `Religion`, `Virtue`, `SpeakCommon`, `SpeakLatin`, `ReadWrite`, `Healing`, `Artifice`, `Stealth`, `Streetwise`, `Riding`, `Woodwise`) or attributes (`Endurance`, `Strength`, `Agility`, `Perception`, `Intelligence`, `Charisma`, `DivineFavor`) |
| `who` | who is tested: `"best"` (the default: the able member best at it), `"worst"`, `"leader"`, `"chosen"`, a member's number 1 to 5, or `"best:<other>"` (the best at another skill or attribute) |
| `chance` | the chance: a whole number 1 to 99, or an [expression](#expressions) giving a number; default the member's skill or attribute |
| `practice` | a skill only: `false` keeps the test from practising the skill (default `true`) |

* **The member.** `best` and `worst` pick among the able members, as the game's party queries do: the first in the
  party's order wins a tie. The member tested becomes the card's **chosen** member: the text names them `$ChosenOneName`
  (and `$he`, `$his` ...), and a later `who` or expression can say `chosen`. When nobody is able the test fails without
  a roll.
* **The roll.** The chance is kept between 1 and 99, and a roll of 0 to 99 from the game's random numbers passes when it
  is at most the chance: exactly the game's own cards' rule, so a chance of 40 passes 41 times in 100, 1 is never
  hopeless and 99 is sure.
* **Practice.** A skill test practises its skill, passed or failed, as most of the game's tests do: the game's
  learning-by-doing rule at its usual chance (after a success more often than after a failure), under the rules preset's
  practice setting. `"practice": false` leaves it out. An attribute is not practised.
* **Shift.** Holding Shift over an option with a test shows its chance and the member who would be tested, as for the
  game's own cards. Looking draws no random number.

### Expressions

An expression is a short formula in quotes: a test's `chance` (a number) or an `if` (yes or no). It reads the party
and the world through the game's own rules, and changes nothing: it draws no random number.

* Whole numbers, `+ - * /` and `%` (the remainder), brackets, the comparisons `< <= > >= == !=`, and `and`, `or`,
  `not`. Division drops the fraction (`7 / 2` is 3); a division by 0 gives 0.
* At most 200 characters and 64 parts. Every name and every value is checked when the mod loads, with the column of a
  mistake.

| names | gives |
|---|---|
| `skill(m, Religion)`, `attr(m, Strength)`, `attrMax(m, Strength)` | a member's skill, attribute, attribute maximum |
| `able(m)`, `female(m)` | yes or no |
| `has(m, item:58)`, `count(m, item:58)`, `knows(m, saint:22)` | a member carries one, how many, knows the saint (`m` may be `anyone`) |
| `maxSkill(S)`, `minSkill(S)`, `avgSkill(S)`, `maxAttr(A)`, `minAttr(A)`, `avgAttr(A)` | the able members' highest, lowest and average (the game's party queries) |
| `size`, `fame`, `money` | the members present, the party's fame, the purse in pfennigs |
| `lore` | the game's lore rating of the party, 1 to 10, with which its own cards size their bands |
| `hour`, `day`, `month`, `year`, `night`, `difficulty` | the time (`night`: yes or no), and the difficulty 0 (Basic) to 2 (Expert) |
| `reputation`, `reputation(city:3)` | the party's standing here (on the road: the nearest city) or at a place, -99 to 99 |
| `standingBand`, `standingBand(city:3)` | the game's band of that standing: 0 (51 or more) to 5 (-75 or less) |
| `inCity`, `citySize`, `festival`, `hasBuilding(Cathedral)` | the party is in a city (yes or no); its size as the game's city record holds it (the Records page's Cities, Size), its festival is within 14 days, it has the building (`Fortress`, `Docks`, `Slums`, `Mint`, `TownHall`, `Barracks`, `University`, `Monastery`, `Cathedral`, `Pawnshop`); outside a city 0 or no |
| `today` | the day, as a whole number that grows by 1 each day (for a date: `today - state.lastVisit >= 7`) |
| `state.visits`, `state.blessed(city:7)` | a value of the mod's own state ([Mod state](#mod-state)) |
| `quest.pilgrimage.active`, `.started`, `.done`, `.failed`, `.expired`; `quest.pilgrimage.daysLeft` | where a quest of the mod stands (yes or no), and the days left before its deadline ([Quests](#quests)) |
| `min(a, b)`, `max(a, b)`, `clamp(low, high, v)`, `abs(v)` | the usual |

A member `m` is `leader`, `chosen`, `member(1)` to `member(5)`, `best(Religion)` or `worst(Agility)`. In an expression
`best(...)` and `worst(...)` only look: they do not make anyone the chosen member.

The game's own place values are only read: an expression never changes them, and the game's own events and its flags
of places are not offered (they hold the game's quests and story).

### Skills, wounds and time

Each runs the game's own rule, under the rules preset being played. The member is named as for items: `"leader"`
(default), `"party"` (every present member, the game's own way), a member's number, `"best:<skill>"`, `"worst:<skill>"`,
or `"chosen"`.

| in `do` | example | |
|---|---|---|
| `addSkill` | `{ "addSkill": "Religion", "by": 2, "to": "chosen" }` | the skill changes by `by` (-99 to 99, not 0), kept in 0 to 99, with the game's notice of the change |
| `addAttribute` | `{ "addAttribute": "DivineFavor", "by": 1, "to": "party" }` | the attribute changes, kept in 1 to 99 and under its maximum |
| `practice` | `{ "practice": "Healing", "who": "best:Healing", "success": true }` | the game's learning by doing, after a success (default) or a failure (`"success": false`) |
| `injure` | `{ "injure": "chosen", "strength": 1, "endurance": 2, "times": 10 }` | the game's wound rule: at least `strength` and `endurance` lost (default 0), more with a larger `times` (1 to 100, default 10) |
| `heal` | `{ "heal": "party", "attribute": "Endurance", "percent": 50 }` | that much (1 to 100) of what the attribute lacks comes back (default Endurance) |
| `days` | `{ "days": 2 }` | whole days pass (1 to 30), as on the game's own cards |
| `until` | `{ "until": 6 }` | hours pass until that hour (0 to 23; the next day's when it has passed) |

### Standing and fame

| in `do` | example | |
|---|---|---|
| `reputation` | `{ "reputation": [1, 3] }`, `{ "reputation": [-1, -2], "at": "city:12" }` | the game's own change of standing: with a chance of 100 minus the present standing (without the sign) in 100, it rises by 1 to 3 (or falls by 1 to 2), kept in -99 to 99 |
| `fame` | `{ "fame": 2 }`, `{ "fame": -1 }` | a prize of the game's sizes 1 to 5 (3, 10, 25, 64 or 200 fame; two thirds at Basic, half again at Expert), or a cost of size 1 to 4 (1, 2, 4 or 15 fame, more for a famous party) |

* **Where.** `reputation` changes the standing where the party is; on the road, at the nearest city, as the game's road
  cards do. `"at"` names a place: `"city:0"` to `"city:91"` or `"place:0"` to `"place:413"` (the Records page lists them).
  The two numbers have the same sign, the smaller first, at most 50 (the most the game's own cards use).
* **A fame cost under the Original preset.** The game's own fame-cost rule has a bug in the original program: the fame
  becomes the cost minus the fame instead of the fame minus the cost, so a famous party falls far below nothing. A mod's
  `fame` cost runs the same rule, so **under the Original preset the original's bug applies to it**, exactly as to the
  game's own cards; under Fixed and Restored (and most players play Fixed) the cost is simply taken off
  ([ORIGINAL_BUGS.md](faithfulness/ORIGINAL_BUGS.md), `FixFameCost`). The Workshop's Check notes every fame cost.

### Mod state

A mod can remember things in a game: how often the party came by, whether something happened at a city, the day of
a visit. It declares each value once, at the top of `mod.json`:

```json
"state": {
  "visits":    { "kind": "counter" },
  "blessed":   { "kind": "flag", "scope": "place" },
  "lastVisit": { "kind": "date" }
}
```

| `kind` | holds | at first |
|---|---|---|
| `flag` | yes or no | no |
| `counter` | a whole number, -999999 to 999999 | 0 |
| `date` | a day, as `today` gives it | 0 (never) |

`scope` is `"game"` (the default: one value for the whole game) or `"place"` (one value for each city or place). A name
is a letter, then letters and digits (at most 32); a mod declares at most 64. Each mod's names are its own: two mods
never share a value.

| in `do` | example | |
|---|---|---|
| `set` | `{ "set": "visits", "to": "state.visits + 1" }`, `{ "set": "seen", "to": true }`, `{ "set": "lastVisit", "to": "today" }` | `to` is `true` or `false` for a flag, a whole number for a counter or a date, or an [expression](#expressions) of the same kind |
| `set` ... `for` | `{ "set": "blessed", "to": true, "for": { "days": 30 } }` | the value is back at its default after that time (`"days"` 1 to 365, or `"hours"` 1 to 8760), without a card running |
| `clear` | `{ "clear": "blessed" }` | back to the default now |
| `at` | `{ "set": "blessed", "to": true, "at": "city:7" }` | for a value per place: where (default here; on the road the nearest city, as for `reputation`) |

A card reads the values in an [expression](#expressions), `state.visits >= 2`, `state.blessed`, `state.blessed(city:7)`,
`today - state.lastVisit >= 7`, or in an `if` object, `{ "state": "blessed" }`. A name the mod does not declare, a value
of the wrong kind or a place for a value of the whole game is refused when the mod loads.

**Where it is kept.** In the saved game's companion file, `DKSAVE<n>.MODS.JSON`, under the mod's id ([Saved
games](#saved-games-of-a-modded-game)): never in the `.SAV`, and never in the game's own table of 300 events, which stays
the game's. The original game, and this program without the mod, load the save as before.

* **Without the mod.** A game loaded without the mod keeps the mod's state as it was, unused, and writes it again into
  every later save: when the mod is back, so is its state.
* **A new version of the mod.** A value is read back only when its name is still declared with the same kind and scope;
  each one dropped is a line in the log (`wayside-shrine 1.2: "visits" is now a flag, not a counter; its saved value 2 is
  dropped`). A name new in the update starts at its default.
* **A save without its companion file** (deleted, or written by the original game since): every value is at its
  default. The `.SAV` cannot tell that the file was ever there, so no message says so.
* **A new game** starts with every value at its default.

The Workshop's Check lists the declared values and every card that sets or reads them, and notes a value no card sets
(always its default) or none reads.

### Quests

A quest is a task the party takes on, with a title, a journal that follows it, and perhaps a deadline: "pray at three
shrines within forty days". A mod declares its quests once, at the top of `mod.json`, beside `state`:

```json
"quests": {
  "pilgrimage": {
    "title": "A pilgrimage to three shrines",
    "journal": {
      "asked": "The old pilgrim asked you to pray at the wayside shrines before the gates of three other cities, within forty days.",
      "one": "You have prayed at one of the three shrines. Two remain.",
      "done": "You prayed at three shrines in time, and the old pilgrim blessed you for it.",
      "late": "Forty days passed before you had prayed at three shrines."
    }
  }
}
```

A quest's id is a letter, then letters and digits (at most 32); a journal entry's name may also hold `-` and `_`. A quest
has a `title` and at least one journal entry (at most 32); a mod declares at most 32 quests. What the quest needs to
remember besides (which shrines were visited, how many) is the mod's own [state](#mod-state).

| in `do` | example | |
|---|---|---|
| `startQuest` | `{ "startQuest": "pilgrimage", "expires": { "days": 40 }, "entry": "asked" }` | the quest starts now, at its journal entry `entry` (default: the first written), with a deadline `expires` (`"days"` 1 to 365 or `"hours"` 1 to 8760; none when left out) |
| `journal` | `{ "journal": "pilgrimage", "entry": "one" }` | the journal moves on to that entry (while the quest is active, or has expired) |
| `endQuest` | `{ "endQuest": "pilgrimage", "outcome": "done", "entry": "done" }` | an active quest ends as `"done"` or `"failed"`, its journal at `entry` if one is given |
| `endQuest` ... `forget` | `{ "endQuest": "pilgrimage", "forget": true }` | the quest goes back to "not started", whatever its status, and nothing of it is kept: it may be started again |

A quest is started **once per game**: starting one that is active or already over does nothing (its deadline and journal
stay as they are). A mod that wants a quest to be taken again ends it with `forget` first.

A card reads where a quest stands in an [expression](#expressions): `quest.pilgrimage.active`, `.done`, `.failed`,
`.expired`, `.started` (it was started, whatever came after) say yes or no, and `quest.pilgrimage.daysLeft` gives the
days left before its deadline, rounded up, while it is active (0 otherwise).

**The deadline.** A quest still active when its deadline comes is **expired** from that hour on: no card has to run, and
nothing in the game's own clock is changed for it (the game reads the deadline when it reads the quest). An expired quest
cannot be ended any more, but its journal may still move on, to say how it ended. A mod sees it the next time one of its
cards runs, with `quest.pilgrimage.expired`, as the pilgrim does when the party comes back too late. A card that starts
by itself when a deadline passes is not offered yet.

**Where it is kept.** As the mod's state: in the saved game's companion file, under the mod's id (`"quests"`: each started
quest's status, the hours it started and ends, and its journal entries by name), never in the `.SAV` or the game's own
table of 300 events. The game has no quest screen of its own, and a mod's quest adds none: the player follows it through
the cards' pages. The Workshop shows it (below).

* **A new version of the mod.** A quest no longer declared is dropped, with a line in the log; so is a journal entry the
  quest no longer has. Its other entries, its status and its deadline are kept.
* **Without the mod**, **a save without its companion file** and **a new game**: as for the [state](#mod-state). Without
  the companion file, no quest is started.

**In the Workshop.** The Records page's **State and quests** shows each quest with its title and journal entries, the
cards that start, move and end it, and the check's notes (a quest no card starts, one no card ends, an entry no card
reaches). Below, the games saved while trying the mod, each with its quests (status, start, deadline, days left, the
journal now and before) and values. **Try a quest** starts the game on one of the mod's cards with a quest where you
choose (not started, active with so many days left, past its deadline, done or failed), its journal at an entry, and the
mod's values set, as if earlier cards had set them.

### Encounters

A mod's card can be **met on the road**: on the travel map, when the game has decided that the party meets something, a
mod's encounter may be what it meets. A mod lists its encounters at the top of `mod.json`, beside `cards`; each starts one
of the mod's own new cards:

```json
"encounters": [
  { "card": 366, "terrain": ["road", "woods"], "when": "day", "weight": 2, "notAgainDays": 7, "if": "fame >= 50" }
]
```

| field | | |
|---|---|---|
| `card` | required | the mod's new card it starts (366 and up) |
| `terrain` | required | where: `plains`, `tidalMarsh`, `marsh`, `geest`, `lightGeest`, `woods` (terrains 12 to 17), `road`, or a terrain's number, 0 to 29 |
| `when` | `"any"` | `"day"`, `"night"` or `"any"` |
| `weight` | 1 | how many entries of the terrain's own table it counts as, 1 to 30 |
| `notAgainDays` | none | once met, not met again for so many days (1 to 365) |
| `if` | none | what must hold, as a page's [`if`](#conditions-if) (an expression or a test); no random numbers |
| `placement` | `"road"` | the travel map's roll, the only one for now |

**How it is met.** How often the party meets something on the map stays the game's own; a mod changes only *what* is met.
The game first tries its own quest and night encounters, unchanged. Then each terrain has a table of so many entries:
the road 29, the woods 16, a marsh 17, tidal marsh 9, and so on. When encounters of the played mods apply there (the
terrain named, the time of day right, the `if` holding, not met within their days), the roll counts their weights as that
many more entries: on the road, an encounter of weight 2 is met 2 times in 31. When the roll falls on the game's own
entries, the game rolls its table as it always does, so its own encounters keep their odds between them. When no mod
encounter applies, nothing is asked and the game draws exactly as the original.

**Where the game meets nothing** (the plains, the rivers, fords, bridges, castles and cities), an encounter counts against
an empty table of 20: weight 1 there is met 1 time in 21, and the other 20 times nothing happens, as before. So a mod that
names `29` (a city's square on the map), `28` (a castle's) or `27` (a bridge) can be met right beside a city, a castle or on a bridge; name only the
terrains you mean.

**Back to the map.** While the encounter's cards run, the place nearest the party is "here" (`$PlaceName` names it), as for
the game's own road encounters. When they lead back to the map (`"next": 12`, or `"previous"` from the first card), the
party is put back in the open country, where it was met, as the game's own road cards do. A card that leads elsewhere (into
the nearby city's gate, say) is left alone: the party goes there. The encounter's card should save as the map
(`"savesAs": 12`): a game saved in it and loaded without the mod then wakes on the map where the party stood; the mod check
warns about any other.

**Where it is kept.** When an encounter with `notAgainDays` was last met, in the saved game's companion file under the
mod's id (`"encountersMet"`), and whether a game was saved in an encounter's cards (`"encounterUnderWay"`); nothing in the
`.SAV`. River trips, the streets at night and the camp have no mod encounters yet.

**In the Workshop.** The Records page's **State and quests** lists each encounter: its card, terrains, time, weight with
its share on each terrain, its days and its `if`, with the check's notes. **Try** starts the game on the encounter's card
as if it had just been met on the map, at day or night as it asks, so the way back to the map can be tried too.

### Attachments

A mod can **add a line to a game card's menu**: at the city gate, say, "...stop at the old pilgrim's shrine by the road."
leads to one of the mod's own cards, while the gate's own lines stay as they are. The places a line can be added are called
*ways in*; a mod lists its lines at the top of `mod.json`, beside `cards`:

```json
"attachments": [
  { "at": "cityGate", "when": "day", "card": 366, "text": "...stop at the old pilgrim's shrine by the road.", "if": "fame >= 0" }
]
```

| field | | |
|---|---|---|
| `at` | required | the way in, from the table below |
| `card` | required | the mod's new card the line leads to (366 and up) |
| `text` | required | the line's words: one line of printable ASCII, up to 120 characters; `$Names` are filled in as in a page's text |
| `when` | `"any"` | `"day"` (the way in's day card), `"night"` (its night card) or `"any"` (both) |
| `if` | none | the line is shown only while this holds, as a page's [`if`](#conditions-if); no random numbers. A line whose `if` does not hold is not shown at all |
| `hint` | "Success is assured." | what Shift over the line says |

| way in | day card | night card |
|---|---|---|
| `cityGate` | 2, the city gate | 3, the gate at night |
| `citySquare` | 18 (0x12), the city square | 25 (0x19), the square at night |
| `mainStreet` | 6, the main street | 8, the main street at night |
| `inn` | 29 (0x1D), the inn | 30 (0x1E), the inn at night |
| `church` | 52 (0x34), the city's church | 53 (0x35), the church at night |
| `villageSquare` | 133 (0x85), a village's square, by day and night | none |

**How it is shown.** The line comes after the card's own lines, in their colour, and Shift and the mouse treat it as one of
them. Several mods' lines go in the order the mods are played, at most 3 on one card; a fourth is left out, and the game's
log and the mod check name it. When the lines run past the foot of the card's window (the main street at night is nearly
full, and a translation makes any card longer), the card is shown in pages, as a long translation is: its text on the
first page, the lines on the last. With no mod line shown, the card is drawn and played exactly as the original.

**Choosing it** moves on to the mod's card; no time passes and nothing is rolled (the mod's card passes its own hours).
The way back is `"previous"` (or the way in's card number): the game's card runs again from its start, as after its own
sub-cards (the inn's stables, the square's notices), so its entry happens again: the inn plays its music, the square's
watch may stop the party, the main street may show a notice.

**Saved games.** A card reached from a way in should save as one of the way in's cards (`"savesAs": 2` for the gate): a
game saved in it and loaded without the mod wakes there. The game's day cards stay day cards when loaded at night (the gate
by day still asks its toll), so a line shown at night is best saved as the night card; the mod check warns about a card
saved as anything else.

**Translating.** A line's words have the key `mod:<mod>/attach-<way in>-<card>` (a second line of the mod at the same way
in to the same card adds `-2`), its hint the key with `-hint`, translated as the [mod's texts](#translating-a-mod) are.

**An override or an attachment.** An [override](#how-cards-are-found) replaces a game card for everyone who plays the
mod; a line on a way in only adds a choice and leaves the card as it was, so it sits well beside other mods. A mod that
only adds a place to go is best written as an attachment.

### Texts

Printable ASCII and line breaks (`\n` in JSON). The game's text names work as in its own cards: `$PlaceName` (the town
or place), `$Money1`, `$ChosenOneName`, `$he` / `$his` and the others of `src/Darklands.Cards/TextVariables.cs`; a `$`
always starts a name, so a plain `$` cannot be shown. The first letter of a text gets the game's drop capital. Keep
texts short enough to fit the card window: a few lines as in the game's own cards.

### Translating a mod

Every text of a mod's card has a key, made from the mod's id, the card's number and the page's `id`: a page's text
`mod-<id>-card-<number>-<page id>` and each of its option lines `…-option-<n>` (from 1), as in
`mod-wayside-shrine-card-366-shrine` and `mod-wayside-shrine-card-366-shrine-option-2`. Keys follow the pages' ids, so
moving pages about keeps them; give a page with text an id of letters, digits, `-` and `_` (an id with a space cannot be
translated). The text written in `mod.json` stays the mod's own words. A [quest](#quests)'s title is
`mod-<id>-quest-<quest>-title` and each journal entry `mod-<id>-quest-<quest>-journal-<entry>`; they show only in the
Workshop for now.

A translation is a [Fluent](LOCALISATION.md) file with those keys, in the written form of a card text
(`<br>` a line break), in either of two places:

* the mod's own folder: `text/<language>/*.ftl` (`text/de/cards.ftl`), shipped with the mod;
* a [language pack](LOCALISATION.md): any of its `.ftl` files. Where both translate a key, the language pack wins, so a
  translator can correct a mod.

They are read for the language pack in use; without one the mod's own words show. A page's translation keeps the mod's
option lines and `$Names` (the same check as for the game's own card texts); one that does not, or that uses a letter
the fonts lack, is not used: the mod's own text shows and the log says so once. An option line not translated keeps the
mod's own words. The Workshop's Records page has **Copy keys**: it copies every text of the mod as such a file, in
English, ready to paste into `text/<language>/cards.ftl` and translate; its Check lists, for each language folder of the
mod, the texts not yet translated and the keys no page has any more. Translations are only shown: they are not in saved
games.

## When a mod is not played

A mod is played whole or not at all. Any problem leaves the whole mod out, with a line naming the mod and the field, and
the game starts without it:

* a value of the wrong type (`"number": "400"` instead of `400`, `"hours": "1"`), JSON that cannot be read;
* an item or saint id outside the game's lists (`"item:200"`, `"saint:136"`), a `count` of 0 or above 255, a `quality` of 0
  or above 99, a `who` that does not fit the action, an unknown key in a `do` or an `if`;
* a skill or attribute the game does not have, a test without `otherwise`, a chance outside 1 to 99, an expression that
  cannot be read or gives the wrong kind of value (named with its column), `chosen` on a card that never picks a member, a
  `reputation` or `fame` outside its range;
* a page that leads nowhere, a missing `next`, a character the game's font lacks;
* a card the rules above refuse (a new card without `savesAs`, a game number without `"overrides": true` ...);
* a `music` that is not a text, names a file outside the mod's folder, or is not `.ogg`, `.wav` or `.mid` (a file that is simply
  not there only gives a line and the game's own music: the sound is not part of the mod's rules);
* two cards of the mod with the same `name` (compared without regard to case);
* a card `name` that is one of the game's message files (also the game's spare texts that no card uses) or another mod's
  card name;
* a link to a card number that no card of the game and no played mod defines (a mod that leads to another mod's card is
  played only with that mod, and only when that mod is played);
* a mistake in its `records` files (an unknown file or field, a value out of range, a record the game does not have:
  [modding/RECORDS.md](modding/RECORDS.md#changing-records-with-a-mod));
* no cards and no record changes: nothing to play;
* a spec-1 `mod.json` without its required fields, an id that is not the folder's name, a kind it holds but does not name,
  a kind not read yet (`rules`, `world`), a `mod.json` larger than 4 MB, a mod larger than 2 GB;
* the order: a program outside its `engine`, a mod it `requires` not played or not at a version it accepts, a conflict, a
  cycle, the same mod named twice ([The order of mods](#the-order-of-mods));
* a card or a record field another mod changes before it, when it does not name that mod
  ([Two mods on one card or one field](#two-mods-on-one-card-or-one-field)).

So a game with mods never reaches a card number that nothing defines.

### The order of mods

Mods are played in the order given (the settings file's `"mods"`, or the `--mod` options), corrected so that each mod
comes after the mods it `requires` and after those of its `loadAfter` that are played too. Mods that say nothing of each
other keep their order. When the order changes, a line says the order played. A mod is left out, with a line that says
why, when:

* the program's version is outside its `engine` range;
* a mod it `requires` is not played, or not at a version in the range;
* it conflicts with a mod played before it (its own `conflicts`, or the other's naming it);
* it is in a cycle (two mods that each want to come after the other);
* it is named twice (the first is played).

Leaving a mod out can leave out a mod that requires it, and the line says so.

### Two mods on one card or one field

The game's cards and records are the bottom layer; each mod lays over the ones played before it
([mod spec §6.2](modding/SPEC-DRAFT.md)):

* Two mods that override the same game card, or change the same field of the same record, **conflict**: the later one is
  not played, with a line naming both, unless it names the earlier one in its `loadAfter` or `requires`. Then its card or
  value is laid over the earlier's, and a line says so.
* An override's `"next": "original"` goes to the card under it: the earlier mod's card when it lays over one, else the
  game's.
* Two mods can never add the same new card, whatever they say.
* Different fields of the same record from two mods both apply.

With one mod nothing of this changes anything.

### Packs as mods

A folder of pictures, sound, a translation or fonts as 1.2 made them ([PACKS.md](PACKS.md)), without a `mod.json`, is a
**cosmetic** mod since 1.3: put it in a `mods` folder and tick it on the launcher's Mods tab, or name it as any mod
(`--mod my-pictures`). Its folder's name is its id and its `pack.json`'s `"name"` its name. A spec-1 mod's `pictures/` and
`sound/` folders are read the same way, as the same kind of pack (a file in `sound/` named after no cue of the game is one of
the mod's own sounds, which its cards play).

* **Pictures and sound stack.** The pack the settings choose (`display.hdPack`, `sound.audioPack`) is at the bottom; each
  played mod lays its pictures and sound over it, in the play order, the later one winning an asset or a cue. A mod's own
  card pictures (`mod:` names) are not touched by this: the pictures of a pack still win over them by the same name.
* **One language and one set of fonts at a time.** The language pack and the font pack the settings choose
  (`text.languagePack`, `text.fontPack`) are played; when the settings choose none, the last mod in the order that is a
  translation (a `pack.json` naming its `language`) or a font pack (`"fonts": true`) gives it. Any other such mod is not
  played; the Mods tab and the mod check say why ("only one language plays at a time in 1.3, and ... gives it"). A mod's
  own translations of its cards (`text/<language>/` beside its cards, [Translating a mod](#translating-a-mod)) are not a
  language: they are read for the language in use, whichever gives it.
* A cosmetic mod never marks a saved game, and the game plays the same with it or without it.
* A picture pack may also carry **travel art** (taller terrain pictures and a smoothly walking traveller on the travel map):
  an optional extra of the renderer, described in [PACKS.md](PACKS.md#travel-art-optional). It is not part of the mod
  spec: no field of `mod.json` or `pack.json` names it, and a build without it plays such a pack with its standard pictures.

Laying one translation over another key by key, or one font pack over another slot by slot, is a later possibility.

### Zipped mods

A mod is shared as a zip named `<id>-<version>.zip` (`wayside-shrine-1.3.0.zip`) holding one folder, `<id>/`, with the mod
in it. Put the zip in a `mods` folder and name the mod as usual (`--mod wayside-shrine`), or name the zip itself. The
program checks it (one folder named as the id, every path inside it, at most 2 GB, and the files its `CONTENTS.sha256`
lists, when it has one), unpacks it once into `mods/.unpacked/<id>-<version>-<start of its checksum>/` and plays it from
there. A changed zip is unpacked again into a new folder; the game never deletes the old ones (the launcher's Mods tab
offers to: **Remove old copies**). When the `mods` folder
cannot be written, the copy goes to `%LOCALAPPDATA%\Walpurgis\unpacked-mods` instead. A folder of the same mod
wins over its zip, with a line in the log. When several versions of a zip are there, the highest is played.

### The mod check

`Walpurgis --check-mod <folder, name or zip>` reads and checks a mod as the game would, without starting it, then says
whether it would be played and why not, its kinds, whether it is gameplay or cosmetic, its content hash, and warnings for
its author (an older mod.json, a kind named with nothing behind it, files the game does not read). Name several with one
`--check-mod` each to check them together, in that order (their order, conflicts and shared cards included); when the game
would play them in another order (a mod after the mods it requires or loads after), a first line says that order. Add `--json`
for the form tools read. The exit code is 0 when every mod would be played. The game's files are found as for playing;
without them the record changes and the cards' names are not checked.

```text
mod "The wayside shrine" 1.3.0 (wayside-shrine): would be played
  spec 1; kinds: pictures, sound, cards, records; gameplay; content hash ddf5ea3c...
```

## Example: the wayside shrine

`docs/mods/wayside-shrine/mod.json` (in a release: the Workshop's `Workshop/examples/example-mod-wayside-shrine`) adds one small encounter, written for this
guide. Sometimes, before a city's gate by day, an old pilgrim keeps a shrine by the road.

**1. A new card.** Card 366 shows the mod's own picture of the shrine by the road (`pictures/shrine.png`, 1586x992,
painted for this guide, art: Arkana Mechanika Studios; the city gate's picture, 4, if it cannot be shown), a
text and four options: give a groschen (only with a groschen in the purse; the pilgrim gives a candle in return, the
game's `item:58`, named by `$ItemName`), pray an hour (the shrine's bell rings, `sound/bell.wav`, made by
`tools/samples/wayside_shrine_bell.py`; then a Religion test by the member best at it, at their Religion plus 15: on a
pass the pilgrim blesses the party and the city's view of it may rise by 1 to 3), light a candle (shown only while someone in the party carries one: it is
taken, and the leader learns the shrine's own saint, St. Wayfarer (`wayside-shrine:travellers-patron`, a [new saint](#new-saints) on saint 81), the first time; after that it is an
hour's vigil), or walk on (one time in three into robbers, part 4). Each leads to a short text, then back where the party came from (`"previous"`: card 2, the
gate). A game saved on this card names card 2, the gate, in its saved game (`"savesAs": 2`).

The pilgrim remembers the party ([Mod state](#mod-state)): the mod counts the meetings (`visits`, for the whole game),
and from the second one on he greets the party first, at whichever gate. After a blessing, the city remembers it for 30
days (`blessed`, a flag per place): until then the prayer there is an hour's prayer without a test, and he asks the party
to come back in a month. Both are kept in the save's companion file.

```json
{
  "number": 366,
  "name": "$Shrin00",
  "savesAs": 2,
  "picture": "mod:wayside-shrine/pictures/shrine.png",
  "pictureFallback": 4,
  "pages": [
    { "id": "visit", "if": "state.visits >= 1", "next": "known", "otherwise": "shrine" },
    { "id": "known", "if": "state.rescued", "next": "friend", "otherwise": "cool" },
    { "id": "cool", "if": "state.abandoned", "next": "cold", "otherwise": "again" },
    {
      "id": "shrine",
      "text": "A stone's throw from the gate of $PlaceName stands a weathered wooden shrine ... \nWhat will you do?",
      "do": { "set": "visits", "to": "state.visits + 1" },
      "options": [
        { "text": "...drop a groschen into the pilgrim's bowl.", "if": { "groschen": 1 },
          "do": { "groschen": -1, "giveItem": "item:58" }, "next": "gift", "ifNoRoom": "no-room" },
        { "text": "...kneel at the shrine and pray a while.", "if": { "not": { "state": "blessed" } },
          "do": { "hours": 1, "sound": "mod:wayside-shrine/sound/bell.wav" },
          "test": { "skill": "Religion", "who": "best", "chance": "skill(chosen, Religion) + 15" }, "next": "blessed", "otherwise": "prayer" },
        { "text": "...kneel at the shrine and pray a while.", "if": { "state": "blessed" },
          "do": { "hours": 1, "sound": "mod:wayside-shrine/sound/bell.wav" }, "next": "heard" },
        { "text": "...light a candle at the shrine.", "if": { "has": "item:58", "who": "anyone" },
          "do": { "takeItem": "item:58", "from": "anyone" }, "next": "light" },
        { "text": "...nod back and walk on to the gate.", "next": "road" }
      ]
    },
    { "id": "road", "chance": 33, "next": 367, "otherwise": "previous" },
    { "id": "gift", "text": "The coin rings in the bowl ... a gift for the road: $ItemName ...", "next": "previous" },
    { "id": "no-room", "text": "... your packs are full to the brim ...", "next": "previous" },
    { "id": "light", "if": { "not": { "knows": "wayside-shrine:travellers-patron" } }, "next": "saint", "otherwise": "vigil" },
    { "id": "saint", "text": "You set the candle before the little carved figure ...", "do": { "teachSaint": "wayside-shrine:travellers-patron" }, "next": "previous" },
    { "id": "vigil", "text": "... keep a short vigil while it burns down ...", "do": { "hours": 1 }, "next": "previous" },
    { "id": "prayer", "text": "You kneel on the worn stones ...", "next": "previous" },
    { "id": "blessed", "text": "$ChosenOneName prays with the old pilgrim ... blesses the party in a loud voice ...",
      "do": [ { "reputation": [1, 3] }, { "set": "blessed", "to": true, "for": { "days": 30 } } ], "next": "previous" },
    { "id": "again", "text": "The old pilgrim is sitting by his shrine again ...", "next": "shrine" },
    { "id": "heard", "text": "... \"The saints heard you not long ago ... Come back in a month and pray with me again.\"", "next": "previous" }
  ]
}
```

with, at the top of the file:

```json
"state": {
  "visits": { "kind": "counter" },
  "blessed": { "kind": "flag", "scope": "place" },
  "rescued": { "kind": "flag" },
  "abandoned": { "kind": "flag" }
}
```

**2. A way in.** Nothing leads to a new number until a card returns it. The mod adds a line to the gate's menu by day
(an [attachment](#attachments) on the `cityGate`), after the gate's own lines; the gate itself is left as it is. Once the
pilgrimage is past its deadline (part 5), a second line takes its place until the pilgrim has said so. The shrine's ways
out lead back with `"previous"`: the gate's card runs again. (Card 367, below, goes back to the gate with `"next": 2`.)

```json
"attachments": [
  { "at": "cityGate", "when": "day", "card": 366, "text": "...stop at the old pilgrim's shrine by the road.",
    "if": "state.toldLate or not quest.pilgrimage.expired" },
  { "at": "cityGate", "when": "day", "card": 366, "text": "...go to the old pilgrim, who is waving to you.",
    "if": "quest.pilgrimage.expired and not state.toldLate" }
]
```

An earlier version of the example [overrode](#how-cards-are-found) card 2 instead, and sent the party to the shrine one
time in four. A line on the menu leaves the choice to the player and sits well beside other mods; an override is for
changing what a game card itself does.

**3. Try it.** Copy the folder into `mods` next to the program as `mods/wayside-shrine`, start with `--mod wayside-shrine` and come to a city by day (a Quickstart party starting in a city
leaves it and comes back). To see the card at once with the headless host:

```text
Darklands.Host.Headless <game folder> <output folder> mod:docs/mods/wayside-shrine card:16E key:q wait:300 shot:shrine
```

(`card:16E` starts a Quickstart game on card 366.) Save there with Alt-S: the saves folder gets `DKSAVE<n>.SAV` and
`DKSAVE<n>.MODS.JSON`.

**4. Robbers on the road.** Walking on from the shrine, one time in three, the party hears shouting behind it: card 367
(the game's picture 145, a band of men on a road). Robbers have pulled the pilgrim away from his shrine. The party can
fight them or hurry on. The fight is a [battle page](#battles): 3 to 5 road robbers on the road, of a quality that grows
with the party's lore. The robbers are the mod's own [enemy type](#new-enemy-types), `wayside-shrine:road-robbers`, built
on the Bandit (`enemy:7`) with sheets of their own: a mod that changes the Bandit, such as the tougher band, leaves them
as they are.

```json
{ "id": "fight",
  "battle": { "field": "road", "foes": [ { "enemy": "wayside-shrine:road-robbers", "count": { "from": 3, "to": 5 }, "quality": "lore / 4 + 1" } ] },
  "won": "won", "fled": "fled", "beaten": "beaten", "surrendered": "surrendered" },
{ "id": "won", "text": "The last of the robbers runs off into the trees ...",
  "do": [ { "rejoin": true }, { "set": "rescued", "to": true }, { "set": "abandoned", "to": false } ], "next": 2 },
{ "id": "fled", "text": "You break away and run for the gate ...", "do": { "rejoin": true }, "next": 2 },
{ "id": "beaten", "text": "You wake in the ditch beside the road ...", "do": [ { "dropAway": true }, { "florins": -1 } ], "next": 2 },
{ "id": "surrendered", "text": "You throw down your weapons ...", "do": [ { "rejoin": true }, { "florins": -3 } ], "next": 2 }
```

The pilgrim remembers this too (two more flags, `rescued` and `abandoned`): at the next shrine, he embraces his
rescuers, or looks away from the party that left him to the robbers. To fight them at once with the headless host,
`card:16F` starts on card 367; the Workshop's Records page of enemy 7 has a *Play card 367* button.

**5. A pilgrimage.** A party the pilgrim has met before may ask where his road leads. He asks it to pray at the shrines
before the gates of three other cities within forty days: a [quest](#quests), `pilgrimage`, with five journal entries
(asked, one, two, done, late). Promising starts it, with its deadline, and marks the city where he asked as one the party
cannot pray at again (`prayed`, a flag per place). The shrine is at every city gate by day, with one more line, "pray at this shrine, as the pilgrim asked", at a shrine not prayed at yet:
an hour passes, `shrines` counts it, and the journal moves on. The third ends the quest as done; the pilgrim blesses the
party, and the city's view of it and the party's fame rise.

```json
{ "text": "...pray at this shrine, as the pilgrim asked.",
  "if": "quest.pilgrimage.active and not state.prayed",
  "do": [ { "hours": 1 }, { "set": "prayed", "to": true }, { "set": "shrines", "to": "state.shrines + 1" } ],
  "next": "counted" },
...
{ "id": "counted", "if": "state.shrines >= 3", "next": "fulfilled", "otherwise": "count" },
{ "id": "fulfilled", "text": "At the third shrine, before the gate of $PlaceName, the old pilgrim weeps for joy ...",
  "do": [ { "endQuest": "pilgrimage", "outcome": "done", "entry": "done" }, { "reputation": [2, 4] }, { "fame": 2 },
          { "giveItem": "wayside-shrine:pilgrim-badge" } ],
  "next": "badge", "ifNoRoom": "badge-no-room" }
```

After forty days the quest reads as expired. At the next gate by day the pilgrim is waving (the gate's second line), and
says it is too late: the journal moves to "late", and a flag (`toldLate`) keeps him from saying it again. The quest stays
expired; it is taken once per game. The Workshop's **State and quests** shows the quest as the saved games of a Try hold
it, and **Try a quest** starts card 366 with the quest active, past its deadline or done.

**6. The pilgrim's badge.** At the third shrine the pilgrim also gives the party a pilgrim's badge, the mod's
[new item](#new-items) (`records/items.json`): the game's iron spike (`item:60`) as its stand-in, under its own name,
worth 8 and never traded. With full packs the pilgrim keeps it (`badge-no-room`). From then on, a party carrying the badge
is greeted as fellow pilgrims (a branch page, `badge-seen`, before the usual greeting), and the shrine has one more line,
"show the pilgrim your badge" (`"if": { "has": "wayside-shrine:pilgrim-badge", "who": "anyone" }`). Save a game with the
badge and load it without the mod: the badge is an iron spike; load it with the mod again: the badge is back.

## Developer mode

For making mods (since 1.3): the box **Developer mode (for making mods)** under the launcher's Mods tab, `dev.mode` in the
settings file, or `--dev` ([SETTINGS.md](SETTINGS.md#developer-mode-sdl-host)). With it on:

* hold **F9** in the game to see what drew the pixel under the pointer: the picture's asset name (the name a pack or a mod's
  `pictures/` file takes to replace it), the text's key and the card's text block; **Ctrl+F9** keeps the box and copies its lines;
* type `reload` in the console (F11) after changing a cosmetic mod's pictures, sound, translation or fonts: they are read again
  without restarting (a gameplay mod's cards and records need a restart);
* type `rule <switch id> on|off` to try a gameplay switch in the game being played: the game becomes **Custom** and its saves say
  so. Rules mods are not part of spec 1; this is how to try a rule by hand.

Off, the game is as players have it.

## Saved games of a modded game

A saved game stays in the original format, so the original game (and this program without the mod) loads every one:

* No card number above 365 goes into a `.SAV`. Where the game stands on a new card (or remembers one), the `.SAV` holds
  the card's `savesAs` instead (any other number above 365, which a played mod cannot reach, as the map, 12).
* Beside it, `DKSAVE<n>.MODS.JSON` (the companion file) records the mods loaded when it was saved, every mod the game was
  ever played with (each with its version and, since 1.3, its *content hash*: a checksum of its files), the real card
  numbers, the kinds of record each mod changes (`"records"`), and each mod's own state
  (`"state"`: its values that are not at their defaults and its started [quests](#quests), under the mod's id; [Mod state](#mod-state)). It carries the SHA-256 of its `.SAV`: if the `.SAV` was replaced since
  (deleted and saved again by the original game), the file is ignored. Deleting a save in the load screen deletes it too.
* Loaded **with** its mods, the game goes on where it was, on the mod's card.
* Loaded with a mod at another version, or whose files changed since (another content hash), a message names it with
  both versions ("The wayside shrine 1.3, now 1.3.0", or "..., changed" when only its files differ) and the game goes on
  with the mod as it is now.
* Loaded **without** them, a message names the missing mods and the game goes on from the cards the `.SAV` names (for the
  example, the gate). Nothing breaks. Their state is kept, unused, in every later save, for when they come back.
* A game once played with a mod stays marked: its later saves get a companion file even after the mod is gone.
* The load screen marks such a saved game with a `*` at the right end of its first line, when the screens are drawn clean
  (the Clean drawing setting, `display.cleanDrawing`, [SETTINGS.md](SETTINGS.md); off by default, whatever the rules preset).
  Without it the load screen is drawn as the 1992 game, without the mark. Only a
  companion file that belongs to its `.SAV` marks it.

Without mods, and for a game never played with one, no companion file is written: the saves are the same as before.

A mod's items and saints need nothing new in a saved game: an item given is a stack in the member's pack and a saint
learned is the member's bit, as the game's own cards leave them, so the original game loads them. Without the mod, a
candle given stays a candle. The same holds for skills, attributes, wounds, the time, fame and standing changed by a
mod's card: they are in the `.SAV` as the game's own cards leave them. The chosen member is not saved (a game saved on a
mod's card goes on from its `savesAs` card).

A stack of an item in a pack keeps copies of the item's type and weight in the `.SAV`. Loaded with a mod that changes
them, the stacks of those items take the mod's values (the console says how many); loaded without it, they keep the values
saved. The other items' stacks are never touched.

A mod's [new item](#new-items) is never written into a `.SAV`: where it is (a member's pack, a city's store, a battle's
loot), the `.SAV` holds its stand-in, with the stand-in's weight, and the companion file lists each place (`"items"`:
where, the new item's id, the stand-in's number). Loaded with the mod, each new item is back in its place, with its own
weight; a place where the stand-in is no longer found is left as it is, with a line in the log. Loaded without the mod, the
stand-ins stay: the original game, and this program without the mod, see the iron spike. A game loaded without the mod and
saved again keeps the stand-ins for good (the companion file no longer lists them).

A mod's [new saint](#new-saints) is never in a `.SAV` either: when the game is saved, the played mods' saints are taken out of
each character's known saints, and the companion file lists who knows which (`"saints"`: the character's record and the
saint's id). A character's saint bits past saint 135, which the original can set by itself (a card's formula overflow), are
kept as they were, apart from the mods' saints: those read from the `.SAV` and those the card sets during play are written back
as the original leaves them, and never read as a mod's saint. Loaded
with the mod, each member knows the saint again (by its number in this game, whatever the load order); loaded without it,
the member does not know it, the log says so, and later saves keep the list, so the saint is known again once the mod is
back.

A mod's changes to the game's places (`records/places.json`, [modding/RECORDS.md](modding/RECORDS.md#places)) reach new
games only: the `.SAV` holds all 414 places, and a saved game keeps its own. The companion file names the places mods the
game was started with (`"placesFrom"`). A game started without such a mod and loaded with it keeps the game's places, and
a message says so once ("This game was started without the places of this mod"); a game started with it keeps the mod's
places when loaded without it (a moved village stays where it moved). A place leading to one of the mod's own cards holds
the card's `savesAs` in the `.SAV`, and the companion file the mod's number (`"placeCards"`: by place, `arrivalCard` or
`encounterCard`), which comes back when the game is loaded with the mod; without it, the place shows the `savesAs` card,
with a line in the log. A game card that later changes the place's card (a village burnt down) wins: the companion file
no longer lists it.

A mod's [new potion](#new-potions) is in a `.SAV` as its base, as a new item is as its stand-in. Its formulae are never in a
`.SAV`: the companion file lists who knows which (`"formulae"`: the character's record, the potion's id and the grade), and
a brew under way of a new potion is written as its base's formula of the same grade, the companion file noting it
(`"brews"`). Loaded with the mod, each member knows the formulae again and the brew makes the new potion; loaded without
it, the member does not know them (later saves keep the list), and the brew ends as the base potion, with its chance and
risk, a line in the log saying so.

## Cards in C#

The game's own cards are C# classes (`src/Darklands.Cards/Scripts`, one per card, subclasses of `Card`); a data card
runs on the same card screen through the same calls. To add a card in code in your own build, write a `Card` subclass
and register it before the game starts:

```csharp
var mods = ModSet.None();
mods.Cards.Register(new MyCard(), new CardSource("my-mod", "My mod", "1"), savesAs: 2);
game.Mods = mods;
```

`CardRegistry` (`src/Darklands.Simulation/CardRegistry.cs`) applies the same rules as for `mod.json`. A `Card` gets the
whole `CardContext`: the party, the events, the battles, the screens. Such a card's texts are a `MessageFile` added with
`GameAssets.AddMessages`. The program does not load compiled code from mod folders.

## Not yet

Data cards cannot yet fight a battle kept on the disk (the game's castles and mines, fought from the main loop), start a card at a date or when time passes (a quest's deadline is read when the quest is read; a card started by it may come later),
be met on a river trip, in a street at night or in camp (only on the travel map: [encounters](#encounters)), add a line on the travel map or in camp (only on the six [ways in](#attachments)), show a mod's quests in the game itself (the Workshop shows them), or
change the game's own events and place flags, add places (it changes the game's own, for new games: [modding/RECORDS.md](modding/RECORDS.md#places)), and add items only as [new items](#new-items) with a stand-in (a new item
cannot be stocked by shops nor drawn by loot, nor named in an expression); expressions have no random numbers. A mod's own pictures are pictures of cards and
[battle figures drawn over the game's animations](modding/FIGURES.md); animations with frames, steps or sizes of their own,
and the party's figures, come later.
