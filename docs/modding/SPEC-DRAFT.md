# Darklands Restoration mod specification, version 1 (public draft for review)

Status: **draft for community review**. Nothing here is final. The mod system it describes ships with **release 1.3**,
the mods release. The engine work it rests on came in 1.1 and 1.2: the settings screen, the rule table and its presets,
translation and font packs, the Workshop, the view registry and the rules record in the saved game. Tell us what you
think on Discord or in a GitHub issue. When the review is over, this text becomes `docs/modding/SPEC.md`, and today's
`docs/MODS.md`, `docs/PACKS.md` and the pack chapters of `docs/LOCALISATION.md` become its chapters.

Marks used below:

* **[now]**: works in release 1.2, the one you can play today.
* **[v1]**: comes with the spec-1 loader in 1.3.
* **[reserved]**: the name and place are fixed now, the capability comes later, so mods written today stay valid.
* **[later]**: a later possibility, not in 1.3; the loader's design note keeps why and what reopening it involves.
* **(Dn)**: a design choice, listed in §13 and open to review.

Licence: this specification, its JSON schemas and the sample mods are under the MIT licence, so other tools and engines
may implement the format. The program's code stays GPL-3.0-or-later. A mod's own content carries the licence its author
states in `mod.json`.

## 1. Terms

- **Mod**: one folder (or a zip of one folder) with a `mod.json`. Everything a modder makes is a mod; there is one
  format **(D1)**.
- **Content kinds**: what a mod contains: pictures, sound, fonts, text, cards, records, rules, world, interface (§4).
- **Cosmetic** kinds change only how the game looks, sounds or reads: pictures, sound, fonts, text, interface themes and
  layouts. **Gameplay** kinds change what the game does: cards, records, rules, world, interface views with new behaviour.
- **Pack**: the everyday word for a mod with cosmetic kinds only. Not a separate format **(D1)**. Release 1.2 still
  has four kinds of pack in their own folders (picture, sound, language and font packs); spec 1 reads them as cosmetic
  mods (§3.2).
- **Rules preset**: what the game decides. The player chooses **Original** (the 1992 rules, with only the bugs that
  damage saved games and plain drawing glitches fixed), **Fixed** (the default: the original's gameplay bugs fixed too)
  or **Restored** (Fixed, plus content the original holds but never lets the player reach). Each fix and each
  restoration is a **switch** of the rule table (`docs/faithfulness/SWITCHES.md`). A game with a switch set by hand
  (developer mode's `rule`, §11) plays as **Custom** **[v1]**: its preset with those switches as set. Rules mods, which
  would set switches too, are reserved (§7.4).
- **Interface**: how the same orders are given. **Classic** is the 1992 interface; **Comfort** (the default) adds
  conveniences that never change what the game decides (`docs/SETTINGS.md`, "The Interface switch").
- **The reference game**: the Original rules, the Classic interface, no gameplay mod. It plays as the 1992 game, and
  every release is checked against the original program with it.
- **Base game**: the player's own Darklands files. A mod never contains them and never changes them.

## 2. Guarantees

1. **The reference game is untouched.** Cosmetic mods never change a decision, a random draw or the game's timing. A
   game with cosmetic mods only plays as it would without them; its saves are not marked. This is proved by the impact
   check (§11) in our CI on the sample mods, and modders can run the same check. **[now]** for translation and font
   packs: the game plays the same with any of them.
2. **Gameplay mods are declared and recorded.** A game with any gameplay mod is *modded*: its saves carry the companion
   file (§8), and the load screen marks them (when the cleaner drawing is on, `display.cleanDrawing`). **[now]** for cards.
3. **The save stays an original save.** A `.SAV` written with mods loads in the original game and in this program without
   the mods. Anything new a mod adds carries a *stand-in* from the base game that the `.SAV` holds in its place (§7.3).
4. **Data only, in spec 1.** A mod is read, never run: JSON, Fluent text, PNG pictures, TrueType fonts, OGG/WAV/MIDI
   sound. No code, no scripts in a general language, no network, no paths outside the mod's folder. A sandboxed script
   interface may come in a later spec; this guarantee then still holds for everything outside its sandbox **(D2)**.
5. **Whole or nothing.** A mod with any error is left out entirely, with a message naming the file, the place and the
   reason. The game never starts with half a mod. **[now]**
6. **Deterministic.** Everything a mod does that involves chance uses the game's own random numbers, so a modded game
   replays exactly from a save and its inputs, as the reference game does. This is what makes a problem report's input
   recording (`docs/REPORTING.md`) replayable.
7. **Bugs that damage data stay fixed.** The original's bugs that damage saved games or end the program are fixed in
   every rules preset, whatever mods are loaded.

## 3. The folder and `mod.json`

```text
mods/wayside-shrine/
  mod.json              the manifest (required)
  pictures/  …          picture replacements and new pictures     (pictures)
  sound/     …          sound replacements and new sounds         (sound)
  fonts/     …          font slots                                (fonts)
  capitals/  …          decorated capitals                        (fonts)
  text/<locale>/*.ftl   the game's text in a language; the mod's own text   (text)
  cards/*.json          cards, encounters, quests                 (cards)
  records/*.json        changes to data records                   (records)    [v1]
  rules.json            rule switches and parameters              (rules)      [reserved]
  world/     …          the world map and places                  (world)      [reserved]
  interface/ …          layouts, themes, views                    (interface)  layouts [now] in language packs; the rest [reserved]
  tests/*.json          scenario tests; never loaded by the game  (§11)
  README.md, LICENSE    for people; not read by the game
```

Folder names are fixed; inside them a mod organises files as it likes. Files the game does not know are reported by the
checker as a warning, never loaded. `text/`, `fonts/`, `capitals/` and `interface/layout.json` are already read today,
in language and font packs, with the same names and forms (`docs/LOCALISATION.md`).

### 3.1 `mod.json`, spec 1 [v1]

JSON with comments and trailing commas allowed (as today).

```jsonc
{
  "spec": 1,                               // this specification's major version
  "id": "wayside-shrine",                  // lowercase letters, digits, '-'; 3–40 chars; unique; = folder name (D3)
  "name": "The wayside shrine",
  "version": "1.0.0",                      // semantic versioning
  "description": "A pilgrim's shrine before city gates.",
  "authors": ["…"],
  "licence": "CC-BY-4.0",                  // SPDX id, or "proprietary"
  "homepage": "https://…",                 // optional
  "engine": ">=1.3.0 <2.0.0",              // program versions it runs on (§10)
  "kinds": ["cards", "sound"],             // what it contains; checked against its folders
  "requires":  { "other-mod": ">=2.0.0" }, // must be loaded too, and before it
  "loadAfter": ["some-pack"],              // if present, load after it (no requirement)
  "conflicts": { "bad-mod": "*" },         // never together
  "languages": ["en", "de"],               // languages its text exists in; first = its source language
  "cards": [ ]                             // optional: cards may also stay inline here, as in spec 0
}
```

Derived, not written: **class** = gameplay if `kinds` holds a gameplay kind, else cosmetic.

### 3.2 Older folders keep working [v1]

- **Spec 0 mods** (today's `mod.json` with `name`, `version`, `description`, `cards`, no `spec`): read as spec 1 with
  `id` = folder name, `kinds: ["cards"]` (+ `"sound"` if a card has `music`), `engine: "*"`. The checker suggests the
  upgrade. Today's loader reads only those four keys and ignores the rest **[now]**.
- **Picture and sound packs** (folders of PNGs and sounds, with an optional `pack.json` or `audio.json`): read as a
  cosmetic mod with `id` = folder name. `pack.json` and `audio.json` stay valid inside a spec-1 mod, in `pictures/` and
  `sound/`.
- **Language packs and font packs** (a `pack.json` naming a `language`, or saying `"fonts": true`): read as a cosmetic
  mod with `kinds: ["text"]` or `["fonts"]` (plus `"interface"` if they hold `interface/layout.json`). Their folders
  (`text/`, `fonts/`, `capitals/`, `interface/`) are already spec 1's. Their check profile stays the strict one of
  `docs/LOCALISATION.md`.
- The settings `display.hdPack`, `sound.audioPack`, `text.languagePack` and `text.fontPack` keep working: they are put
  in front of the mod list (§6).

## 4. Content kinds

| Kind | Class | What it can do | Addressed by | Status |
|---|---|---|---|---|
| pictures | cosmetic | replace any picture, sprite, frame, battlefield sprite, drop capital; add new pictures for the mod's cards | asset name (§5) | replace **[now]**; new pictures [reserved] |
| sound | cosmetic | replace music pieces and effects (cues); music per card; new sounds for the mod's cards | cue name, card number | replace + per card **[now]**; new cues [reserved] |
| fonts | cosmetic | the game's three font slots: bitmap fonts, TrueType fonts, pixel fonts on a grid; decorated capitals | slot number | **[now]** in font and language packs |
| text | cosmetic | the game's text in another language; the text of the mod's own content in several languages | text key (§5) | game text **[now]** in language packs; mod text [v1] |
| interface: layouts | cosmetic | move and size the text slots, mouse areas and lists of the screens | screen id + slot key | **[now]** in language packs (strict limits); for other mods [v1] |
| interface: themes | cosmetic | the look of the views that are moddable | screen id | [reserved] |
| cards | gameplay | add cards, override the game's cards, encounters, quests; effects | card number, page id | cards v0 **[now]**; vocabulary grows [reserved] |
| records | gameplay | change fields of items, saints, formulae, cities, places, enemies; add new ones | record kind + id | changes and new items [v1]; other new records [reserved] |
| rules | gameplay | turn switches of the rule table on or off; rule parameters | switch id | [reserved] |
| world | gameplay | the world map's terrain, roads, places | tile, place id | [reserved] |
| interface: views | gameplay if it adds behaviour | new or alternative views, built only of the game's own commands | view id | [reserved] |

**Layouts today.** A language pack's `interface/layout.json` holds
`{"screens": {"<screen id>": {"<slot key>": {…}}}}`. A text slot has `x`, `y`, `width`, `lines` and `font`; since 1.2 a
slot may have a `kind`: `area` (`x`, `y`, `width`, `height`: a mouse area) or `list` (`x`, `y`, `width`, `rows`,
`rowHeight`). The checker applies a *profile*: a language pack may move a slot only a few pixels and must stay within
its room; an interface mod (the interface-mod profile, already defined) may place areas and lists anywhere on the screen.

**Interface rule.** A view may only read screen models and send the game's own commands; it can never show more than
the original shows (the field of view in battles) and clicks go through the original picking. A view that only
rearranges is cosmetic; one that adds a command the original lacks is gameplay. The Comfort interface is built the
same way: each Comfort feature is made of the orders a player could give.

## 5. Ids: the public names a mod uses

These names are the modding API. They are listed per release in a catalogue, and stay stable (§10).

| What | Form | Example |
|---|---|---|
| a picture | asset name (`docs/PACKS.md`) | `PICS/STARTSCR.PIC`, `COMMONSP.IMG#12`, `F01C.CAT/F01WKSW.IMC#3.5`, `BC/CAVE.FLC@1A40` |
| a new picture | `mod:<id>/<path>` | `mod:wayside-shrine/pictures/shrine.png` [reserved] |
| a sound | cue name (`docs/PACKS.md` catalogue) | `inn-1`, `battle-death`, `music-0A` |
| a font | slot number | `fonts/slot1.json` … `fonts/slot3.json` |
| a text of the game | text key (`docs/LOCALISATION.md`, "How text is identified") | `msg:$ADDCH00#3`, `exe:DS:2FF2`, `lst:item/42.name`, `cty:3.short` |
| a text of a mod | `mod-<id>-<name>`, or derived from the card (§7.2) | `mod-wayside-shrine-card-366-shrine` |
| a card | number; game cards 0–365, new 366–32767 | `366` |
| a record | kind + our id | `item:42`, `saint:17`, `formula:5`, `city:3`, `place:211`, `enemy:9` [v1] |
| a new record | `<id>:<name>` | `wayside-shrine:pilgrim-badge` (new items [v1]; other kinds [reserved]) |
| a rule switch | switch id (`docs/faithfulness/SWITCHES.md`) | `fix.roster.figure-preview`, `restore.city.physician-street` |
| a screen | view id (the view catalogue) | `CharacterCreationScreen`, `CardScreen`, `BarterScreen` |
| a slot of a screen | screen id + slot key | `CharacterSheetScreen` + `age.column` |

A switch id has the form `<family>.<area>.<name>` (families `fix`, `restore`, `view`, `comfort`, `content`) and is never
renamed once released. A screen id is the name the view catalogue gives it; the same ids are the keys of
`interface/layout.json` today.

## 6. Loading: order, layers, conflicts

### 6.1 Which mods and in which order [v1]

- One ordered list: setting `"mods": [...]` **[now]**, or `--mod <name>` repeated **[now]**, or the launcher's Mods
  tab (tick, order) [v1].
- A name is found as a folder, then in `mods/` next to the program, in the game folder or beside it **[now]**; also a
  `<id>-<version>.zip` there [v1].
- The order is the player's, then corrected so that `requires` and `loadAfter` are met (a stable sort). A cycle, a missing
  `requires`, a version outside a range, a `conflicts` pair or an `engine` range that does not hold leaves the mod out.

### 6.2 Layers

The base game is the bottom layer; each mod lays over the ones before it. What "over" means per kind:

| Kind | Two mods change the same thing | Result |
|---|---|---|
| pictures, sound | same asset / cue | the later mod wins (the pack the settings choose is the bottom one, under every mod) [v1] |
| text, fonts | the game's language, its fonts | one language and one set of fonts at a time: the pack the settings choose, else the last mod in the order that gives one; any other is left out, with the reason in the launcher's Mods tab and the check [v1]. Per key and per font slot, the later mod winning [later] |
| cards | same card number | **conflict** (both cards refused, the second mod left out) unless the later mod lists the earlier one in `loadAfter` or `requires`: then the later wins **(D4)** |
| records, rules | same field of the same record / same switch | conflict, same rule as cards |
| records, rules | different fields of the same record | both apply |
| new things (cards 366+, new records) | same number or id | always a conflict: two mods cannot add the same new thing |

A card override may hand on to the card below it: `"next": "original"` reaches the layer under this mod (another mod's
card or the game's), not always the game's **(D5)**.

Today **[now]**, two mods with the same card number are not a conflict: the later one wins, with a line in the log. And
`"next": "original"` always reaches the game's own card. The spec-1 loader changes both, as D4 and D5 say; with a single
mod the result is the same.

A language pack and a font pack combine today: the language pack's own fonts win for their slots **[now]**. Under spec 1
this stays so in 1.3 (one of each); the later mod winning for the same slot comes with per-key text [later].

### 6.3 When it happens

Mods are read and checked once, before the game starts (before the opening). Gameplay mods are chosen only at the start
of the program. Cosmetic mods may also be switched without losing the game being played: today the launcher has rows for
the picture, sound, language and font packs, and the in-game settings screen (Alt-T) for the sound, language and font
packs, which take effect at the next start **[now]**. Reloading the played cosmetic mods and packs in developer mode
(the console's `reload`, §11) comes with spec 1 [v1]; switching a cosmetic mod while playing [later].

## 7. Content rules

### 7.1 Pictures and sound **[now]**

As `docs/PACKS.md` says today: a PNG named after its asset (or mapped in `pack.json`) is stretched over the asset's
rectangle and follows the palette; a sound named after its cue (or mapped in `audio.json`), OGG/WAV/MIDI with a SoundFont.
Spec 1 adds only the folders (`pictures/`, `sound/`) and keeps the rules.

### 7.2 Text and fonts

- **The game's text** is translated today by language packs **[now]**: Fluent files under `text/<locale>/`, one entry per
  text key of §5, with the game's own values as arguments (`$arg0` …). The Workshop's text editor makes them, and
  `docs/LOCALISATION.md` describes the files, the keys and the check.
- **Fonts** are three slots **[now]**: a bitmap font (a PNG and its glyph table), a TrueType font, or a pixel font on a
  grid (for Chinese, Japanese and Korean: `"layout": {"line": …}`). Decorated capitals are pictures in `capitals/`.
- **A mod's own text** [now, 1.3 V1]: it may stay inline in its cards (as today); its first language is `languages[0]`
  (default `en`). Every inline text has a **derived key**: `mod-<id>-card-<number>-<page id>` for a page, `…-option-<n>`
  for an option. A translation of a mod is then a `text/<locale>/*.ftl` file with those keys, in the same mod or in a
  language pack (which wins where both have a key; decided 2026-12-11). The Workshop's Copy keys gives the template.
- **Characters**: a card text may use only the characters its font has. With the game's own font that is printable
  ASCII **[now]**; a font slot with more characters allows more. The checker says which are missing.

### 7.3 Cards [now, grows]

The rules of `docs/MODS.md` stay. Spec 1 adds:
- Cards may be in `cards/*.json` (a list of cards per file) or inline in `mod.json`.
- **Stand-ins**: every new card names `savesAs` (a game card the `.SAV` holds in its place) **[now]**. The same rule will
  hold for every new thing: a new item names an original item as stand-in, a new place an original place, etc., so the
  `.SAV` stays an original save; the companion file keeps the real ids **(D6)**.
- Today's effects are money, time, the game's items and saints (1.3 V1), skills, attributes, wounds, days and standing
  and fame (1.3 V2 + V3), and the mod's own state (1.3 V4: declared flags, counters and dates, per game or per place,
  set for a time or for good); conditions are money, items, saints, the mod's state and expressions (which also read a
  few of the game's place values, read-only); and an option or a page may test a skill or an attribute, rolled as the
  game's cards roll, and a page may fight a battle inside the card as the game's road ambushes do (1.3 V5: a field,
  up to three groups of enemy types, counts and qualities as numbers, expressions or rolled ranges, and a page for each
  result; the members who left the field rejoin or are dropped; the fight offers no save, as the game's own card fights
  do not); and a mod may declare quests (1.3 V6: a title and named journal entries; started once per game with a
  deadline or none, moved on, ended as done or failed, or forgotten; expired when read past the deadline, with no hook
  on time passing; shown in the Workshop only) **[now]** (`docs/MODS.md`). A mod's state and quests live in the save's
  companion file under the mod's id, never in the `.SAV` or the game's 300-slot event table, and are kept for a mod
  that is not loaded **(Q16)**. The effect vocabulary grows by spec minor versions (1.1, 1.2 …) in this order: timed
  events (a card started when a quest's deadline passes among them), battles kept on the disk (fought from the main
  loop, as the game's castles and mines), encounters, attachments to game cards (with them, perhaps, a quest view in
  the game's menus). A mod using a
  newer effect declares the `engine` range that has it.
- The Workshop's Cards page (`docs/CARD-MAP.md`) maps the game's own cards and their links, and its scenario files
  (`darklands-scenario/1`, played with `--scenario`) start a party at a chosen card. They are the place to find the
  card a mod should attach to, and to try it.

### 7.4 Rules [reserved]

- A rules mod turns switches of the rule table on or off by their ids (§5), or sets a rule's parameter. It cannot add a
  switch: a switch is code, and a mod is data **(D2)**.
- A switch that would break a guarantee of §2 (the data-safety fixes and the drawing fixes of every preset)
  cannot be turned off by a mod.
- A game whose switches a rules mod sets differently from its preset would play as **Custom** (§1), as one with switches
  set by hand does **[v1]**.
- The rules a game plays with are recorded in the `.SAV` itself (§8), so a game keeps its rules when it is loaded
  again.

### 7.5 Records, world, interface views [reserved]

Fixed now: their folders and id forms (§3, §5), their class (gameplay, except themes and layouts), the layer rules
(§6.2), the stand-in rule (§7.3). Their file formats are written as chapters of this spec when their engine seam is
built, each with its JSON Schema, checker rules, a sample mod and a test kind. World mods apply to **new games only**
**(D7)**.

### 7.6 Raw file replacement

Not allowed in spec 1: a mod cannot replace a file of the base game. Every change goes through a content kind with ids, so
it can be checked, combined and recorded **(D8)**.

## 8. Saves [now, extended in v1]

- The `.SAV` stays in the original format (§2.3).
- **The rules record [now]**: a game whose rules are not Original keeps a small record of them in the spare bytes of the
  `.SAV` header, which the original game reads and ignores: the preset and the state of every switch as played
  (`docs/SAVES.md`, "The rules record"). A switch newer than the record follows the preset. A game without a record
  loads as Original.
- **Custom [v1]** (loader question 7): a game with switches set by hand keeps its base preset and every switch as played,
  and after the record's check byte a list of the switches set by hand, which 1.2 does not read (it loads the game with
  its switches as played, under its preset). The game is shown as "Custom (<preset>, n switches set by hand)". A later version's
  new switches reach it as they reach its preset; the switches set by hand keep their state. In 1.3 a switch is set by
  hand only in developer mode (§11), and never a data-safety or drawing fix.
- **The companion file**: beside the `.SAV`, `DKSAVE<n>.MODS.JSON` **[now]** records the mods in use (id, name,
  version), every mod the game was ever played with, the real card numbers behind the stand-ins, and a checksum of the
  `.SAV` it belongs to. v1 adds: `spec`, each gameplay mod's **content hash** (of its files), and the stand-ins in use
  with the real ids of every new thing.
- Cosmetic mods are not recorded and never mark a save.
- Loading a save:
  - all its gameplay mods present, same versions: the game goes on exactly;
  - a mod missing: a message names it; the game goes on from the stand-ins **[now for cards]**;
  - a mod at another version or with another hash: a message; the game goes on with the mod as it is now;
  - a gameplay mod added that the save never had: allowed; from now on the save is modded (cards, records and rules take
    effect from the load) **(D9)**; world mods excepted (new game only).
- A game once modded stays marked **[now]**.

## 9. Limits and safety [v1]

- Paths: relative, inside the mod folder; no `..`, no absolute paths, no links that lead outside. **[now]** for a card's
  `music`.
- Sizes (**D10**): a picture at most 8 times the original's size per side and at most 4096 pixels per side; a
  sound file at most 30 minutes and 200 MB; a JSON or Fluent file at most 4 MB; a whole mod at most 2 GB. Above a limit
  the file (not the mod) is refused with a message, so a too-large picture keeps the game's own.
- Files of unknown types are not read. Text files are UTF-8.
- Nothing in a mod is executed; no network access by the game for mods.

## 10. Versions

- **This spec**: `spec` = major version (1). Minor versions (1.1, 1.2 …) only add kinds, fields, effects and ids; a spec-1
  mod never stops working because of a minor version. A major version (2) may break, with a converter.
- **Program**: `engine` is a range over the program's version (semantic versioning). Each release lists which spec minor
  version it implements. Release 1.3 implements spec 1.0.
- **Ids**: an id of §5 is never renamed or reused within a major version. One that must go is marked deprecated (the
  checker warns) for at least one minor version first.

## 11. Checks and tests

- **The mod check** [v1] runs exactly the game's own checks without starting it, plus warnings (unknown files,
  overridden assets, text longer than its slot, characters missing from the font, unreachable pages). Output: file,
  line or JSON path, reason, fix hint; a JSON form for tools. Today the program checks a language pack this way
  (`--check-language-pack`) **[now]**; the mod check does the same for every kind, from the command line and in the
  Workshop.
- `tests/*.json`: scenario tests (start: a save, a new party or a Cards-page scenario; steps: the headless step
  language or card choices; expectations), run headless [v1].
- **The impact check** [v1]: our standard recorded sessions replayed with the mod loaded. A cosmetic mod must show no
  difference (otherwise it is not cosmetic and is refused as such); a gameplay mod gets the list of moments it changes.
- **Developer mode** [v1] (loader question 8): the launcher's box "Developer mode (for making mods)", `dev.mode` or
  `--dev`, off by default. With it on: an inspector that names what is under the pointer (F9: the picture's asset name,
  the text's key, the slot), the console's `reload` (the played cosmetic mods and packs read again without restarting;
  a gameplay mod needs a restart) and `rule <id> on|off` (a gameplay switch set by hand: the game plays as Custom, §8).
  The session log and problem reports say it was on.

## 12. Packaging and rights

- A mod is shared as `<id>-<version>.zip` with one top folder `<id>/`. Packing runs the check and the tests and writes
  the zip with `CONTENTS.sha256`. The launcher takes a dropped zip and puts it in `mods/` [v1].
- We host no mods. Where mods are shared is the community's choice.
- A mod contains only its authors' work: new pictures, sounds, texts, data. Never the base game's files, and not pictures,
  sounds or texts taken out of them unchanged. A translation of the game's text is the translator's work over the player's
  own files; it is distributed outside the program **(D11)**. The Workshop includes short translated samples of the
  game's opening as examples. They are the only translated game text the program carries.

## 13. Design choices (open to review)

These are the choices this draft makes. Each can still change after the review.

- **D1** One format; "pack" is only the word for a cosmetic mod.
- **D2** Data only in spec 1. A small safe expression language for card conditions may come with the card vocabulary,
  still not code. When data cannot say what a mod needs, the mod's author asks for a new seam (a new effect, condition,
  field, slot or switch, added to the engine once and open to every mod from the next release), or proposes the change
  to the game's own code, behind a switch, through the repository. A **script interface** may follow in a later spec,
  built on the seams of 1.3 and designed from what modders ask for: a script language run in a sandbox that can call
  only the game functions given to it (no files, no network, the game's own random numbers), at fixed points of the
  game, its state kept in the companion file and never in the `.SAV`, and off in the reference game. Mods will never
  load compiled code.
- **D3** `id` must equal the folder name.
- **D4** The same card number from two mods is a conflict unless the later one declares the earlier (`loadAfter` /
  `requires`). **This changes today's behaviour** (today the later wins, with a log line).
- **D5** `"next": "original"` reaches the layer below, so overrides chain. **This changes today's behaviour** (today it
  always reaches the game's card); with one mod the result is the same as today.
- **D6** Stand-ins for every new thing, so the `.SAV` stays an original save.
- **D7** World mods only for new games.
- **D8** No raw file replacement.
- **D9** Gameplay mods may be added to a running save (world mods excepted).
- **D10** The size limits of §9.
- **D11** The rights wording of §12, including that translations of the game's text are distributed outside the program.

Questions we would most like answers to: are the ids of §5 the ones you would want to address; is anything you want to
make impossible under §7 and §9; are the size limits right; does the stand-in rule (D6) work for what you have in mind;
would you want a script interface (D2), and for what.
