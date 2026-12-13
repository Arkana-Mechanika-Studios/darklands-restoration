# Original, Fixed and Restored: which rules do you play?

Darklands Restoration plays the 1992 game. The game has bugs, some small and some that change what happens to you, and it holds
a few things in its files that it never lets you reach. Since 1.2 you choose, for each new game, how the program treats them.

| | What it is | For whom |
|---|---|---|
| **Original** | The 1992 rules, bugs included. The program only mends what would damage your saved games or crash it, and plain drawing glitches. | You want the game as you remember it, or you compare it with the 1992 program. |
| **Fixed** (the default) | Original, with the bugs that change the game's decisions fixed: potions and saints that do what their descriptions say, chances that count what they should, quests and cards that pay what they promise. | You are playing the game anew and want what its own texts, the manual and the clue book promise. |
| **Restored** | Fixed, with four things the 1992 game holds in its files but never lets you reach, all switched on together: a physician's second door, weapons training with the guard, the clothmakers' guild by day, the prison rescue. | You want the game as its designers seem to have meant it. [How to find each item, with pictures: RESTORED.md](RESTORED.md) |

Fixed is never a new game. It is the same cities, cards, battles and saints; where the original program did something its own
texts say it should not, Fixed does what the texts say. Every fix has an entry in [FIXED.md](FIXED.md): what was wrong, what
happens now, how you would notice it, and since which version.

## What does not change between Original and Fixed

* Your saved games stay in the original's format, and the 1992 game still loads them.
* The cities, the cards, the map, the music and the pictures are the same.
* The program also fixes, **in both**, the bugs that damage a saved game or end the program (a cut-short save, a full item
  store, a party with an empty slot) and plain drawing glitches (a figure drawn in the wrong colours, a skill value a few pixels
  out of line). Even in Original, you do not get a broken save or a broken screen. These are listed in the sections of
  FIXED.md that say "in every rule set".

## A few differences you can see

These are the same moments played with both. Each has its entry and, where it shows, before-and-after pictures in FIXED.md.

* **Ironarm, then Essence of Grace.** Ironarm lifts a member's Strength to 55. In Original, drinking Essence of Grace
  afterwards pulls it down to 51, and the loss comes back when Ironarm wears off. In Fixed it stays at 55: healing only
  restores what was lost.
* **Potions and saints last a day.** The manual and the clue book say Deadly Blade, Strongedge, Hardarmor, Firewall and
  several saints' gifts last about a day. In Original they last for good, and a second dose adds to the first. In Fixed each lasts
  about a day and a new dose replaces the old.
* **St. Edward and a full purse.** His fee is a quarter of the purse. With a purse over about 273 florins, Original works
  it out in too small a number and charges the wrong amount. Fixed charges a true quarter, and only if a Virtue was raised.
* **Wolves, boars and horses.** The "outrun them" line against wolves and wild boars ignored your horses (the boars' chance was
  always 1%). In Fixed the chance counts the weakest rider and his own best mount.
* **The guild's teacher.** The guild masters' text promises a limit to what their teacher can teach, and the game never told you
  who teaches what or the limit. Fixed has the masters name each teacher, the skill, his ability and the fee, and a pupil stops
  gaining at the teacher's ability.
* **The tenth at the church.** Original restores the Divine Favor of an imaginary member first and never of the last real one.
  Fixed starts at the member with the best Religion and goes round.

## What a saved game records

A game keeps the rules it was **started** with, whatever you choose later, until you switch that game yourself (see [Changing the rules of a game you are playing](#changing-the-rules-of-a-game-you-are-playing)).

* A game played with Fixed or Restored records its rules inside its own save file, in a few bytes the 1992 game reads and ignores
  (the preset and any single rule that differs from it). The save is still one `.SAV` file, the 1992 game loads it, and copying
  it copies the rules.
* A game with no such record (every save from before 1.2, every game of the 1992 program, every Original game, a slot the 1992
  game saved over) loads as Original even when Fixed is chosen now; with Fixed or Restored chosen, the program tells you once, as the game loads, where to switch it (below). If a record is there but cannot be read (a damaged
  file), the game loads as Original and says so.
* If you load a game that keeps different rules from the ones chosen now (a Fixed game with Original chosen, or an old save with Fixed
  chosen), the program says so once, and where to switch it: "This game plays with the Original rules. To switch it to Fixed, press
  Alt+T, then Rules for this game." Nothing is asked while the game loads.
* A game keeps following its preset: a Fixed game records "fixed" (and any rule set by hand), not a list of today's fixes, so it picks up every gameplay fix a later version adds; a Restored game does the same with Restored.
* A potion or charm already running in a save from before keeps working as it did.

So you can start a Fixed game and, a week later, an Original one, and each keeps its own rules.

## How to switch

The choice made in the launcher, the settings file or on the command line is for **new games**. A game you are playing keeps its rules
until you switch that game, in the game's settings screen (below).

* **In the launcher:** Advanced tab, the **Rules** row (Original / Fixed / Restored).
* **In the game:** **Alt-T**, or **Settings** at the end of the Game menu. **Rules for new games** takes effect for the next new game;
  **Rules for this game** switches the game you are playing.
* **In the settings file:** `rules.preset` is `"fixed"` (the default), `"original"` or `"restored"`.
* **For one run:** `--rules original`, `--rules fixed` or `--rules restored`.

### Changing the rules of a game you are playing

A long campaign can take on the fixes, or give them up, without starting again. In the settings screen (Alt-T) the row **Rules for this
game** goes to Original, Fixed or Restored, in any direction, whenever you are not in a battle and the game can be saved (not in the inn's
roster, for instance). One question comes first, and says what stays.

* **A copy is kept first.** The game as it is now goes to `SAVES\rules-copies\`, named after its slot and the time
  (`DKSAVE3-20261201-093015.SAV`, with its `.BSV`); a copy is never written over another. The game's own list of saved games does not show
  that folder: to go back, copy a file out of it into `SAVES` under a free name (`DKSAVE<n>.SAV` and `.BSV`).
* **The game is saved again at once,** as a new file in the game's own list, with the new rules in its header, so nothing is lost if the
  program ends. Your other saves are untouched.
* **What stays as the Original rules left it.** The switch changes how the game plays from now on; it does not undo the past:
  * stats, skills and items already lost, doubled or wrongly given stay as they are (a doubled counter, a duplicated item, a fame
    cost already taken the wrong way);
  * rewards already paid, quests and facts already set the old way, and formulas already bought stay;
  * a battlefield already built keeps its layout and the enemy groups it lost; places already fought at are rebuilt with another layout
    the next time they are met under the new rules;
  * **potion and saint effects already running keep working as they did.** Lasting bonuses the Original rules gave (a weapon
    potion's bonus, an armour charm, a fire protection) stay as they are, because nothing can tell which potion or saint gave what.
* **Three clean-ups** make the new rules safe on a game the old ones played, and the question tells you which apply:
  1. **Temporary skill boosts become permanent.** Under the Original rules a saint's blessing on the whole party could be left on
     for good; the Fixed rules take such a boost back when it ends. Going to Fixed or Restored, the blessings still running are kept
     as they are, for good, so nobody loses skill when they would have ended.
  2. **A member's broken pack count is mended.** The Original game can leave an emptied pack counting "-1 items", and then the next
     item given to that member is lost. Going to Fixed or Restored, any such count is set to 0.
  3. **Bank standings start at zero.** The Original game never kept your standing with the Fugger, the Medici and the Hanse in a
     saved game, so there is nothing to carry over: going to Fixed or Restored they start at 0, and the Fixed rules keep them in
     the save from then on.
* **Where the copy goes:** in the folder `rules-copies` inside your `SAVES` folder, as said above, before anything changes.
* **Going back** (Fixed to Original) is safe, but effects the Fixed rules started (a day-long armour or fire protection, the faster travel of
  some saints) may stop working at once, because the Original rules do not know them; the question says so.
* A rule you set by hand (a single switch changed from its preset, a tester's or modder's setting: developer mode's `rule`,
  [SETTINGS.md](SETTINGS.md#developer-mode-sdl-host)) is kept across the change, and the game stays **Custom** on its new preset.

Original, Fixed, Restored and the Interface switch (Comfort or Classic) are separate choices. Comfort changes how you give orders (walking
on, the mouse wheel, members' sheets from the trade pages), never what the game decides. You can play Original rules with the
Comfort interface, or Fixed rules with the Classic one.

## Where a fix comes from

The original program is the reference. A fix is made only where the game's own texts, the manual or the clue book say what should
happen and the program does otherwise, and each fix keeps the original's behaviour beside it, tested both ways. Our own mistakes
(places where this program differed from the 1992 one) are not "fixes" in this sense: they are mended in every rule set,
Original included, and listed in the release notes.

[Everything Fixed changes](FIXED.md) · [The settings](SETTINGS.md#the-rules-preset) · [The switch register](faithfulness/SWITCHES.md)
