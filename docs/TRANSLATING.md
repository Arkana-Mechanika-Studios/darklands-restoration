# Translating Darklands with the Workshop

This guide is for translators, not programmers. It takes you from nothing to a translation you can play and share. The
full reference, with every detail, is [LOCALISATION.md](LOCALISATION.md).

## What you need

* **Darklands itself**, the English version (GOG or Steam). Your translation is built on your own copy of the game: the
  Workshop reads the English from it, and nothing of the game comes with the Workshop.
* **Walpurgis, the game's program, 1.2 or later** (the `Walpurgis` download; before 1.3 it was called the Darklands
  Restoration Project, `DarklandsRP`): it plays your translation.
* **The Walpurgis Workshop** (its own download): the editor.

## Installing the Workshop

Unzip the Workshop's download into the `Walpurgis` folder. It makes a `Workshop` folder there, holding
`WalpurgisWorkshop`. Start it. The first time, it looks for your game as the launcher does; if it cannot find it, click
**Choose the game folder…** and pick the folder that holds `DARKLAND.EXE`.

If the game beside the Workshop is older than 1.2, the start page says so: download the newer game from the releases
page and unzip it over the old one (your saved games and settings stay). Until then you can edit and check your pack;
only playing it waits.

![The start page](translating/1-start.png)

### Where the Workshop keeps its things

The Workshop is portable, as the game is. It keeps its own things in a `workshop-data` folder next to
`WalpurgisWorkshop`, so a Workshop copied onto a USB stick or another computer takes them along:

* `settings.json`: the game folder, the packs opened lately and the author's name;
* `cards`: the card database the Cards page builds from your game, and the Workshop's own copy of the card files;
* `scenarios`: the scenarios you saved on the Cards page;
* `try`: the test copies the Records page plays;
* `sample-saves`: the saves of the samples played from the start page.

Your packs are never in it: each lives in the folder you made it in.

If the folder next to the Workshop cannot be written (for example under Program Files), the Workshop uses a folder of
your own instead: `%LOCALAPPDATA%\WalpurgisWorkshop` on Windows (AppData\Local), `~/.local/share/WalpurgisWorkshop` on
Linux. It checks this each time it starts, by writing and deleting a small test file.

A Workshop older than 1.3 kept these things in `%APPDATA%\DarklandsWorkshop` (AppData\Roaming; on Linux
`~/.config/DarklandsWorkshop`); a 1.3 test build from before the rename to Walpurgis, in `%LOCALAPPDATA%\DarklandsWorkshop`.
The first time the new Workshop starts, it copies that folder into its own once (the test build's, when there are both),
and leaves the old one where it was: you can delete it yourself when you no longer use the older Workshop.

`--cards-db <folder>` still puts the card database in a folder of your choice.

## The samples

The start page lists **Samples**: short excerpts of the opening (the city square and the church by day, and a few
screen headings) in French, Spanish, Polish, Russian and Greek, the church in Japanese and Korean, and a French sample of
screen layouts. They show what a finished translation looks like. Each has two buttons:

* **Play** starts the game with it, at the church. It plays straight from the Workshop's shelf of examples
  (`Workshop\examples\sample-languages`), in its own font; its test saves are kept apart from your games.
* **Start from this sample** makes your own pack from it: it asks a name, copies the sample (its font included) into the
  game's `packs\languages\<name>` and opens the copy.

The samples themselves never change: the shelf is read-only, and everything you make lives in the game's folders.

## Making your own pack

Click **New pack** (Ctrl+N). Choose your language from the list (type its name or its code), give the pack a name and
your name. The Workshop makes the pack in the game's `packs\languages` folder, where the game's launcher finds it. Leave
**Build a matching font** ticked when it is offered.

A pack you open from somewhere else (**Open folder…**, for example `D:\Packs\fr`) can be edited and played as well. A
line over the editor says it is not in the game's packs, so the launcher won't list it; **Add to the game** copies it into
`packs\languages` (under a name you give: if a pack of that name is already there, nothing is overwritten and you are
asked for another) and goes on with the copy. The folder you opened stays as it was.

Keep a zip of every pack you make (the Workshop's **… › Export texts…**, or zip its folder): deleting the game's folder deletes the packs in it. Unpacking a new version of the game over the old one leaves `packs\languages` (and your other packs and mods) alone.

![The New pack dialog](translating/2-new-pack.png)

A pack is a plain folder: a `pack.json` naming it, and your texts in `.ftl` text files. You never need to edit them
by hand.

## Fonts for other alphabets

The game's fonts only have the English letters.

* **Latin, Greek and Cyrillic:** the Workshop builds pixel fonts in the game's own style, with your letters added
  (**… › Font pack…** at any time), into your pack's `fonts` folder. The game's **HD fonts** (TrueType, shipped with
  the game) also cover these alphabets.
* **Chinese, Japanese and Korean** need a TrueType font, such as Noto Sans CJK (free, SIL Open Font License), and the
  high-resolution display. The Japanese and Korean samples show how: the font sits in the pack's `fonts` folder and
  `fonts/slot1.json` to `slot3.json` name it. A pixel face drawn on the game's grid is the sharpest (below).

### Chinese, Japanese and Korean: fonts on a grid

The screens were laid out for the original's 6 and 7 pixel fonts, in rows 8 apart. Since 1.2 a pack can give its rows
the height its font needs and move the columns that need room ([Pixel fonts on a grid](LOCALISATION.md#pixel-fonts-on-a-grid)):

* **Draw the font at its own grid.** A pixel face of 8 pixels gets `"size": 8` in `fonts/slot1.json` to `slot3.json`.
* **A layout line for slot 1.** `"layout": { "line": 9 }` in `fonts/slot1.json` puts the shops' and the character sheet's
  rows 9 pixels apart; the check says when rows no longer fit their room.
* **Move a column.** `interface/layout.json` moves the columns the screens open to packs, such as the character sheet's age
  box (`age.column`). The guide's worked example fits "(F)" / "(M)" in full-width brackets.
* **`lines: 2` where a text needs it.** A text that does not fit can get a second line, or more width, in the same file.
  The check says when a widened text may cover another one.

The Workshop's **Font pack…** builds pixel fonts for Latin, Greek and Cyrillic only: for these languages you write the
font files by hand, as above. The Workshop reads them again before its check and before a test game.

Chinese, Japanese and Korean have no capital letters, so a card text in them starts without the decorated capital the
English has. This is by design.

## The editor

![A card text in the editor](translating/3-card-text.png)

* **The list** on the left holds every text, grouped by card or screen ("City church by day", "Barter"). Filter it
  (**To do**, **Done**, **Review**, **Problems**, **English**) or search; the search finds a text by its words, its key or
  its card's or screen's title. A green dot is translated, an amber one marked for review, a red one has a problem, an
  empty ring is still to do. A half-filled blue ring is a text the pack gives word for word as the English (left in
  English?): **English** lists them, and the count at the foot of the list keeps them apart from the translated ones. The
  mark is only a hint: a name ("Falchion", a saint's, a city's), "OK" or a word your language borrows is often right as it
  is, and the check never counts it as a problem.
* **Rows.** A card text opens in rows: the introduction, each passage and each option line in a field of its own, the
  English beside it. Write only the words: a new line is a line break, a blank line a new paragraph. The option markers
  and the "…" lead-ins are added for you. **Raw** shows the file's form, tags and all.
* **Chips** under your translation are the English's names and tags (`$PlaceName`, `$Money1`, a line break…). Click one,
  or press **Alt+1** to **Alt+9**, to put it where the cursor is. The editor tells you which ones you left out.
* **The preview** on the right draws your text as the game draws it, in the game's font, as you type.
* **The width bar** under a screen text says if it fits: green no wider than the English, amber wider but inside its
  box, red too wide.
* **Layout** (under a screen text's preview) gives a text that needs more room a wider box, a second or third line,
  another font or a small move. The French layouts sample shows it.

![A screen text, its width bar and layout](translating/4-screen-text.png)

**Keys:** **Ctrl+Enter** accepts a text and goes to the next one to do; **Ctrl+↓** / **Ctrl+↑** the next and previous to
do; **F8** the next problem; **Ctrl+S** saves.

## Glossary and variables

* **Money.** A card's `$Money1` is an amount the game writes from your pack's money words (`ui.ftl`: the florins, groschen
  and pfennigs with their plural forms, and how two or three are joined). Until you translate them it writes the amount in
  English; the editor says so beside a text that uses `$Money`, with **Show them**. The samples show how (the French one:
  "1 gros et 1 denier").

* **Glossary** keeps the terms you agree on (a saint's name, "Kloster", "groschen"…). When a text's English holds one,
  it is listed above your translation, marked if your words do not use it.
* **Variables** holds your language's own little words that change with a character, such as "his" and "her". The
  game's names and numbers (`$PlaceName`, `$Money1`) are filled in when the game shows the text: keep them.

## Check

**Check** runs the game's own check on your whole pack: letters the font lacks, a lost `$Name`, a text past its box,
a changed hot-key letter. Its findings open under the editor; double-click one to go to its text. **F8** steps through
them.

![The check's findings](translating/5-check.png)

## Play in game

**Play in game** saves and starts the game with your pack, **at the text you are on**: a quick-start party, at that
card's passage or with that screen open. The small arrow beside it has **From the start**. Your test games are saved
inside the pack's own `.workshop` folder, never with your real saved games.

Some texts cannot be reached this way (after a battle, deep in a story); the game then says so plainly and opens at the
nearest point. The preview always shows every text.

## The Cards page

The **Cards** page shows how the game's cards fit together: which texts a card can show and when, where its options
lead, and the world's state it reads and changes (a city at war, the hour, a quest). It helps when you want to know where
a text appears before you translate it. Open it from the **…** menu (**Cards…**), or start the Workshop with `--cards`.
It only reads: nothing you do there changes your pack or your game.

![The Cards page's graph of all the cards](translating/7-cards.png)

* **Graph** draws every card and its exits; filters light up the war, fair and politics cards. Double-click a card to
  open it.
* **Card** shows a card as the game draws it, its text blocks with the conditions that show them, and its ways in and
  out. **World state** lists what the cards read and write.
* **Play this card** starts the game at that card, on a Quick Start party, with the world set as the card needs. It is a
  preview: the way there is skipped, so what the cards before it would have set may be missing. Its saves stay in the
  Workshop's own folder.

The first time, the Workshop builds the card database from your own game folder. It takes about a minute, and is done
again only when the Workshop or the game's files change. It holds your game's texts, so it stays on your computer and is
never sent anywhere. The technical details are in [CARD-MAP.md](CARD-MAP.md).

A card's code file opens when you click its name. The Workshop carries its own copy of the card files, unpacked into its
data folder (`workshop-data\cards` next to the Workshop, see [Where the Workshop keeps its
things](#where-the-workshop-keeps-its-things)), and that is the copy it opens. If you work on the game's code in your own clone
or fork, start the Workshop with `--sources` and that folder (the one with `Darklands.slnx` and `src` in it), for example
`WalpurgisWorkshop.exe --sources C:\path\to\darklands-restoration`. The Cards page is then built from your code, and the
links open your files. A Workshop built from your clone finds it by itself.

## Export, import and Copy for AI

* **… › Export texts…** writes texts to a file for another tool: JSON, a spreadsheet (CSV) or XLIFF (for CAT tools and
  DeepL). Each text comes with its context, its room and what it must keep.
* **… › Import texts…** reads such a file back. Every text it sets is marked for review, a text you already reviewed is
  never overwritten, and a summary lists what came in and what is too long or broken.
* **Copy for AI** puts the current card or screen on the clipboard as a request an AI chat understands. Paste the
  chat's answer back with **Paste result**: it goes through the same import and summary. The Workshop itself sends
  nothing anywhere.

![An export](translating/6-export.png)

## Sharing your pack

Zip the pack's folder (in the game's `packs\languages`) **without** its `.workshop` folder (your test saves). Players
unzip it into the game's
`packs/languages` folder and choose it in the launcher's **Language pack** row (Advanced tab). A pack without a font of
its own can be played with the game's **HD fonts** (the launcher's **Font pack** row), or its pixel font built from the
player's own game (the Workshop's **… › Font pack…**, or `Walpurgis --make-font-pack <pack folder>`, with
`--scripts latin,cyrillic` or `--scripts latin,greek` for those alphabets).

A sample can be played from the launcher too: copy its folder from `Workshop\examples\sample-languages` into
`packs\languages` (or use **Start from this sample**).

Translations of the game's text are yours to host: the project does not distribute them (the samples are a few short
excerpts, to show the tool). Tell others on the Discord or in a GitHub issue for your language.

## Reporting a problem

**… › Report a problem…** makes a zip beside the program with what helps us (the Workshop's log, your pack's name and
version) and opens the report form on GitHub. Nothing is sent by itself: you attach the zip and describe what happened.

Questions are welcome on the Discord: <https://discord.gg/HjzWvmHhqZ>.
