<!-- DRAFT for 1.2.0: gathered while 1.2 is made; finished before the release (docs/RC-CHECKLIST.md, A0), and this line removed. -->
Darklands Restoration 1.2.0

## Faithfulness fixes since 1.1

Places where our game differed from the original program. They are fixed in every rule set, Original included: the
Original rules are the faithful game, checked against the original in every release.

- **The citadel's courtyard after one of its trials.** Coming back to the courtyard from one of the citadel's rooms, the
  party now starts at that room's door with the courtyard empty, and the rooms already finished have their doors marked,
  as in the original. Our game built the courtyard fresh every time and made the party fight its guards again: the court
  builder never got the last castle's flags, as the original's does. Wrong in every release since 1.0.0. Proven against
  the original by two recorded sessions from a player's saved games at the courtyard (`court-return`, `court-gate`).
- **Groningen after a game loaded in the wilderness** (already in 1.1.5). A game saved on the world map and loaded again,
  then taken straight to Groningen, showed the city wrong: a stray `Ö` before its name, no Stadtplatz and no Markt on the
  main street, the inn's name missing, a city lord's title left as `CityLordTitle`, and the city's own numbers (the toll
  at the gate, for one) read from the wrong place. The game now reads Groningen's own record on arrival, as the original
  does. Wrong since 0.9.0 (GitHub issue 7). Proven against the original by a recorded session (`wild-load-groningen`).
- **The message box on the world map** (a place noticed on the way, such as a robber knight's territory). Its lines are
  now one pixel further apart, as in the original; the pointer is hidden while it waits; and the key that closes it stops
  a walk to a clicked point, as in the original, where our game walked on. Wrong since 0.9.0. Found by the new sessions
  below (`lta-robber-cairn`). Before and after pictures: `docs/FIXED.md`, "The message box on the world map".

- **A crash at the camp after hiring a Bowyers' guild teacher.** The Bowyers' guild master's teacher is listed under a skill
  number no skill has; our game looked its name up and stopped as soon as the pointer passed over "Train or Study" at an inn
  or camp in that town (since 0.9.0). The camp now shows an empty line for him and his lessons teach nothing, in every rule set.
  The Bowyers' guild master now hires a teacher of the Bowyers' own journeyman's skill (in every rule set, Original included;
  the 1992 lesson, which added a point to the next member's Edged Weapons, stays in the testers' exact mode only).
- **The church tenth with the Original rules.** When the party gives a tenth, the original takes the party's best Religion
  value for a member's number, which points past the party; that phantom member always took the first 31 of each member's
  share, so a small tenth healed nobody's Divine Favor. Our game gave the whole share to the members. It now keeps the
  phantom's 31, as the original does. Proven against the original by replays after seven different
  screens. The Fixed rules start the tenth at the best Religion member and are unchanged.

New recorded sessions, after GitHub issue 7: a game saved in the wilderness next to a count's castle, a robber knight's
tower, a monastery, a village, a cave, a mine and a ruin is loaded and the place entered, saved there and loaded again,
and then the place's choices taken; and games the original itself saved at those places are loaded from the start
screen. All 14 agree with the original and are now part of every release's check.

## Battles

- Shift with an arrow now scrolls the battle view at the same steady speed as Shift with the pointer at an edge, ten steps
  a second at most (GitHub issue 12). It followed the keys' repeat: one step, a pause, then three times faster. In the
  original both go at the speed of its drawing, which is why they matched there.
- With the Comfort interface, Shift with an arrow now only scrolls the battle view: the pointer and the order cursor stay
  where they are, as with Shift at an edge (GitHub issue 13). The arrow moved them as well, so the cursor ended up on another
  square, often one it cannot go to, and letting the key go clicked there. Classic keeps the original's behaviour.

## Fixed rules: potions, saints and the banks

In the Fixed rules (the default for new games; Restored too), what the potions and the saints give now lasts about a day,
as the game's own texts say, and does what they describe (in Original nothing changes). Each with its own entry in
`docs/FIXED.md` ("Potions and saints"):

- Deadly Blade, Strongedge and Great Power last about a day, replace each other's dose, and work with the weapons the
  manual names.
- Hardarmor and Firewall last about a day; Firewall guards against flame (Arabian Fire, a dragon's breath) only.
- St. Polycarp, St. Charity and St. Erasmus give fire protection for about a day instead of a lasting charm.
- St. Pantaleon: fire protection 30 and +1 armour against wolves, boars, bears and spiders, about a day.
- St. Patrick: +2 armour against missiles for about a day; St. Dunstan: the party's metal armour 20 points better for
  about a day.
- The party's standing with the Fugger, the Medici and the Hanse survives saving and loading.

Potions and charms already in a saved game stay as they were.

More of the same, also each with its entry in `docs/FIXED.md` and before / after pictures where it shows (and
`docs/SAINTS.md`: what every saint the Fixed rules change gives, the gifts their descriptions leave out included):

- Healing (Essence of Grace, a saint) no longer pulls down an attribute a boost has lifted above its maximum.
- Great Power makes the weapon's quality 14, 22 or 30 points better for about a day, as the manual says, instead of
  scrambling its damage and penetration.
- St. Dismas helps the whole party; St. Christopher heals a little and speeds overland travel for a week; St. Michael
  improves the party's weapons and armour in fights for about a day; St. Anthony heals Strength and Endurance instead of
  lifting them for a day; St. Thomas Aquinas raises Religion, and the party's standing where there is a monastery or a
  university.
- The potion thrown at footpads is used up.
- Outside a city's walls at night, the grapple and everybody climbing have the climbers' own chances, as by day.
- Wolves and wild boars: the "outrun them" chance counts the horses (the weakest rider's Riding plus his own best mount).
- The dwarf king's iron door: both riddles that led to his first warning lead to his own scene, and the door list holds each
  door once.
- The tenth at the city church restores the Divine Favor of the best-Religion member first and then everybody in turn.
- A guild's teacher cannot take a pupil past the teacher's ability, and the guild masters now say so: after the first reply
  the leader names each teacher, the skill, his ability and the fee.
- The texts that name a teacher's fee (the guilds' journeymen, the monastery's tutors) tell what the camp charges, not a made-up
  figure; the monastery's three tutors, whose fees differ, then each have their own fee named on a short page after the text,
  one line per tutor (two new translatable texts, `id:rw.fixed.tutor-fee*`).
- Quests are no longer taken for facts: the dragon's blight starts gentle and its reward goes to the right city, the mine
  statue at $MineT10 curses as designed, and a robber knight's raids count from 0.
- Hardarmor gives what the clue book's table says on the armour worn, thickness and quality, for about a day.
- A failed brew's mishap follows the formula's risk the right way round: none at low risk, an explosion in 1 mishap in 3
  at moderate risk and in 3 in 4 at high risk.
- St. Nicholas, St. Theodore Tiro and St. Eustace give what their texts say (Nicholas: Agility, Charisma, Riding, his
  standing only in Nancy; Theodore Tiro: all weapon skills, Riding, Charisma; Eustace: five weapon skills and a week of
  faster steps through woods).
- St. Edward charges a true quarter of the purse (it wrapped above about 273 florins), only when a Virtue was raised, and
  heals Endurance instead of lifting it for a day.

## The Comfort interface

- At a merchant's barter and at the inn's item store, F1 to F5 open the members' sheets, as a click on the party does
  (GitHub issue 9). Classic keeps the 1992 pages, where only the click opens them.
- On the loot page, a click on a member or F1 to F5 open the members' sheets, so you can see who can carry what before you take it
  (GitHub issue 10). The original has no way to open a sheet there, and Classic keeps it so.
- In the pack lists of the barter, the item store and the loot page, an asterisk before a line marks an item the member has
  equipped, so a quick key does not sell or put away a worn weapon or armour unseen (GitHub issue 4). The character sheet's Pack
  list marks them too, which also shows what the sign means. The mark only shows; Classic keeps the 1992 lists, which mark nothing.
- At a card menu, ↑ / ↓ (and the mouse wheel) with the pointer off the lines now put the pointer just past the end of the
  widest line, so the hand no longer covers the start of the line it lights (GitHub issue 11). Classic is unchanged.
- The card menu keys now reach the item and saint boxes (a potion, a saint to call upon): ↓ onto the line opens its box, ↓ again
  lights its first entry and ↑ / ↓ go round its entries; ← leaves the box for the next line of the menu, and ↑ with no entry lit
  for the line above. Before, the keys moved only along the menu and left the box up beside another line. Classic is unchanged.
  Reported by senner007 ([#15](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/15)), fix by senner007.

## Translations

- The untranslated-text audit came out in 1.1.4 (texts a pack never reached, letters lost in some texts, the pronouns):
  see its notes. In 1.2 a pack also names the rules in the notice a saved game with other rules gives.
- The docks' destinations ("boat to …") are in the pack's words: they were the only place names a card put into its
  text without the pack (GitHub issue 5). The foreign traders' and the merchants' titles and the names of the people the
  cards make up (a hermit, a village's Schulz, a rival dragon slayer) and the saint's name on the burnt ship are in the
  pack's words too; a member who joins keeps
  the original's name, as the saved game stores it. A test now fails if a card fills a name into its text without the pack.
- A pseudo-locale pack (`--pseudo-language-pack`, for checking that texts fit) no longer stops the game at the first amount of
  money: a language the plural rules do not know counts with English's plurals.
- Pixel fonts on a grid (GitHub issue 5): a pack's font can give the screens' rows a layout line (`"layout": {"line": 9}` in
  its slot's file), and the shops' page and the character sheet then draw their lines that far apart, the lists with as many
  rows as fit. A pack can also move the columns those screens open to it (the sheet's age and "(F)" / "(M)", its attributes
  and skills, the shops' lines and lists) and place their texts, with the check saying what does not fit.
  docs/LOCALISATION.md, "Pixel fonts on a grid".
- Without a pack every screen is the original's, as before.

## The Workshop and the launcher, for translators

Found by going a translator's whole way once, from a new pack to playing it, with a Chinese pack as well:

- The card preview of a pack with its own TrueType font fits its pane again: when four screen pixels a game pixel do not fit,
  it is shown at two or one, still sharp. It ran off the pane's edge, even in a maximized window.
- Texts a pack gives word for word as the English are marked (a half-filled blue ring), listed by the new **English** filter
  and counted apart at the foot of the list: they counted as translated. The mark is a hint only: a name or "OK" is often
  right as it is.
- The check measures an age box text not translated yet in the English, as the game shows it. It measured it by its key,
  which gave false overflows, with advice that contradicted itself, until all four of its texts were translated.
- For Chinese, Japanese and Korean, **Font pack…**, and making a new pack, now say in a dialog what the font needs, pointing to
  "Pixel fonts on a grid". The Workshop reads a pack's fonts and `interface/layout.json` again before its check and a test
  game: a file changed by hand was seen only once the pack was opened again. A file it cannot read is said, never written
  over; saving writes `layout.json` only when the Workshop's own Layout panel changed it.
- In a card text's rows, Tab and Shift+Tab go to the next and the previous row, and past the last or the first on to the
  window's other controls; Tab typed an invisible tab into the card.
- A plural (the money words) opens with the English's forms in its fields, and a choice is compared by its selector: the
  editor said its forms were "left out" once they were translated.
- The search finds a text by its card's or screen's title ("City church by day"); an item's two names are listed as "name"
  and "short name"; a name's hint gives the original's length in letters instead of its bytes.
- The launcher lists a translation pack by its name, when its font has the letters, and stores a pack inside the settings
  file's folder as a path relative to that folder, so the folder can be moved with its packs. The Workshop says when the
  launcher's settings file (beside the program, or in the application data) names another copy of the game than the one the
  Workshop checks against. A new pack's `pack.json` keeps its name in its own letters, and the list's items have
  names a screen reader can say.
- The guide's section on Chinese, Japanese and Korean follows 1.2 (a pixel face at its grid, a layout line, a column moved),
  and says why their card texts start without a decorated capital: these languages have no capitals.
