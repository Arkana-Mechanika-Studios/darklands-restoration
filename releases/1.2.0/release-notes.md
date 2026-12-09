Darklands Restoration 1.2 lets you choose the rules you play. **Fixed**, the new default for new games, is the 1992 game with its gameplay bugs mended, so that potions, saints, chances and rewards do what the game's own texts and the manual say. **Original** keeps the 1992 rules. **Restored** adds four things the 1992 game holds but never lets you reach. A new settings screen opens in the game with **Alt-T**. The Comfort interface gains a few conveniences, language packs get more of the game's texts and Chinese, Japanese and Korean pixel fonts, and the Darklands Workshop, still in beta, gets a new version.

**Your saved games and settings carry over.** A game saved before 1.2 loads with the Original rules, as it always played; new games start with Fixed. **A game can be switched to Fixed or Restored (or back) at any time outside a battle**, in the settings screen (Alt+T), row **Rules for this game**; a copy of the game is kept first. For what a save records and how to switch, see [Original, Fixed and Restored](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/blob/master/docs/ORIGINAL-VS-FIXED.md).

**Fixed and Restored are work in progress.** Fixed mends 72 places where the 1992 game does not do what its own texts say, and that is not everything: the register of the original's differences has 300 rows, and most of those not yet mended are undecided. Restored holds 4 things of the 94 the restoration register lists, and most of the rest still needs research. More fixes and more restorations will come in later versions, as each is researched, decided and tested. What is planned is in [the roadmap](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/blob/master/docs/ROADMAP.md) and the [restoration register](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/blob/master/docs/faithfulness/RESTORATION.md).

**You need your own copy of Darklands** (for example the GOG or Steam release, the English version 483.07). Nothing from the game is included.

## What's new

### Rules presets: Original, Fixed and Restored

- **A choice for new games: Original, Fixed or Restored.** Launcher: Advanced tab, **Rules**. Game: **Alt-T**. File: `rules.preset`. Command line: `--rules original|fixed|restored`. Fixed is the default.
- **A save keeps the rules of its game,** inside the `.SAV` itself, in bytes the 1992 game ignores: the save is still one file and the 1992 game loads it. A save with no record loads as Original; a record that cannot be read loads as Original and says so.
- **Switch a game you are already playing.** Open the settings screen (**Alt+T**) and choose **Rules for this game**: Original, Fixed or Restored, in any direction, whenever you are not in a battle. The row **Rules for new games** (the old **Rules** row) is for the next new game only. One question comes first and tells what happens.
- **A copy is kept.** The game as it is goes to the folder `rules-copies` inside your `SAVES` folder (named after its slot and the time; the game's own list never shows it, and a copy is never written over another). The switched game is then saved at once as a new file; your other saves are untouched.
- **What stays as the Original rules left it:** stats, items and rewards already lost, doubled or given the old way; quests and facts already set the old way; formulas already bought; a battlefield already built. **Potion and saint effects already running keep working as they did**, and lasting bonuses the Original rules gave (a weapon potion's bonus, an armour charm, a fire protection) stay.
- **Three clean-ups,** when you go to Fixed or Restored:
  - **Temporary skill boosts from the Original rules become permanent.** A saint's blessing on the whole party could be left on for good under the Original rules; the Fixed rules take it back when it ends, so the ones still running are kept for good and nobody loses skill.
  - **A member's broken pack count is mended.** The Original game can leave an emptied pack counting "-1 items", so the next item given to that member is lost; the count is set to 0.
  - **Bank standings start at zero.** The Original game never kept your standing with the Fugger, the Medici and the Hanse in a saved game, so there is nothing to carry over; they start at 0 and the Fixed rules keep them from then on.
- **Going back to Original is safe,** but effects the Fixed rules started (a day-long armour or fire protection, some saints' faster travel) may stop working at once, and the question says so.
- **The notice a loaded game gives when its rules differ** from the ones chosen now says where to switch it: "This game plays with the Original rules. To switch it to Fixed, press Alt+T, then Rules for this game." A game saved before 1.2 gets it once as it loads when Fixed or Restored is chosen. Nothing is asked while the game loads.
- **Both presets mend what would damage a save or a screen:** the bugs that damage saved games or end the program, and plain drawing glitches. The testers' exact mode alone keeps them.
- **Fixed** changes 72 things (it does not fix everything yet; more fixes will follow in later versions), each behind its own switch, each with an entry in `docs/FIXED.md`: what was wrong, what happens now, how you would notice it, before-and-after pictures where it shows.

### Fixed: what changed

Fixed mends **72 places** where the 1992 game does not do what its own texts, the manual or the clue book say. Below are the main ones, by area; **every one is in [the list of fixes](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/blob/master/docs/FIXED.md)**, 73 entries for the gameplay fixes (some entries cover two or three of the 72), each saying what the 1992 game does, why that is wrong, what happens now and where to see it. The complete list of titles is at the end of these notes. Fixed is work in progress: it does not fix everything yet.

**Potions and saints (20 entries)**
- Deadly Blade, Strongedge, Great Power, Hardarmor and Firewall last about a day instead of for good; a new dose replaces the old one.
- Saints give what their descriptions say (St. Polycarp, St. Charity, St. Erasmus and St. Pantaleon protect from fire, and so on).
- Healing keeps a boost: Essence of Grace no longer pulls down a Strength that Ironarm raised.
- St. Edward charges a true quarter of a large purse.

**Cards, places and the party (37 entries)**
- Chances count what they should: your horses count when you try to outrun wolves; climbing a city's walls by night.
- Rewards and quests pay: a village Schulz's task, a commission at the fortress, the dwarf king's iron door.
- The potion thrown at footpads is used up; what a shop stocks and an alchemist sells; the church tenth reaches the whole party.
- Standing with the Fugger, the Medici and the Hanse survives saving and loading.

**Camp (9 entries)**
- Teachers cannot teach past their ability, and the guild masters tell you the skill, the ability and the fee.
- Stopping a brew gives back its ingredients; a stay ended by an empty row ends the stay.

**Battles (7 entries)**
- An empty enemy group no longer drops the groups after it; a cloud that has gone no longer blocks shots; keys with nobody selected do nothing.

Original keeps the 1992 behaviour for all of these. Beyond the 72, both Original and Fixed mend 46 bugs that damage a save or end the program, our own mistakes, and plain display glitches.

### The settings screen

- **Alt-T**, or **Settings** at the end of the Game menu, opens the screen over the game, in both interfaces. The game stands still behind it.
- **Rows:** Picture, Window size, Full screen, CRT curvature, Interface, **Rules for this game**, **Rules for new games**, Language, Fonts, Sound card, Roland ROMs, Sound pack, SoundFont and Clean drawing. A note says when each change takes effect (at once, after a question for the game being played, for the next new game, at the next start). Changes to the other rows are written to the settings file the launcher uses; Rules for this game changes the game, not the file.
- **The settings screen's texts wrap and fit in every language,** Chinese, Japanese and Korean included, and its question box grows to its text.
- **Drawn in the game's own style** and translated by a language pack.

### Restorations: the Restored rules

- **A third preset, Restored: Fixed plus four things the 1992 game holds in its files and never lets you reach,** all on together. Choose it on the launcher's Rules row, in the game's settings screen or with `--rules restored`.
- **The physician's second door** in a city's business district.
- **Weapons training with the city guard,** once a day while the city is not hostile to the party.
- **The clothmakers' guild sells its armour by day** too.
- **The prison rescue:** a bribe that works and a won fight free the imprisoned companion, as releases 483.04 to 483.06 did.
- Each has a page with how to find it, what happens and screenshots from play (`docs/RESTORED.md`). Original and Fixed are unchanged. The Hussite band on the road is not in 1.2: its war never ends, and its consequences are not weighed yet.
- **Restored is a start.** The restoration register has 94 items: 4 are built and in Restored, 14 are candidates, 60 need research, 4 wait for something, 9 are rejected for now and 3 are fixed elsewhere. More will follow in later versions, when each is researched and checked against the original.
- **A game follows its preset:** a Fixed or Restored game records the preset's name, so it picks up the gameplay fixes a later version adds.

### The Comfort interface

- **The mouse wheel in menus and the card menu keys are part of Comfort** and no longer have rows of their own on the launcher; the old keys and options are still read.
- **Walking on the map can be steered:** a direction key turns the walk, the opposite key turns it around, and a click or any other key stops it ([pull request 6](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/pull/6), by senner007).
- **F1 to F5 open the members' sheets at the merchant's barter and the inn's item store** ([GitHub issue 9](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/9), reported by senner007), and a click on the party or F1 to F5 do so on the loot page ([GitHub issue 10](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/10), reported by senner007), where the original has no way to.
- **An asterisk marks the items a member has equipped** in the pack lists of the barter, the item store, the loot page and the character sheet, so a quick key does not sell a worn weapon unseen ([GitHub issue 4](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/4), reported by senner007).
- **At a card menu, ↑ / ↓ put the pointer just past the widest line,** so the hand no longer covers the start of the line it lights ([GitHub issue 11](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/11), reported by senner007). It stays there after the party has left a place and come back, in a potion's or saint's box too (see the hand after the map, below).
- **Card menus with submenus work with the keys** ([GitHub issue 15](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/15), reported and fixed by senner007): with Comfort, ↓ onto a potion's or saint's line opens its box as the mouse does, ↓ again lights the box's first entry and ↑ / ↓ go round its entries; ← leaves the box for the next line of the menu, and ↑ with no entry lit goes to the line above. The pointer waits at the box's corner and then at its right edge, so it covers none of the words. Before, the keys moved only along the menu and left the box up beside another line. Classic keeps the original's keys.
- **The Pack and Saints scrolls open on the right of the character sheet,** wide enough for long item and saint names, so the figure stays in view while they are open ([pull request 16](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/pull/16), written by senner007).
- **Shift+↑ / Shift+↓ move the lit item in the Pack** on the character sheet, one line at a time, and the highlight goes with it, as when it is dragged with the mouse ([GitHub issue 18](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/18), proposed by senner007).
- **Party creation is easier to use** ([GitHub issue 17](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/17), reported by senner007): Delete from the Party and Kill Character stand right under Add to the Party, the commands that would do nothing are greyed (Add for a character already in the party or a full party; Heraldry, the image and the colours for a character not in it), and ← / → no longer move the highlight. The keys are unchanged.
- **Shift with an arrow in a battle only scrolls:** the pointer and the order cursor stay where they are, so letting the key go no longer clicks on another square ([GitHub issue 13](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/13), reported by senner007).
- Classic keeps the 1992 behaviour for each of these.

### Battles

- **Shift with an arrow scrolls at the edge scroll's steady pace,** ten steps a second at most, instead of one step, a pause and then three times faster ([GitHub issue 12](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/12), reported by senner007).
- **Shift with the pointer at an edge** is as before.

### Translations

- **The docks' destinations, the foreign traders' and merchants' titles, the names the cards make up (a hermit, a village's Schulz, a rival dragon slayer) and the burnt ship's saint are in the pack's words** ([GitHub issue 5](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/5), reported by ycsqwan). A test now fails if a card puts a name into its text without the pack.
- **The notice a saved game gives when its rules differ** and the settings screen are translatable, and a pack that holds them shows them. The new texts of the rules switch have ids under `id:rw.settings.rules-game.*` and `id:rw.save.rules-switch.*`; the old Rules row now reads "Rules for new games" (same id, so packs keep working but should re-read it). The pack check measures the new texts too.
- **A pseudo-locale pack** (`--pseudo-language-pack`, to check that texts fit) no longer stops the game at the first amount of money.
- **Pixel fonts on a grid, for Chinese, Japanese and Korean packs** ([GitHub issue 5](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/5), reported by ycsqwan). A pack's font file can say how far apart its rows are (`"layout": {"line": 9}`), and the shops' page (barter, item store, loot) and the character sheet then draw their lines that far apart, the lists with as many rows as fit. A pack can also move the columns those screens open to it (the sheet's age and "(F)" / "(M)", its attributes and skills, the shops' lines and lists) and place their texts, and the pack check says what does not fit. The translator's guide has a section, "Pixel fonts on a grid", with a worked example and a test pack of our own font. Without such a pack every screen is the original's. It was tried with the issue reporter's Chinese pack, given a line of 9.

## Faithfulness fixes

Places where our game differed from the original program. They are fixed in every rule set, Original included: the Original rules are the faithful game, checked against the original in every release.

- **The citadel's courtyard after one of its trials.** Back in the courtyard from one of the citadel's rooms, the party now starts at that room's door with the courtyard empty, and the finished rooms have their doors marked, as in the original. Our game built the courtyard fresh every time and made the party fight its guards again. Wrong since 1.0.0.
- **The message box on the world map** (a place noticed on the way, such as a robber knight's territory). Its lines are a pixel further apart, the pointer is hidden while it waits, and the key that closes it no longer sends the party on to a clicked point. Wrong since 0.9.0.
- **A crash at the camp after hiring the Bowyers' guild teacher.** The camp no longer stops when the pointer passes over "Train or Study" in that town; the teacher now teaches the Bowyers' own skill. Wrong since 0.9.0.
- **The church tenth with the Original rules** keeps the original's quirk (an imaginary member takes the first 31 of each share), as the original does.
- **The hand after the map:** once the party has been on the travel map, the hand is drawn where the mouse acts again, on the cards, in the camp and in the shops. The 1992 game drew it 5 pixels to the left from then on, so a line lit up while the hand stood beside it ([GitHub issue 11](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/11), reported by senner007).
- **The figure on party creation:** a click on a member's name shows that member's figure, and Delete from the Party and Kill Character clear it at once. The 1992 game changed it only with ↑ / ↓ ([GitHub issue 17](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/17), reported by senner007).
- **A dropped item on the character sheet:** with the Pack open, an item dropped with D no longer comes back on the figure when the Pack is closed, nor takes the top of the helmet with it ([pull request 16](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/pull/16) and [GitHub issue 18](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/18), reported by senner007).
- **Old letters on the character sheet:** after the Pack, Formulae or Saints scroll was open, the equipment box no longer shows its first letter over the old one or loses its top line, and the load box no longer shows the old load under the new ([GitHub issue 18](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/18), reported by senner007).
- **Reordering the Pack with the mouse:** after an item is dragged to another line, the highlight follows it, and U, A, D and P act on it, not on the item that slid into its old line ([GitHub issue 18](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/18), reported by senner007).
- **Finding towns on the party information's map:** the tip of the hand on a town's dot shows that town ([GitHub issue 8](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/8), reported by senner007).
- **Groningen after a game loaded in the wilderness** (already in 1.1.5; [GitHub issue 7](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/7), reported by senner007).
- **14 new recorded sessions** load games saved in the wilderness next to a castle, a tower, a monastery, a village, a cave, a mine and a ruin, and games the original itself saved at those places; all agree with the original and are part of every release's check.

## The Darklands Workshop (beta)

Version **1.2.0-beta.3**, in this release's files (below).

- **A new Workshop beta** ships with 1.2, in the same release. It stays in beta. It plays with the 1.2 game or later: with an older game beside it, it says so and why (playing a card from the Cards page came with 1.2), and which release to download, instead of starting a game that would quit at once.
- **The Cards page** shows the game's cards, their exits and the world's state as a graph, a card view and a world-state view; "what if" panels; play this card or branch from a chosen state; the original side by side. **It works in the published Workshop:** the card engine travels inside the Workshop (about 15 MB, unpacked once into its data folder), and the card database is **built on your machine from your own game folder** the first time, about a minute, and again only when the Workshop or the game files change. The game's texts are never shipped. A Workshop built without git says that the Cards page is not available.
- **The new texts** (the settings screen's, the saved game's rules notice, the monastery's per-tutor fees line and the burnt ship's saint) are in the editor, with the others.

**Fixes from a translator's whole way** (from a new pack to playing it, with a Chinese pack as well):

- **The card preview** of a pack with its own TrueType font fits its pane again: when four screen pixels to a game pixel do not fit, it is shown at two or one, still sharp. It ran off the pane's edge, even in a maximized window.
- **Texts given word for word as the English are marked** (a half-filled blue ring), listed by the new **English** filter and counted apart at the foot of the list. They counted as translated before. The mark is a hint only: a name or "OK" is often right as it is.
- **The check** measures an age-box text not yet translated in the English, as the game shows it. It measured it by its key, which gave false overflows and advice that contradicted itself, until all four of its texts were translated.
- **For Chinese, Japanese and Korean,** **Font pack…** and making a new pack now say in a dialog what the font needs, and point to "Pixel fonts on a grid". The Workshop reads a pack's fonts and `interface/layout.json` again before its check and a test game: a file changed by hand was seen only when the pack was opened again. A file it cannot read is said, never written over; saving writes `layout.json` only when the Workshop's own Layout panel changed it.
- **In a card text's rows,** Tab and Shift+Tab go to the next and the previous row, and past the last or the first to the window's other controls. Tab typed an invisible tab into the card.
- **A plural** (the money words) opens with the English's forms in its fields, and a choice is compared by its selector. The editor said its forms were "left out" once they were translated.
- **Every card has a readable title** in the list: 110 card files (456 texts) showed only their file's name, such as "$BARBE00"; they now read "Barber surgeons guild", "Dwarf door of the apostles" and so on, in our own words.
- **The search** finds a text by its card's or screen's title ("City church by day"); an item's two names are listed as "name" and "short name"; a name's hint gives the original's length in letters instead of its bytes.
- **The launcher** lists a translation pack by its name, when its font has the letters, and stores a pack inside the settings file's folder as a path relative to that folder, so the folder can be moved with its packs. The Workshop says when the launcher's settings file (beside the program, or in the application data) names another copy of the game than the one the Workshop checks against. A new pack's `pack.json` keeps its name in its own letters, and the list's items have names a screen reader can say.
- **The guide's section on Chinese, Japanese and Korean** follows 1.2 (a pixel face at its grid, a layout line, a column moved), and says why their card texts start without a decorated capital: these languages have no capitals.

## Faithfulness

The testers' exact mode still plays exactly as the original. All 1057 recorded battles and whole-game sessions were replayed against this build and agree with the original.

## Reporting a problem

If you find a crash, something that looks or sounds wrong, or anything that plays differently from the Darklands you remember, report it. In the game, **Ctrl+F12** (or "make a problem report" in the launcher) packs the logs and your last saved game into a zip and opens the GitHub issue form. Nothing is sent by itself. Ideas and impressions are welcome on the Discord (https://discord.gg/HjzWvmHhqZ).

## Thanks

Thanks to senner007, who reported GitHub issues 4, 7, 8, 9, 10, 11, 12, 13, 15, 17 and 18, also fixed 15, wrote pull requests 6 and 16 and proposed the Shift keys that reorder the Pack, and to ycsqwan, whose reports in issue 5 shaped the language-pack work, the pixel fonts included.

## Getting started

1. Download `DarklandsRP-1.2.0-win-x64.zip` (Windows) or `DarklandsRP-1.2.0-linux-x64.tar.gz` (Linux and Steam Deck, experimental) and unpack it into a folder of its own, or over your 1.1.x or 1.0 folder. On Linux, unpack with `tar` so `DarklandsRP` stays executable.
2. Start `DarklandsRP Launcher.exe` (Windows) or `./DarklandsRP-Launcher` (Linux), choose the game folder and the settings, then press Play.
3. For MT-32 music, put your MT-32 or CM-32L ROM files in the `MT32_ROMS` folder.

To translate: download the Workshop (`DarklandsWorkshop-1.2.0-beta.3-win-x64.zip` or `DarklandsWorkshop-1.2.0-beta.3-linux-x64.tar.gz`, below) and unzip it into the same folder.

## Files

| File | |
|---|---|
| `DarklandsRP-1.2.0-win-x64.zip` | Windows x64: the game, the launcher, the guides (`docs/`), the HD fonts pack (`packs/fonts`), and empty `mods`, `packs/languages` and `packs/audio` folders |
| `DarklandsRP-1.2.0-linux-x64.tar.gz` | Linux x64 (experimental): the same |
| `DarklandsWorkshop-1.2.0-beta.3-win-x64.zip` | the Darklands Workshop (beta), Windows x64: unzip it into the game's folder |
| `DarklandsWorkshop-1.2.0-beta.3-linux-x64.tar.gz` | the Workshop (beta), Linux x64 (experimental) |
| `*.sha256` | the SHA-256 checksum of each package |
