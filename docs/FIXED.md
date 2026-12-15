# The Fixed rules

New games play with the **Fixed** rules by default: the 1992 game with its gameplay bugs fixed. **Original** keeps the
1992 rules, bugs included. Both fix the bugs that damage saved games or end the program, and plain display glitches.

Choose in the launcher (Advanced tab, "Rules"), in the game (Alt-T, "Rules"), in the settings file (`rules.preset`: `"fixed"`,
`"original"` or `"restored"`), or for one run with `--rules fixed`, `--rules original` or `--rules restored`
([SETTINGS.md](SETTINGS.md#the-rules-preset)). **Restored** is Fixed plus the restorations ([RESTORED.md](RESTORED.md)); every
fix below is in it too. The choice is for new
games only: a saved game keeps the rules it was started with, and a game saved before this version loads as Original. Saved
games stay in the original's format either way, and the 1992 game loads them.

**Fixed is work in progress.** It does not fix everything yet. The register of the original's differences has 295 rows; the gameplay fixes in this list are the 72 of 1.2, and most of the rest are not decided yet. More fixes will come in later versions, one set at a time, each researched, decided and tested. What is planned: [the roadmap](ROADMAP.md) and [the register](faithfulness/ORIGINAL_BUGS.md).

Each fix is a switch of its own, with the original's behaviour kept beside it and tested both ways (the register:
[faithfulness/SWITCHES.md](faithfulness/SWITCHES.md)). Every entry says what the 1992 game does and why that is wrong, then **Now:** what happens now and **To see it:** where to look in play (how you notice it, or that it works behind the scenes, where no screen shows it). It ends with the rules it is in, the version it arrived in (*Since*) and its row in the register, and has before / after pictures where it shows on the screen. Where a player reported the problem, the entry names them and links the issue. What Fixed changes:

## Cards, places and the party

Under **To see it**, each entry says how you notice it in play.

- **A timed event that adds to a value counted the first addition twice.** Some game events run for a while and hold a
  value that cards read later, such as a deadline, a reward or a standing. When a card added to such a value before the
  event existed, the 1992 game made the event with the value and then added the value again, so it began at double what
  the card meant.

  **Now:** the value is added once.

  **To see it:** it works behind the scenes: the values cards count on (a deadline, a reward, a standing) start where the
  card means them to.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-8d31a1](faithfulness/ORIGINAL_BUGS.md).
- **A raised attribute maximum could pass 99 or fall below 0.** A card can set the highest value an attribute can reach.
  In the 1992 game the result was not held to the range of the game's numbers, so a maximum could end above 99 or below 0.
  The one card that sets a maximum, a dwarf in a cliff who takes a member's beauty as his price, leaves the Charisma with a
  maximum of 4 to 7, so in the shipped cards the fault could not show; the range now holds for any value.

  **Now:** the maximum stays between 0 and 99.

  **To see it:** on the character sheet the maximum never shows above 99. The dwarf's price still leaves a small maximum.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-2ffc47](faithfulness/ORIGINAL_BUGS.md).
- **A card that asks which weapon skill a member is best at always got the same skill.** Some cards look up a member's best
  weapon skill, to choose a weapon for him or the skill that gets practice. In the 1992 game the answer was always the last
  of the seven weapon skills, whichever the member was best at.

  **Now:** the card takes the skill the member is best at.

  **To see it:** at a public execution, when the mob hands each member a weapon, it fits his best skill. After the leader
  faces footpads down, his best weapon skill is the one that improves.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-a84745](faithfulness/ORIGINAL_BUGS.md).
- **Cards that add two attributes together counted the first one twice.** Some cards set a chance from the sum of two
  attributes of the best member, such as the climb out of a city dungeon (a third of the best Agility plus Strength). In the
  1992 game the first attribute was counted twice and the second left out, so that chance was twice the Agility alone.

  **Now:** both attributes are added, each once.

  **To see it:** in the city dungeon, hold Shift over the line for climbing out at Basic difficulty and read the chance.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-014a8d](faithfulness/ORIGINAL_BUGS.md),
  [B-82a302](faithfulness/ORIGINAL_BUGS.md).
- **A city's unrest did not count when the game asked if the city was hostile.** A city in unrest is meant to treat a party
  that stands badly with it (-10 or lower) as hostile: its guards and its cards, such as the city gates, ask whether the
  city is hostile. In the 1992 game the unrest part of that test had its two arguments swapped, so it practically never held.

  **Now:** the city's unrest counts.

  **To see it:** in a city in unrest, the guards and the cards treat the party as hostile when the game's own rule says so.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-55afd6](faithfulness/ORIGINAL_BUGS.md).
- **A card that changed a city's bowyer changed its gunsmith instead.** Some cards change the quality of one of a city's
  shops. In the 1992 game the bowyer and the gunsmith were mixed up: a card meant for the bowyer changed the gunsmith, and a
  card meant for the gunsmith changed the bowyer.

  **Now:** each card changes the shop it names.

  **To see it:** after such a card, visit that city's shops.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-42ba6c](faithfulness/ORIGINAL_BUGS.md).
- **A place forgot its earlier remembered values.** A place can remember up to three values that cards read later. In the
  1992 game, when it remembered a new value, it wrote the new value over those it already held, so the earlier ones were
  lost.

  **Now:** the older values move down one place and are kept.

  **To see it:** it works behind the scenes: the cards that read the list see the earlier values too.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-42ba6c](faithfulness/ORIGINAL_BUGS.md).
- **An item given to every member was given twice.** Some cards hand every member of the party an item, as when the party
  breaks its ropes at a public execution. In the 1992 game each member received it twice.

  **Now:** each member gets it once.

  **To see it:** look in the members' packs after such a card.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-d5aab5](faithfulness/ORIGINAL_BUGS.md).
- **A temporary boost for the whole party was never taken back.** Some cards and prayers change an attribute or a skill of
  the whole party for a while; the cavern of fire and hail at the last castle, for one, lowers everybody's Agility for a
  day. In the 1992 game the change stayed after its time ran out.

  **Now:** the change is taken back when its time is over.

  **To see it:** on the character sheets, the attribute or skill goes back to what it was when the time is over.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-024865](faithfulness/ORIGINAL_BUGS.md),
  [B-2c6441](faithfulness/ORIGINAL_BUGS.md), [B-dcf1be](faithfulness/ORIGINAL_BUGS.md).
- **A prayer that taught the leader another saint taught nobody.** Some saints teach the party's leader another saint (St.
  Cosmas and St. Damian each teach the other). In the 1992 game nobody learned the saint, and another member's formulas were
  changed instead.

  **Now:** the leader learns the saint, and no other member is touched.

  **To see it:** after such a prayer, open the leader's list of saints (the Saints button on the character sheet).

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-94efea](faithfulness/ORIGINAL_BUGS.md).
- **St. Cecilia's help with a city's standing, prayed in the open country, went nowhere.** St. Cecilia's prayer helps the
  party's standing with a city. Prayed in the open country, away from any city, the 1992 game did not know which city was
  meant and the help was lost.

  **Now:** it goes to the nearest city.

  **To see it:** after praying to St. Cecilia in the open country, look at the reception in that nearest city.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-537f55](faithfulness/ORIGINAL_BUGS.md).
- **A saint's help with weapon skills did nothing when prayed for the whole party.** Some saints raise weapon skills. Prayed
  for the whole party, the 1992 game gave nothing to anyone.

  **Now:** it works on the weapons the leader has equipped.

  **To see it:** after the prayer, open the leader's character sheet and read the weapon skills.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-09130e](faithfulness/ORIGINAL_BUGS.md).
- **Cards that take items one by one at a chance could cost an item that was not at risk.** Robbers, a flood in the marshes
  or the peat bog may take the party's items, each one at its own chance. In the 1992 game the count started one item past
  the end, so one extra roll was made that could cost the last item, and on an empty pack the count went below zero and the
  next item picked up was lost.

  **Now:** each item rolls for itself, and nothing else is lost.

  **To see it:** look in the packs after such a card.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-e458c5](faithfulness/ORIGINAL_BUGS.md).
- **Cards that ask for the party's best item of a kind judged by one item's kind.** Some cards look for the best item of a
  kind in the party; the wild hunt counts the best mount this way. In the 1992 game they read the kind of one fixed item and
  used it for all the others, so the answer was the best quality of anything carried, or nothing.

  **Now:** each item is judged by its own kind.

  **To see it:** it works behind the scenes: the card names and uses the right item.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-b28ef4](faithfulness/ORIGINAL_BUGS.md).
- **Boosts for the whole party reached members more than once, or not at all.** Some cards and prayers raise a skill or an
  attribute of every member. In the 1992 game the boost was applied once for every member present, so it piled up, or it
  stopped at a member who was already above the boost.

  **Now:** each member gets the boost once.

  **To see it:** after such a card or prayer, compare the character sheets of all members.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-8b2837](faithfulness/ORIGINAL_BUGS.md),
  [B-c14d7c](faithfulness/ORIGINAL_BUGS.md).
- **A battle at a place was set up from a wrongly counted number.** A battle at a place is set up from a seed made of the
  party's seed number and the place. In the 1992 game the party's seed number was counted twice, so the battle was set up
  from another seed than the one meant.

  **Now:** the number is counted once.

  **To see it:** it works behind the scenes: a place's battle brings the enemies the place is meant to have.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-3dcbd1](faithfulness/ORIGINAL_BUGS.md).
- **Paying with fame left the wrong amount of fame.** The game has a routine that charges fame. In the 1992 game it left
  the party with the cost minus its fame, which is often below zero, instead of its fame minus the cost. No card of the game
  calls this routine, so nothing in play changed; it is corrected for completeness.

  **Now:** the party's fame goes down by the cost.

  **To see it:** it does not show in play.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-82a169](faithfulness/ORIGINAL_BUGS.md).
- **What a shop has depended on a leftover number, not on the city.** Whether a shop stocks an item should depend on the
  size of its city. In the 1992 game the test read a number left over from something else.

  **Now:** it depends on the city's size.

  **To see it:** in the shops, a large city has what a large city should.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-700b91](faithfulness/ORIGINAL_BUGS.md).
- **A failed search for formulas at the university shut the wrong line.** At the university the party can ask about saints
  and about formulas. In the 1992 game a failed search for formulas closed the saints line for the week instead.

  **Now:** the formulas line is the one that closes.

  **To see it:** at the university, search for formulas and fail: the line that shuts is the one you tried.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-2fec94](faithfulness/ORIGINAL_BUGS.md).
- **The altar boy named a wrong hour for Mass.** At a church at night, the altar boy can tell the hour of the next Mass.
  Asked between 9:00 and 14:59, the 1992 game named a stray hour.

  **Now:** he names the right hour.

  **To see it:** ask the altar boy about Mass at a church at night, in that time of day.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-d361c3](faithfulness/ORIGINAL_BUGS.md).
- **A clerk's "come back tomorrow" at the town hall or the fortress never came true.** When a clerk at the town hall or the
  fortress tells the party to come back later, the 1992 game never kept the appointment.

  **Now:** the party is welcome there the next day.

  **To see it:** at the town hall or the fortress, on the day after the clerk's answer.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-227a55](faithfulness/ORIGINAL_BUGS.md),
  [B-86c8e5](faithfulness/ORIGINAL_BUGS.md).
- **A City Lord's commission given at the fortress was never paid.** In a city without a town hall, the City Lord's
  commissions are given at the fortress. In the 1992 game the party did the task and reported it done, and was never paid,
  while the town hall pays its own.

  **Now:** the fortress pays when the commission is done, as the town hall does.

  **To see it:** at the fortress, report a commission done and look at the reward.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-169e5e](faithfulness/ORIGINAL_BUGS.md).
- **A village Schulz's robber-knight task was never paid.** A village's Schulz can set the party a task against a robber
  knight. In the 1992 game the party did it and no reward came.

  **Now:** the reward is paid when the task is done. Ask him for information to claim it.

  **To see it:** at the village, after the task, ask the Schulz for information.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-a36b44](faithfulness/ORIGINAL_BUGS.md).
- **Pressing Esc on the load screen left the party empty.** Open the load screen with Alt-L in the middle of a game and
  change your mind: in the 1992 game Esc went on with the party's slots emptied and no events.

  **Now:** the game goes back as it was.

  **To see it:** press Alt-L, then Esc, and look at the party panel: the party is still there.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-14d327](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game): Alt-L, Esc | Now: Alt-L, Esc |
  |---|---|
  | ![After Esc the party panel is empty: the game goes on with no party](screenshots/fixed/load-screen-escape/before.png) | ![After Esc the party is back, as before Alt-L](screenshots/fixed/load-screen-escape/after.png) |
- **Alchemists sold the formulas of only the first seven potions.** An alchemist sells formulas for potions. In the 1992
  game the list never went past the first seven potions, so the stronger potions and the higher grades could not be bought.

  **Now:** the formulas on offer come from the whole range.

  **To see it:** look at an alchemist's list of formulas for sale.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-10641a](faithfulness/ORIGINAL_BUGS.md).
- **A saint's help or a price set in a battle lasted for good.** A saint's help or a price set during a battle is meant to
  run out. In the 1992 game it was dropped from the game's timetable once the battle ended, so nothing ever ended it.

  **Now:** it ends when it should.

  **To see it:** open the character sheet a day after the battle.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-e1b48f](faithfulness/ORIGINAL_BUGS.md).
- **A temporary attribute boost could leave the attribute lower than before.** A boost raises an attribute for a while. In
  the 1992 game, if the boost could not be wholly applied (the attribute near its limit, or a second boost overlapping a
  larger one), it took back more than it had added when it ended, so the attribute fell below where it began.

  **Now:** it gives back exactly what it added.

  **To see it:** on the character sheet, when the boost ends.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-6eb045](faithfulness/ORIGINAL_BUGS.md).
- **Claiming friendship with a Hussite band worked only on one exact roll.** The party can claim friendship with a Hussite
  band, with a chance shown on the line. In the 1992 game it succeeded only when the roll was exactly equal to that chance,
  so it nearly always failed.

  **Now:** it works as often as the chance says.

  **To see it:** in a meeting with a Hussite band. In 1.2 no road meets the band, because its restoration is held out, so
  the fix waits with it.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-7bfead](faithfulness/ORIGINAL_BUGS.md).
- **Throwing a rope in the peat bog asked for the wrong item.** In the peat bog a member sinks, and the party can throw a
  rope to pull him out. In the 1992 game the line was switched on by a polearm, a bow or metal armour, and a rope alone left
  it shown but out of reach.

  **Now:** it asks for a rope.

  **To see it:** in the peat bog with a rope in a pack: the line can be chosen.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-03246c](faithfulness/ORIGINAL_BUGS.md).
- **The party's standing with the Fugger, the Medici and the Hanse was lost when a game was loaded.** The bankers' standing
  (St. Matthew raises it for the Fugger and the Medici) and the Hanse's standing change what the banks and the Hanse's hall
  offer. The 1992 game keeps them nowhere in the saved game, so a load brought back the standing of the game played before,
  or none at all.

  For example, in Lübeck's Marktplatz at the Fugger banking offices, a prayer to St. Matthew raises the chance of a letter of
  credit from 79% to 99% (Basic difficulty, Shift held over the line). Save, quit, start again and load: the chance is 79%
  again.

  **Now:** the three standings are kept in spare room in the save's header. The 1992 game still loads such a save, but clears
  the standings if it saves it again.

  **To see it:** after loading a game, visit a Fugger or Medici bank or the Hanse's hall: they treat the party as before the
  save.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-047d71](faithfulness/ORIGINAL_BUGS.md).

  | After the prayer | Loaded, before (the 1992 game) | Loaded, now |
  |---|---|---|
  | ![The chance shows 99% after the prayer](screenshots/fixed/bank-standings/1-after-the-prayer.png) | ![After the load the chance is 79% again: the standing was lost](screenshots/fixed/bank-standings/2-before-loaded.png) | ![After the load the chance is still 99%](screenshots/fixed/bank-standings/3-now-loaded.png) |
- **The potion thrown at footpads stayed in the pack.** When footpads jump the party in a city street, a member can throw a
  potion to drive them off. The card says the bottle bursts, but in the 1992 game the potion stays in the pack, ready for
  the next ambush.

  **Now:** the potion is used up when it is thrown.

  **To see it:** open the thrower's pack after the fight.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-556a53](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game): the potion still in the thrower's pack | Now: used up |
  |---|---|
  | ![The pack still holds the potion](screenshots/fixed/footpads-potion/before.png) | ![The potion is gone](screenshots/fixed/footpads-potion/after.png) |
- **Climbing a city's walls by night used the wrong chances.** Outside a city's walls the party can climb in two ways: one
  climber throws down a rope (the grapple), or everybody climbs on his own. By day the grapple's chance is the best
  climber's and everybody climbing is as hard as it is for the weakest climber. At night the 1992 game got both wrong: the
  grapple had no chance at all, and everybody climbing always got over, whoever was in the party.

  **Now:** at night it is as by day. The grapple's chance is the best climber's, and everybody climbing is as hard as for
  the weakest climber.

  **To see it:** at a city's walls at night, read the chances the two lines show.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-79145e](faithfulness/ORIGINAL_BUGS.md),
  [B-edab45](faithfulness/ORIGINAL_BUGS.md).

  | | Before (the 1992 game) | Now |
  |---|---|---|
  | The grapple | ![The chance of success is hopeless](screenshots/fixed/night-walls-climbers/grapple-before.png) | ![The chance of success is good](screenshots/fixed/night-walls-climbers/grapple-after.png) |
  | Everybody climbs | ![The chance of success is excellent](screenshots/fixed/night-walls-climbers/everyone-before.png) | ![The chance of success is good](screenshots/fixed/night-walls-climbers/everyone-after.png) |

- **The horses did not count when the party tried to outrun wolves.** When wolves hunt a party that is all on horseback, the
  "outrun them" line should depend on how well the riders ride and how good their horses are. In the 1992 game it counted
  only the weakest rider's Riding skill, and the horses never counted. Players had long said the horses seemed only to help
  you fail. The wild hunt card does count the mount.

  **Now:** the chance is that rider's Riding plus the quality of his own best mount, as at the wild hunt.

  **To see it:** read the chance on the "outrun them" line when wolves attack a mounted party.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-3a767e](faithfulness/ORIGINAL_BUGS.md).
- **The chance to outrun wild boars on horseback was always 1 %.** When wild boars charge, the "outrun them" line should
  depend on the riders and their horses. In the 1992 game it showed 1 % whatever the party rode, the same complaint as with
  the wolves.

  **Now:** the chance follows the wolves' rule: the weakest rider's Riding plus the quality of his own best mount.

  **To see it:** read the chance on the "outrun them" line when wild boars charge.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-cf6e40](faithfulness/ORIGINAL_BUGS.md).
- **Two riddles at the dwarf king's iron door led to the wrong scene, and the door list was uneven.** In a mine, one of
  twelve riddles can hang on the dwarf king's iron door. In the 1992 game, two of them led, after a right answer, to the
  king's first warning instead of his own scene (the red hat and the treasure). The list the game draws the door from also
  held one riddle twice and another never, so the doors were not equally likely. This was also where the 1992 game's
  ladder to nowhere came from: after the wrong scene, a party that provoked or attacked there had the iron door open onto
  a ladder that put it back where it stood, with no way on to the king.

  **Now:** both riddles lead to the king's scene, and the list holds each door once. A mine already built keeps the doors it
  was built with. Under these rules the door no longer opens onto that ladder; the Original rules keep it.

  **To see it:** at the king's door in a mine: answer right and the king's own scene follows.

  *The ladder was reported on the Darklands mailing list by nech_neb ("BUG in mine?!??!", 2001,
  [#2680](https://groups.io/g/darklands/message/2680)), with Carl H Howard tying it to the last door
  ([#2686](https://groups.io/g/darklands/message/2686)); by cjarvis ("Kobold Mines Bug", 2001,
  [#3306](https://groups.io/g/darklands/message/3306)); and by Opher Lubzens ("Mine question.", 2006,
  [#7265](https://groups.io/g/darklands/message/7265)).*

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-7ec55a](faithfulness/ORIGINAL_BUGS.md),
  [B-dbfb68](faithfulness/ORIGINAL_BUGS.md).
- **A donation at the city church gave the Divine Favor to the wrong members.** Donating a tenth at a city church restores
  the party's Divine Favor. In the 1992 game it went first to a phantom member that does not exist (the best Religion value
  was taken for a member's number), then to members 1, 2 and 3 in turn, and never to the last member.

  **Now:** it goes first to the member with the best Religion, then to the others in turn, every member in reach while the
  gift lasts.

  **To see it:** look at the members' Divine Favor after a donation.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-f30456](faithfulness/ORIGINAL_BUGS.md),
  [B-8bb92c](faithfulness/ORIGINAL_BUGS.md).
- **Quests answered for facts that belong to a place.** The game remembers facts about places, such as a city's leaning, and
  it also keeps quests. In the 1992 game a question about a place's facts also found quests, so a quest could answer for a
  fact that was not its own. The dragon's blight read the nearest city's number, the statues at a mine's iron door never
  cursed in a mine of the third sort (the game draws one of three sorts when a mine quest starts), and a robber knight's
  raids began at a city's number.

  **Now:** questions about facts skip quests. Clearing a quest and its expiry still remove the quest with its facts. Four
  things change:
  - the dragon's blight starts gentle, as designed, and no longer reads the nearest city's number;
  - the dragon's reward goes to the right city;
  - the statues at the iron door of a mine of the third sort now curse a wrong choice, as designed, where before they never
    did;
  - a robber knight's raids count from 0, and a castle errand no longer counts as raids.
  A game in progress switches to the real facts at once. A reward city already pushed off by the old reading stays wrong.

  **To see it:** in play, in the four cases above.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-d8f504](faithfulness/ORIGINAL_BUGS.md).

## Potions and saints

Under **To see it**, each entry says how you notice it in play.

Potions and saints give help that the game's own texts (the manual, the saints' descriptions, the clue book) say lasts about
a day. In the 1992 game much of it lasts for good instead. The first entries below are about
help that now wears off after about a day, and a new dose or prayer of the same kind replaces the one running instead of
adding to it. The later entries show on the character sheet: what a prayer or a potion gives and takes away. A potion or
charm already running in a game saved before 1.2 stays as it was. What each saint gives now, the gifts the descriptions do
not mention included, is in [SAINTS.md](SAINTS.md).

- **Deadly Blade, Strongedge and Great Power wear off after a day and help only their own weapons.** Drink one of these
  before a fight and in the 1992 game you keep the bonus for good: a month later your weapons are still stronger, and every
  further bottle adds to the last. After a few doses the bonus can even wrap round and shrink: a fourth Deadly Blade can
  leave only +1. The game's own texts give these potions about a day.

  The manual also says which weapons each potion is made for, and the 1992 game ignores that: Deadly Blade is for every
  weapon but impact weapons and flails, Strongedge for edged weapons and polearms, Great Power for impact weapons, flails and
  handguns. Great Power was wrong in a further way. The manual has it raise the weapon's quality by a set amount, up to 99;
  the game pushed its points into the weapon's damage and penetration in odd amounts, so a weapon could come out worse than
  before. A player asked why their bows did only 3 to 5 damage after Great Power.

  **Now:**
  - each potion lasts about a day, and then the bonus is taken back exactly;
  - a new bottle replaces the one running, so a second Deadly Blade gives one Deadly Blade with a fresh day;
  - each helps only the weapons the manual names; with another weapon it does nothing;
  - Great Power raises the weapon's quality by 14, 22 or 30 points, by the potion's quality, up to 99, and touches nothing
    else.

  **To see it:** no screen shows the bonus itself; you see it in the harm done. Drink Deadly Blade and fight with a sword,
  then stay in camp for a day and fight again: the extra harm is gone. Drink Great Power and fight with a mace: the blows
  are stronger; with a bow nothing changes.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-11a75a](faithfulness/ORIGINAL_BUGS.md) (Deadly Blade,
  Strongedge), [B-555b7a](faithfulness/ORIGINAL_BUGS.md) (Great Power), [B-2f5bf6](faithfulness/ORIGINAL_BUGS.md) (the
  weapons each potion helps).
- **Hardarmor and Firewall wear off after a day, and Firewall guards against flame only.** Drink Hardarmor or Firewall in
  the 1992 game and the armour stays for good. Firewall also gave armour against every blow, not only against fire. The
  game's texts say they last about a day, and the clue book says Firewall is protection against flame, such as Arabian
  Fire or a dragon's breath.

  **Now:** each lasts about a day; Firewall guards against flame only.

  **To see it:** none of this shows on a screen. You notice it in fights, by the harm taken: Firewall no longer softens ordinary
  blows, and after about a day both are gone.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-d0b264](faithfulness/ORIGINAL_BUGS.md).
- **Strongedge and Great Power no longer blunt a sharp weapon.** In the 1992 game a blow's penetration (how well it gets
  through armour) is the weapon's plus the potion's, kept in a number that goes only up to 15 and then starts again from
  0. On a weapon that already pierces well the potion makes it pierce almost nothing, so the blow does far less harm than
  without the potion ("after Great Power my bows only do 3-5 damage"). The potions' texts say they make a weapon better.

  **Now:** the potion's penetration adds to the weapon's, with no limit of 15.

  **To see it:** nothing shows on a screen. You notice it in fights, by the harm a strong weapon does after the potion.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-0d81e6](faithfulness/ORIGINAL_BUGS.md).
- **St. Polycarp gives fire protection for a day, and no lasting armour charm.** In the 1992 game a prayer to St. Polycarp
  gives the whole party fire protection 90 and, besides it, a large armour bonus against every blow (+48). Neither ever
  wears off. His description is about protection from fire.

  **Now:** the whole party gets fire protection 90 for about a day, and no armour charm.

  **To see it:** nothing shows on a screen. You notice it when the party meets flame (a dragon's breath, Arabian Fire)
  and, a day later, when the protection is gone.

  Since 1.3 a hit also no longer counts fire protection as armour, so a party that got the lasting armour under the
  Original rules, or in a game saved before, loses it when it plays on with the Fixed rules (it keeps the fire protection).

  The clue book says of such protection: "This increases armor quality against flame weapons only."

  *Rules:* Fixed, Restored. *Since:* 1.2.0 (the armour of a party carried over: 1.3.0). *Register:*
  [B-44772a](faithfulness/ORIGINAL_BUGS.md), [B-2e264a](faithfulness/ORIGINAL_BUGS.md).
  *Reported on the Darklands mailing list by diogopdias ("Has anyone experienced this bug before?", 2007, [#8396](https://groups.io/g/darklands/message/8396)),
  with Matt Wirkkala ([#8415](https://groups.io/g/darklands/message/8415)) and thsimons ([#9099](https://groups.io/g/darklands/message/9099), 2010) in the same thread.*
- **St. Charity gives fire protection for a day, not a lasting armour charm.** In the 1992 game the one prayed for gets an
  armour bonus against every blow that never wears off, where her description speaks of resistance to fire.

  **Now:** fire protection 90 for the one prayed for and 50 for the others, for about a day.

  **To see it:** nothing shows on a screen. You notice it when the party meets flame, and a day later when the protection
  is gone.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-315695](faithfulness/ORIGINAL_BUGS.md).
- **St. Erasmus gives fire protection for a day, not a lasting armour charm.** In the 1992 game a prayer to St. Erasmus gives
  an armour bonus against every blow that never wears off, where his description speaks of resistance to fire.

  **Now:** fire protection 50 for the whole party, for about a day.

  **To see it:** nothing shows on a screen. You notice it when the party meets flame, and a day later when the protection
  is gone.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-f32e0e](faithfulness/ORIGINAL_BUGS.md).
- **St. Pantaleon protects from fire and from animals for a day, not with a lasting armour charm.** In the 1992 game the
  prayer gives an armour bonus against every blow that never wears off, and none of what his description says.

  **Now:** fire protection 30 for the whole party and +1 armour against wolves, boars, bears and spiders, for about a day.

  **To see it:** nothing shows on a screen. You notice it as less harm from those animals in a fight, and a day later when
  it is gone.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-ce6144](faithfulness/ORIGINAL_BUGS.md).
- **St. Patrick gives armour against missiles for a day, not against every blow for good.** In the 1992 game his prayer adds
  armour against every blow, and it never wears off.

  **Now:** +2 armour against missiles for the one prayed for, for about a day.

  **To see it:** nothing shows on a screen. You notice it as less harm from missile attacks in a fight, and a day later when it
  is gone.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-a19878](faithfulness/ORIGINAL_BUGS.md).
- **St. Dunstan improves the party's metal armour for a day, not every blow for good.** In the 1992 game his prayer adds
  armour against every blow, and it never wears off. His description is about metal armour.

  **Now:** the party's metal armour (scale, chainmail, brigandine, plate) is 20 points better for about a day; enemies are
  not affected.

  **To see it:** nothing shows on a screen. You notice it as less harm taken in a fight by a member in metal armour, and a
  day later when it is gone.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-243faa](faithfulness/ORIGINAL_BUGS.md).
- **St. Michael improves the party's weapons and armour in a fight.** His description says he makes the party's weapons and
  armour better, and in the 1992 game the prayer does not do that.

  **Now:** besides his other gifts, every member's weapons and armour are 20 points better in a fight for about a day (up to
  99).

  **To see it:** nothing shows on a screen. You notice it in the harm done and taken in a fight after the prayer, and a day
  later when it is gone.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-723764](faithfulness/ORIGINAL_BUGS.md).
- **Healing does not undo a boost.** In the 1992 game healing (Essence of Grace, a saint) pulls an attribute that a boost has
  lifted above its maximum back down, and when the boost wears off it costs the attribute again. Drink Ironarm to lift
  Strength, then Essence of Grace, and the Strength falls back. The clue book says healing restores what is lost, nothing
  more.

  **Now:** healing restores only what is lost and never goes past the maximum, so a boost stays until it wears off.

  **To see it:** drink Ironarm, then Essence of Grace: the Strength stays where Ironarm put it (the party panel's middle
  number).

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-308359](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game; 4x): Strength 51 | Now (4x): Strength 55 |
  |---|---|
  | ![Ironarm lifts Strength to 55; Essence of Grace brings it down to 51](screenshots/fixed/healing-keeps-boosts/before.png) | ![After Essence of Grace the Strength is still 55](screenshots/fixed/healing-keeps-boosts/after.png) |
- **St. Dismas helps the whole party, not only the one prayed for.** In the 1992 game only the member prayed for gets
  something. His description says the whole party gains: the party's Agility, Woodwise and Stealth rise, and the one prayed
  for also gets Charisma and Speak Common.

  **Now:** every member's Agility, Woodwise and Stealth rise, and the one prayed for also gets Charisma and Speak Common.

  **To see it:** open another member's sheet after the prayer.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-5eb6aa](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game): another member's sheet after the prayer | Now: that member's Agility and Woodwise risen |
  |---|---|
  | ![The other member's Agility 24 and Woodwise 3 unchanged](screenshots/fixed/saint-dismas/before.png) | ![The other member's Agility 41 and Woodwise 18](screenshots/fixed/saint-dismas/after.png) |
- **St. Christopher speeds the party's travel and heals a little.** In the 1992 game a prayer to him neither makes the party
  travel faster nor heals anyone, although his description says it does.

  **Now:** he heals a little Strength (a fifth of what is lost) and Endurance (three tenths), and for a week the party
  travels overland half again as fast (a step takes two thirds of its time; encounters come per step as before).

  **To see it:** on the sheet after the prayer, and on the clock while travelling.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-623452](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game): Strength 2 of 17 | Now: Strength 5 of 17 |
  |---|---|
  | ![Strength stays at 2](screenshots/fixed/saint-christopher/before.png) | ![Strength healed to 5](screenshots/fixed/saint-christopher/after.png) |
- **St. Anthony heals Strength and Endurance, and takes nothing back.** In the 1992 game his prayer lifts Strength and
  Endurance above their maximum for a day and takes the lift back afterwards, so a member can end lower than before. His
  description says he heals these two.

  **Now:** they are healed by the same amounts, up to the maximum, and nothing is taken back.

  **To see it:** on the sheet after the prayer.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-747355](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game): Endurance 18 of 14, Strength 26 of 17 | Now: 14 of 14, 17 of 17 |
  |---|---|
  | ![Endurance and Strength above their maximum](screenshots/fixed/saint-anthony/before.png) | ![Endurance and Strength at their maximum](screenshots/fixed/saint-anthony/after.png) |
- **St. Thomas Aquinas raises Religion and the party's standing in monastery and university cities.** His description
  promises a large increase in Religion, and the 1992 game gives none.

  **Now:** his other gifts stay and Religion rises by 20 to 39 for about a day. Where the city has a monastery or a
  university, the party's standing there rises too, as his description says.

  **To see it:** Religion on the sheet after the prayer.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-78a26c](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game): Religion 60 | Now: Religion 95 |
  |---|---|
  | ![Religion stays at 60](screenshots/fixed/saint-aquinas/before.png) | ![Religion 95 after the prayer](screenshots/fixed/saint-aquinas/after.png) |
- **Hardarmor adds armour quality as well as thickness.** In the 1992 game Hardarmor makes the armour thicker only (1, 2 or
  3 levels, 5 for a stronger potion) and does not improve its quality, though the manual and the clue book promise both.

  **Now:** it follows the clue book's table, on the armour the member wears. Potion quality 25 makes it one level thicker
  and 19 points better, 35 two levels and 22 points, 45 two levels and 31 points, for about a day (a still stronger potion
  takes the last row). A new potion replaces the one running, and a dose from a game saved earlier (the old thickness) is
  taken back first, so they never add up.

  **To see it:** nothing shows on the sheet. You notice it in fights, by the harm taken.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-87887e](faithfulness/ORIGINAL_BUGS.md).
- **St. Nicholas gives what his description says.** In the 1992 game a prayer to him gives Flail weapons and Endurance, which
  his description does not mention, and not Agility or the large increase to Riding that it does.

  **Now:** Agility +8 to 15, Charisma +6 to 11 and Riding +40 to 79; Flail weapons and Endurance are gone. His standing +10
  to 19 now rises only in Nancy, his place (or in the open country when Nancy is the nearest city), not in every town.

  **To see it:** on the sheet after the prayer.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-a1a2bc](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game): Endurance 55 of 50, Flail 82, Riding 8 | Now: Agility 22, Riding 73, Flail 60, Endurance 50 |
  |---|---|
  | ![Endurance above its maximum, Flail raised, Riding unchanged](screenshots/fixed/saint-nicholas/before.png) | ![Agility and Riding raised, Flail and Endurance unchanged](screenshots/fixed/saint-nicholas/after.png) |
- **St. Theodore Tiro gives what his description says.** In the 1992 game his prayer raises the skill of the weapon in hand
  and Flail again (a flail wielder gets both), and gives Endurance and no Riding. His description names all the weapon
  skills, Riding and Charisma.

  **Now:** all seven weapon skills +15 to 29, Riding +25 to 49 and Charisma +6 to 11; the weapon-in-hand boost, the second
  Flail and Endurance are gone.

  **To see it:** on the sheet after the prayer.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-bf6543](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game): Flail 78, Endurance 54 of 50, Riding 8 | Now: all seven weapon skills risen, Riding 49 |
  |---|---|
  | ![Flail raised, Endurance above its maximum, Riding unchanged](screenshots/fixed/saint-theodore-tiro/before.png) | ![All seven weapon skills risen, Riding 49](screenshots/fixed/saint-theodore-tiro/after.png) |
- **St. Eustace helps more weapons and speeds travel through woods.** In the 1992 game his prayer raises only Edged, Thrown
  and Bow weapons, and by just 6 to 11, and does not speed travel through woods, as his description says it does.

  **Now:** Edged, Polearms, Thrown, Bow and Mechanical Missile weapons rise by 15 to 29 (Riding and Woodwise as before), and
  for a week a step through woods takes two thirds of its time (as St. Christopher's week does on any ground; the two do not
  add up).

  **To see it:** on the sheet after the prayer, and on the clock in the woods.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-e8ecd2](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game): Edged 71, Thrown 67, Bow 67 | Now: Edged 80, Polearms 76, Thrown 76, Bow 85, Mechanical Missile 87 |
  |---|---|
  | ![Edged 71, Thrown 67, Bow 67](screenshots/fixed/saint-eustace/before.png) | ![Edged, Polearms, Thrown, Bow and Mechanical Missile raised](screenshots/fixed/saint-eustace/after.png) |
- **St. Edward takes a true quarter of the purse, and only when a Virtue was raised.** St. Edward asks a quarter of the
  party's purse for his help. The 1992 game works it out in a way that breaks above about 273 florins: with 300 florins the
  price was 6 florins and a few groschen, not 75. It also took the price when nobody's Virtue was raised.

  **Now:** the price is a true quarter of the whole purse, and only when at least one member's Virtue was raised.

  **To see it:** look at the purse before and after the prayer.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-fe1d2c](faithfulness/ORIGINAL_BUGS.md).
- **St. Edward heals Endurance, and takes nothing back.** In the 1992 game his prayer lifts Endurance above its maximum for a
  day and takes the lift back afterwards, where his description says he heals a small amount.

  **Now:** as with St. Anthony, the same 4 to 7 points heal Endurance up to the maximum, and nothing is taken back.

  **To see it:** on the sheet after the prayer.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-32871d](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game): Endurance 56 of 50 | Now: Endurance 50 of 50 |
  |---|---|
  | ![Endurance above its maximum](screenshots/fixed/saint-edward/before.png) | ![Endurance at its maximum](screenshots/fixed/saint-edward/after.png) |

## Camp

Under **To see it**, each entry says how you notice it in play.

- **A failed brew can bar the inn: the risk worked backwards.** When a brew fails outside the wilderness, the inn can be
  barred to the party: a smell closes it for 30 days, an explosion for 120. In the 1992 game the formula's risk counted the
  wrong way round. A formula marked low risk, the safest kind, blew the inn up in three of every four of its mishaps, while a
  high-risk one did so in one of every two. The manual describes the risk the other way: after a low-risk formula fails,
  nothing worse happens.

  **Now:**
  - a low-risk formula that fails never makes a mishap; the ingredients are lost and nothing worse happens;
  - a moderate one makes a mishap half the time, and one mishap in three is an explosion;
  - a high-risk one makes a mishap half the time, and three mishaps in four are explosions.

  **To see it:** watch the inn's message after a failed brew: with a low-risk formula the inn is never barred.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-ace31b](faithfulness/ORIGINAL_BUGS.md).
- **Stopping a brew gives back only the ingredients.** When a party member stops a brew that is still going, the ingredients
  go back into the pack. In the 1992 game the pack also received empty stacks for the formula's unused ingredient places:
  a formula has five places for ingredients, and one with fewer ingredients still handed back a stack of nothing for each
  place it did not use.

  **Now:** only the real ingredients come back.

  **To see it:** stop a brew at camp and look at the alchemist's pack: only the ingredients are in it.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-9d2829](faithfulness/ORIGINAL_BUGS.md),
  [B-9d82a1](faithfulness/ORIGINAL_BUGS.md).
- **Stopping a brew finds all of a member's brews.** A party member can have more than one brew going. When you stop the
  brewing, the 1992 game could miss some of the member's brews, and the missed ones went on brewing although you had
  called them off.

  **Now:** every brew of the member is found and stopped.

  **To see it:** at camp, stop a member's brewing and let the days pass: no brew of the member goes on.

  *Rules:* Fixed, Restored. *Since:* 1.2.0.
  *Register:* [B-9d2829](faithfulness/ORIGINAL_BUGS.md), [B-9d82a1](faithfulness/ORIGINAL_BUGS.md).
- **The list of teachers at an inn shows the town's own teachers.** At an inn the party can ask for a teacher. In the 1992
  game the list counted the teachers of other towns as well, so some of the town's own teachers were left out, and a row
  could show a teacher of another town.

  **Now:** the list shows every teacher of the town, and each row shows the teacher it names.

  **To see it:** at an inn, open the list of teachers: every teacher of the town is listed, and each row gives its own teacher.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:*
  [B-459e15](faithfulness/ORIGINAL_BUGS.md).
- **Leaving a stay through an empty party row ends the stay properly.** At an inn or in camp the stay can be left by
  clicking a row of the party list that has nobody in it. In the 1992 game that way out skipped the tidying-up the other
  ways do: Save and Load stayed switched off until you opened another screen such as a character sheet, the music stayed
  off, and brews that were not finished went on.

  **Now:** it ends the stay like the other ways out.

  **To see it:** leave a stay by clicking an empty row, then open the Game menu: Save and Load can be chosen.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:*
  [B-2a4a58](faithfulness/ORIGINAL_BUGS.md).
- **A guild teacher cannot teach past his own ability.** The guild's text says that the teacher's ability is the limit and
  that a pupil cannot progress beyond it. In the 1992 game that was not so: a pupil kept gaining, up to 99, from a teacher
  of lower ability, and paid the fee all the same. Teachers of universities, monasteries and alchemists have no such
  limit, because their texts promise none.

  **Now:** with a guild's teacher, a pupil whose skill has reached the teacher's ability gains nothing that day; the fee is
  paid as before. The guild masters now tell the ability before the party pays (next entry).

  A Fixed game marks the guild teachers in a part of the teacher's record that the 1992 game never reads, so such a saved
  game still loads there, without the limit. A teacher hired before 1.2, or in Original, has no mark and no limit.

  **To see it:** train with a guild's teacher until your skill reaches his ability: it stops rising.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:*
  [B-c0e7af](faithfulness/ORIGINAL_BUGS.md).
- **The guild masters tell which skill their teacher teaches, how well and for what fee.** Ask a guild's masters about special
  training and, in the 1992 game, they only say that some members might be willing to teach certain skills. They do not say
  which skill, how good the teacher is, or what he charges, although the game has texts for exactly that: the masters can
  teach a skill for a fee a day, and the teacher's ability is the limit of what a pupil can reach. Those texts were never shown.

  **Now:** after the masters' first reply, the leader returns and names each teacher: the skill, the ability and the fee the
  camp will charge.

  **To see it:** in the masters' audience, ask about training.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:*
  [B-fea303](faithfulness/ORIGINAL_BUGS.md), [B-c0e7af](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game): the masters' reply, nothing more | Now: the leader returns and names the first teacher | ... and the second |
  |---|---|---|
  | ![The masters' reply names no skill, no ability and no fee](screenshots/fixed/guild-audience/before.png) | ![The leader names a weapon skill, the fee and the ability](screenshots/fixed/guild-audience/after-1.png) | ![The leader names a second weapon skill, the fee and the ability](screenshots/fixed/guild-audience/after-2.png) |
- **The fee a teacher's text names is the fee the camp charges.** Several teachers announce their price in their own text:
  the guilds' journeymen (the blacksmiths', swordsmiths', armorers', bowyers' and artificers'), the monastery's tutors and
  the guard's training (which the game never offers). In the 1992 game that price was made up on the spot: 80 to 150
  pfennigs, or for the armorers and swordsmiths anything from 0 to 119 (so a lesson could be announced as free), or, for the
  monastery, by the size of the city and the party's purse. Then the camp charged 50 pfennigs for the lesson (25 for the
  monastery's Latin and Reading and Writing), whatever the text had said.

  **Now:** the text names what the camp will charge. For the monastery and the guard, where several lessons are offered, it
  names the dearest of them. Nobody pays more than the text told, and no lesson costs more than before.

  **To see it:** read the price in the guild's, the monastery's or the guard's text, then look at the price in the camp's line.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:*
  [B-8830f5](faithfulness/ORIGINAL_BUGS.md),
  [B-c4f5af](faithfulness/ORIGINAL_BUGS.md),
  [B-5781dc](faithfulness/ORIGINAL_BUGS.md),
  [B-fbb629](faithfulness/ORIGINAL_BUGS.md),
  [B-58755c](faithfulness/ORIGINAL_BUGS.md),
  [B-2f5af4](faithfulness/ORIGINAL_BUGS.md),
  [B-bad57a](faithfulness/ORIGINAL_BUGS.md),
  [B-68a3c2](faithfulness/ORIGINAL_BUGS.md).
- **The monastery's three tutors each name their own fee.** Ask the monks about tutors and, in the 1992 game, one text names
  one price for all three (Religion, Latin, and Reading and Writing). Their fees differ: the camp charges 50 pfennigs for
  Religion and 25 for each of the other two. The text now names the dearest fee (see the entry above), and once it has been
  read to the end, a short page of its own follows. It names each tutor on a line of its own, with the fee in the game's
  own money words: Religion 4 groschen and 2 pfennigs a day, Latin 2 groschen and 1 pfennig a day, Reading and Writing
  2 groschen and 1 pfennig a day.

  **Now:** the page reads the skills and the fees from the tutors just hired, so a mod's fees show right. A language pack
  translates the heading, the lines, the skill names and the money words.

  **To see it:** in the monastery, ask about tutors and read on past the text.

  *Rules:* Fixed, Restored. *Since:* 1.2.0.
  *Register:* [B-bad57a](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game): the text names one price | Now: the text, read whole, names the dearest | Then: a page names each tutor's own fee |
  |---|---|---|
  | ![The monks' text names one price for three tutors](screenshots/fixed/monastery-tutors/before-page.png) | ![The same text names the dearest fee](screenshots/fixed/monastery-tutors/after-text8.png) | ![The page that follows names the three fees](screenshots/fixed/monastery-tutors/after-page-lines.png) |

## Battles

Under **To see it**, each entry says how you notice it in play.

- **The relics of the Templars' monastery and of the mines are as good as the relics themselves.** In the 1992 game
  the three relics locked in the chests of the Templars' fortress monastery, and the relic in the deepest part of a
  mine of dwarfs, kobolds or vulcans, always come out at quality 35, whatever relic it is. They are not even of their
  own kind of thing: St. George's Greatsword or the Spear of Longinus is stored as no weapon at all. The game's own
  list of items gives each relic its quality (99 for the holy objects, 50 to 85 for the relic weapons) and the weapons
  their weapon types, and a relic the party is given elsewhere has them. The manual calls such relics "still useful as
  high quality weapons", and the design papers give each relic "a unique quality value".

  **Now:** a relic found there has its own quality and type, so the relic weapons fight as the weapons they are. The
  battlefields are otherwise built exactly as before.

  Also, in every rule set: a relic weapon of the old kind (one already in a saved game) used to stop this program when
  it was readied in a fight; it now fights as in the 1992 game, with whatever values that game read for it.

  **To see it:** open the chests of the Templars' monastery, or reach the deepest part of a dwarfs', kobolds' or vulcans'
  mine, and look at the relic's quality on the character sheet; ready a relic weapon in a fight.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-ab0e37](faithfulness/ORIGINAL_BUGS.md),
  [B-f20e47](faithfulness/ORIGINAL_BUGS.md).
  *Reported on the Darklands mailing list by Chris Fincham ("evil fortress", 2000,
  [#1737](https://groups.io/g/darklands/message/1737)) and bemaddog ("Relic weirdness", 2005,
  [#6456](https://groups.io/g/darklands/message/6456)).*

- **A castle corridor's wall decoration is on the corridor.** When the 1992 game builds a castle, it means to hang one
  decoration on a wall of each corridor. It counts the place from the corridor's far end, so it almost always lands
  past the corridor: on the wall of the next room or passage, or nowhere.

  **Now:** the place is counted from the corridor's start, so the decoration hangs in the corridor. The castle is
  otherwise built exactly as before.

  **To see it:** the walls of a castle's corridors in a battle there.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-c90740](faithfulness/ORIGINAL_BUGS.md).

- **Heavy blows in quick succession no longer heal.** The 1992 game counts the harm waiting to be dealt to a fighter in a
  number that goes only up to 127. When several heavy blows (or a trap) land before it is dealt, the count goes past 127,
  turns negative, and the fighter gains Endurance and Strength instead of losing them.

  **Now:** the count stops at 127, so the blows always harm.

  **To see it:** rarely visible: a fighter struck by several strong blows at once is no longer left stronger.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-08f8dd](faithfulness/ORIGINAL_BUGS.md).

- **A party moving in group mode lines up facing where it went.** When the party moves together to a far point, it lines
  up there facing the way the leader walked in. In the 1992 game, when the leader's way was only a step long (or none),
  the game read the facing from outside that way, from another fighter's old way, so the party could line up facing a
  stray way, or not move at all when that line-up did not fit.

  **Now:** with so short a way the party faces toward the point, as it does for a short group move.

  **To see it:** rare: a group move to a point the leader reaches in one step now lines the party up facing the point.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-71b924](faithfulness/ORIGINAL_BUGS.md).

- **A lock is picked with the best lock picks the picker carries.** In a fight, picking a lock uses the picker's Artifice and
  the quality of his lock picks. In the 1992 game it took the first set in his pack, so a better set bought or found later
  was never used while the old one was still carried.

  **Now:** he picks with the best set he carries.

  **To see it:** carry a poor and a good set of lock picks: the good one counts.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-9bc071](faithfulness/ORIGINAL_BUGS.md).

- **A fallen leader no longer goes down the stairs by himself.** When the party's leader falls unconscious he stays leader,
  and the Use Stairs order stays as it was when he fell. In the 1992 game, pressing U then sent his body alone through the
  stairs he lay on, to another floor, away from the party.

  **Now:** while the leader is down, U does nothing; choose another leader to take the stairs.

  **To see it:** rare: a leader knocked out on stairs stays there when U is pressed.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-69078f](faithfulness/ORIGINAL_BUGS.md).

- **A member rejoining the party no longer makes its foes vanish.** When the party is split across floors and the member
  alone on another floor takes the stairs back to the others, the 1992 game handled his arrival as the whole party leaving
  a floor: every enemy in the battle counted as left behind, also those the party was fighting where he arrived. They
  vanished, or froze and came back later at the stairs, and the fight ended.

  **Now:** only the enemies away from the party's floor count as left behind; the foes the party is fighting stay where they
  are and the fight goes on.

  **To see it:** rare: send one member down the stairs during a fight, then bring him back up while the others still fight.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-4595d9](faithfulness/ORIGINAL_BUGS.md).

- **Doors no longer open by themselves in a fight.** The 1992 game keeps only the floor on screen in its memory, and it
  opened a closed door of that floor whenever an enemy stood in its doorway, without asking on which floor the enemy
  was. An enemy on another floor, at the same place there, made the door on screen swing open with nobody in it, and it
  stayed open.

  **Now:** only an enemy on the floor shown opens its doors.

  **To see it:** rare: with the party split across floors, or in the moments after the party has gone down the stairs.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-9116a9](faithfulness/ORIGINAL_BUGS.md).

- **Dissolve Lock needs the Eater-Water.** The Dissolve Lock order opens a lock with the alchemical Eater-Water. In the
  1992 game, if the Eater-Water was given away or dropped on the character sheet while the order waited, the lock opened
  all the same, and the stack that then lay in that place in the pack was used up instead. Since 0.9.5 no other stack is
  used up, so the lock opened for free.

  **Now:** a member who has no Eater-Water left when he reaches the lock does nothing: the order ends and the lock stays
  shut.

  **To see it:** give a member's last Eater-Water away while his Dissolve Lock order waits: the lock stays shut.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-12142a](faithfulness/ORIGINAL_BUGS.md).

- **Dissolve Lock works on the member's own lock.** When members move one by one, a member can be ordered to dissolve the
  lock of the door or chest he stands at. In the 1992 game, whether he then dissolved a door or opened a chest followed
  where the party's leader stood, not where he stood: with the leader at another locked chest or door, the member opened
  some other chest or door instead, and his own lock stayed shut while his Eater-Water was used up.

  **Now:** the member's own place decides: the door of the doorway he stands in, otherwise his chest.

  **To see it:** rare: with the leader at a locked chest, order another member to dissolve a locked door's lock.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-b2de46](faithfulness/ORIGINAL_BUGS.md).

- **No more "rapid fire" with Flee.** Reported on the Darklands list by tiny2884 (Trevor Young, "missile weapons rapidfire
  bug", 2011, [#9306](https://groups.io/g/darklands/message/9306)), confirmed by tristan_list
  ([#9310](https://groups.io/g/darklands/message/9310)). Order a shooter to fire, pause as he takes aim, then press F (or W)
  without choosing a place and resume: in the 1992 game he took out his hand weapon but kept his order to shoot, and fired
  at the speed of that weapon, far faster than an aimed shot, until his ammunition ran out. Then he stood idle, even when
  attacked.

  **Now:** Walk or Flee changes nothing until you choose where to go; the shooter goes on aiming as before.

  **To see it:** try the steps above: the shots keep their usual pace.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-dd294a](faithfulness/ORIGINAL_BUGS.md).

- **A member on another floor no longer wakes hidden enemies.** Some enemies wait hidden on a floor until someone sees
  their spot or comes near it. The 1992 game looked at every member's place for this, without asking on which floor he
  was: a member alone on another floor, standing where such enemies would see him on the party's floor, woke them. They
  appeared on the party's floor, facing a place where nobody stood, and came for the party.

  **Now:** only members on the party's floor find its hidden enemies.

  **To see it:** rare: with one member alone on another floor.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-7ac4d6](faithfulness/ORIGINAL_BUGS.md).

- **Group and Single file come back after a member has left by the way out.** Group and Single file are greyed while the
  party is split over two floors. The 1992 game kept a member who had gone out by the battle's way out as standing on a
  floor of his own, so once one had left, the others were never all on one floor again and the two orders stayed greyed
  to the end of the battle.

  **Now:** a member who has gone out is left out of the test: Group and Single file come back for those still fighting.

  **To see it:** in a battle with a way out, send one member out and keep fighting with the others.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-d94fc5](faithfulness/ORIGINAL_BUGS.md).

- **A fighter who finds a new way takes it from its first step.** Members and enemies walking in a battle plan their way
  again every few moments. In the 1992 game a fighter who did so first took the step he had planned on his old way, then
  went on along the new way from its second step: a stray step, sometimes away from where he was going.

  **Now:** he starts the new way at its first step.

  **To see it:** rarely visible: fighters going around others or furniture take fewer odd steps.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-43d98d](faithfulness/ORIGINAL_BUGS.md).

- **An enemy caster throws his spells only at those he sees.** Witches and other casters choose whom to throw a spell
  at among the members they can see. In the 1992 game the caster drew the line to each member, from the second on, from
  the member counted before instead of from himself, so a member hidden behind a wall could be chosen as if in sight.

  **Now:** every line starts at the caster.

  **To see it:** in a fight against casters, a member out of their sight behind a wall is not the one aimed at.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-a2387d](faithfulness/ORIGINAL_BUGS.md).

- **A door the party opened or shut stays so while the enemies plan their way.** In a battle the enemies plan their way
  through the level's doors. In the 1992 game an enemy whose way was blocked at once put every door back as it stood when
  an earlier enemy planned, so a door the party had opened or shut since then flipped back by itself: a door shut against
  the enemies could open again.

  **Now:** that plan leaves the doors as they are.

  **To see it:** shut a door between the party and the enemies in a castle or a mine: it stays shut until someone opens it.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-e1ca2c](faithfulness/ORIGINAL_BUGS.md).

- **Throwing the last javelin trains Thrown Weapons, not Edged Weapons.** After a battle a member can get better at the
  skills he used. In the 1992 game a member who threw his last javelin or axe has no missile weapon left when the battle
  ends, and the game then trains Edged Weapons instead of Thrown Weapons, even for a member who fights with a flail or a
  spear.

  **Now:** he trains the skill of the weapon he threw. In a battle saved and resumed after the throw, the throws before
  the save train nothing: the save keeps the original's battle records, which have no place for the weapon thrown.

  **To see it:** the skill messages after a battle in which a member threw his only javelin or axe.

  *Rules:* Fixed, Restored. *Since:* 1.3.0. *Register:* [B-f19453](faithfulness/ORIGINAL_BUGS.md).
  *Reported on the Darklands mailing list by Sami R ("another 'feature' (weapons training)", 2001, [#2589](https://groups.io/g/darklands/message/2589)), in the
  thread merle began ([#2587](https://groups.io/g/darklands/message/2587)).*

- **An empty enemy group no longer drops the groups after it.** A battle's enemies come in groups. In the 1992 game, when
  one group turned out to be empty, it took every group after it away too, so a fight laid out with several groups could
  start without the groups after the empty one.

  **Now:** the empty group is skipped and the other groups still come.

  **To see it:** in such a battle, count the enemies: all the ones the battle should have are there.

  *Rules:* Fixed, Restored. *Since:* 1.2.0.
  *Register:* [B-a044f7](faithfulness/ORIGINAL_BUGS.md).
- **A cloud that has gone no longer blocks shots.** Fire walls, poison and smoke lay clouds on the battlefield, and a cloud
  stops a shot that must pass through it. In the 1992 game the check also looked one place past the last cloud, at what was
  left there by an older cloud, so a cloud that had faded could still stop shots.

  **Now:** only the clouds that are there count.

  **To see it:** in a battle with clouds, shoot across the place where a cloud was: the shot passes.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:*
  [B-3cc78a](faithfulness/ORIGINAL_BUGS.md), [B-bfb04e](faithfulness/ORIGINAL_BUGS.md).
- **D on the loot screen skips the member who left.** After a battle the loot screen shows the loot for one party member
  at a time, and D moves on to the next member. A member who left the battle through an exit cannot be looked at: the game
  says so and moves on to the following member. In the 1992 game that test read the wrong entries, so the one who had left
  was not skipped, and another member could be.

  **Now:** it skips the one who left.

  **To see it:** on the loot screen of a battle in which a member left through an exit, press D.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-dd3d33](faithfulness/ORIGINAL_BUGS.md).
- **Esc with nobody selected leaves the battle as it was.** In a battle, Esc cancels the order being given. In the 1992 game,
  pressing Esc while no party member was selected could leave the battle half paused: neither running nor properly
  paused.

  **Now:** nothing changes.

  **To see it:** in a battle with nobody selected, press Esc: the battle goes on as before the key.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:*
  [B-dce381](faithfulness/ORIGINAL_BUGS.md), [B-8f3e7c](faithfulness/ORIGINAL_BUGS.md),
  [B-2eb386](faithfulness/ORIGINAL_BUGS.md).
- **Enter with nobody selected does nothing.** In a battle, Enter sends the party on to travel individually. In the 1992
  game, with nobody selected, it gave an order to nobody and changed some stray values of the battle; with the party split in a real fight, a hint
  about using the stairs could also show for a moment.

  **Now:** nothing changes.

  **To see it:** in a battle with nobody selected, press Enter: the battle is left as it was.

  *Rules:* Fixed, Restored. *Since:* 1.2.0.
  *Register:* [B-8d32e1](faithfulness/ORIGINAL_BUGS.md).
- **U with nobody selected does nothing.** In a battle with the party split over two levels, U gives the Use Stairs order to the selected member. In the 1992
  game, with nobody selected, it changed a stray value.

  **Now:** nothing changes.

  **To see it:** it works behind the scenes; nothing visible read the stray value.

  *Rules:* Fixed, Restored. *Since:* 1.2.0.
  *Register:* [B-afe397](faithfulness/ORIGINAL_BUGS.md).
- **The wall a stairs opens stays open.** Some stairs open a wall group and leave a mark on it. In the 1992 game
  the mark could be lost when the party left that level, so the wall opened again.

  **Now:** the mark is kept.

  **To see it:** use such stairs, leave the level and come back: the wall stays as you left it.

  *Rules:* Fixed, Restored. *Since:* 1.2.0. *Register:* [B-e7ca8e](faithfulness/ORIGINAL_BUGS.md).

## In every rule set: where our game differed from the original

Under **To see it**, each entry says how you notice it in play.

These are not changes to the 1992 game. They are places where our own program did something different from the original,
which was a mistake of this program. They are fixed in every rule set, Original included, and checked against the original
program itself (the register: [faithfulness/SUMMARY.md](faithfulness/SUMMARY.md), the round named in each entry).

### The message box on the world map

When the party comes to a place on the map that has a notice, for example the robber knight's tower of Meissen near Dresden,
a box with a message opens. In the 1992 game the lines of that message are 8 pixels apart, the pointer is hidden while the box
waits for a key, and the key that closes the box also stops a walk to a clicked point. Our program drew the lines 7 pixels
apart, left the pointer over the text, and used up the key, so a party that was walking to a clicked point walked on after
the box closed. This was a mistake of our program, there since 0.9.0, and it is fixed in 1.2.0.

**Now:** the box looks as in the original (the lines one pixel further apart, no pointer while it waits), and the key that
closes it stops the walk, as in the original.

**To see it:** click a point on the map so that the party walks into the area of Meissen's tower. Before, the pointer covered
a word of the message and, after Enter, the party went on to the clicked point; now the party stops where it is.

*Rules:* every rule set (Original, Fixed, Restored). *Since:* 1.2.0 (wrong since 0.9.0). *Register:* faithfulness round loadact1
(the recorded session `lta-robber-cairn` checks it against the original).

| Before (1.1.5 and earlier) | Now (the same as the original, pixel for pixel) |
|---|---|
| ![The message with the pointer over its text, the lines close together](screenshots/fixed/map-message-box/before.png) | ![The message without the pointer, the lines one pixel further apart](screenshots/fixed/map-message-box/after.png) |
| ![After Enter: the party walked on to the clicked point](screenshots/fixed/map-message-box/before-after-enter.png) | ![After Enter: the party stands where the message stopped it](screenshots/fixed/map-message-box/after-after-enter.png) |

### Groningen after a game loaded in the wilderness
*Reported by senner007 ([#7](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/7)).*

Save the game on the world map, load it again, and go straight to Groningen, and the city looks wrong. A stray letter Ö
stands in front of its name. The main street has no Stadtplatz and no Markt, the inn has no name, and the city lord's title
shows as a raw placeholder word. The city's own numbers are wrong too: at the gate the toll is 4 florins, 5 groschen and 8
pfennigs, where it should be 8 pfennigs. The 1992 game shows none of this, because it reads Groningen's own record when the
party arrives. This was a mistake of our program, not of the original, and it was there since 0.9.0; it only showed after a
load in the wilderness, so no other city, and Groningen reached after another city, were affected. It is fixed since 1.1.5.

**Now:** the game reads Groningen's own record on arrival, as the original does. It is fixed in every rule set, Original
included, and checked against recordings of the original game.

**To see it:** load a game saved on the world map, travel straight to Groningen and read the arrival text and the main street.
Your saved games are fine: a game saved in Groningen while it showed wrong is right once loaded.

*Rules:* every rule set (Original, Fixed, Restored). *Since:* 1.1.5 (wrong since 0.9.0).
*Register:* faithfulness round issue7 (the recorded session `wild-load-groningen` checks it against the original).

| Before (1.1.4 and earlier) | Now (the same as the original) |
|---|---|
| ![The arrival: a stray Ö before the name, the city lord's title shown as a raw placeholder word](screenshots/fixed/groningen/before-arrival.png) | ![The arrival as the original shows it](screenshots/fixed/groningen/after-arrival.png) |
| ![The gate: a toll of 4 florins, 5 groschen and 8 pfennigs, read from the wrong place](screenshots/fixed/groningen/before-gate.png) | ![The gate: the toll of 8 pfennigs](screenshots/fixed/groningen/after-gate.png) |

### The citadel's courtyard after one of its trials

At the end of the game the party fights its way through the rooms of Baphomet's citadel, and between the trials it comes back
to the courtyard. In the 1992 game the courtyard remembers which rooms are finished. After a trial the party starts at that
room's door with the courtyard empty, and the doors of the finished rooms are marked. Our program forgot this: it built the
courtyard fresh every time, so the party met the courtyard's guards again after every trial, and the finished rooms were not
marked. This was a mistake of our program, there since 1.0.0, and it is fixed in 1.2.0.

**Now:** the party starts at that room's door with the courtyard empty, and the finished rooms have their doors marked, as in
the original.

**To see it:** at the end of the game, in the citadel: after a trial, back in the courtyard, nobody attacks.

*Rules:* every rule set (Original, Fixed, Restored). *Since:* 1.2.0 (wrong since 1.0.0). *Register:* faithfulness round
court-progress (the recorded sessions `court-return` and `court-gate` check it against the original).

### A burnt village on the map

Some events change a place while you play: the cult burns a village, the dragon ravages the villages near its lair, a
cleared mine or a dead dragon's lair is closed. In the 1992 game the world map draws each place as it is now every time the
party comes back to the map, so a burnt village shows the ruined village's icon at once. Our program laid the map's place
icons only once, the first time the map opened after the program started, so a burnt village kept its old icon (and a
closed place stayed on the map) until you quit and started the program again. This was a mistake of our program, there
since 0.9.0, and it is fixed in 1.3.0.

**Now:** every time the party comes back to the map, the places are drawn as they are, as in the original.

**To see it:** after the dragon's tidings (the villages near its lair are ravaged) or a cult village burnt down, leave for the
map: the village shows the ruined village's icon straight away, without starting the program again.

*Rules:* every rule set (Original, Fixed, Restored). *Since:* 1.3.0 (wrong since 0.9.0). *Register:* found and fixed with
release 1.3 step R6 (the test `AVillageBurntSinceTheLastVisitShowsItsNewIconAtTheNextVisit`).

## In every rule set: our own HD fonts and language packs

Under **To see it**, each entry says how you notice it in play.

These are glitches of features this program added in 1.1 (the HD fonts and the language packs), not of the 1992 game, and
each was a mistake of this program. Without a font pack or a language pack none of them showed. They are fixed in every rule
set.

- **No faint outlines of hidden answers on cards (HD fonts).** On cards whose answers appear only after a key (the robber
  knight's audience, for one), faint outlines of the hidden answers showed over the picture before the key was pressed. The
  1992 game shows nothing there. This was a mistake of our program with the HD fonts.

  **Now:** nothing shows until the key is pressed.

  **To see it:** open such a card with the HD fonts on.

  *Rules:* every rule set. *Since:* 1.1.1.
- **No thin bits of the original letters beside the HD letters.** Thin dark or light ticks of the low-resolution letters
  showed beside the HD letters when the picture was not a whole multiple of its original size in the window (most full
  screens and window sizes) and the picture filter was not Sharp. This was a mistake of our program.

  **Now:** only the HD letters show.

  **To see it:** the saved-games list, the party panel and the card texts, at a window size that is not a whole multiple,
  with a filter other than Sharp.

  *Rules:* every rule set. *Since:* 1.1.2.
- **Descriptions from the data files, and the alchemy and camp texts, in a language pack.** The description of a saint, of a
  formula and of a city stayed in English whatever a language pack said, and the alchemy and camp screens drew a pack's
  non-Latin letters as question marks. Our language pack support did not reach these texts.

  **Now:** these texts come from the language pack.

  **To see it:** open a saint's, a formula's or a city's description, and the alchemy and camp screens, with a language pack.

  *Rules:* every rule set. *Since:* 1.1.3.
- **The pointer over HD text.** With the HD fonts, the pointer moved over a card's text was drawn under the letters, and the
  letters next to it went missing. This was a mistake of our program.

  **Now:** the pointer is drawn over the text, and the letters it covers in part are drawn beside it.

  **To see it:** move the pointer over a card's lines with the HD fonts on.

  *Rules:* every rule set. *Since:* 1.1.4 (wrong since 1.1.0).

  | Before (1.1.3, HD fonts) | Now (HD fonts) |
  |---|---|
  | ![The HD letters drawn over the pointer](screenshots/fixed/hd-pointer/before.png) | ![The pointer over the HD letters](screenshots/fixed/hd-pointer/after.png) |

- **No pieces of another screen's text over a card (HD fonts).** Coming back to a card from a store or another screen, faint
  pieces of that screen's lines showed over the card's picture with the HD fonts, and some letters of the card's own text had
  gaps. This was a mistake of our program.

  **Now:** the card's picture is whole again, with no pieces of the other screen's lines and no gaps in its letters.

  **To see it:** go back to a card from the market's merchants with the HD fonts on.

  *Rules:* every rule set. *Since:* 1.1.4 (wrong since 1.1.0).

## In every rule set: saved games and the program

Under **To see it**, each entry says how you notice it in play.

These are bugs of the 1992 game that damage a saved game, lose items or end the program. In two entries our rebuild
failed in its own way as well, and those say so. All of them are fixed in every rule set, Original included; only the testers' exact mode keeps them.

- **Items left at inns and other places are written back wrongly.** Leave items at an inn or another place with an item
  store, and the 1992 game keeps them in a small file of its own. When you close a store that already exists, it
  rewrites that file with the wrong layout, and once the file's index grows past a certain size it copies the other
  stores from the wrong place. Bytes left over from a store that shrank also stay in the file, and a store added after
  them is later copied into an earlier one. A few visits later the things you left at one inn can turn up garbled, or
  inside another place's store.

  **Now:** the file is written whole and in order every time.

  **To see it:** leave items at several places and come back: they are where you left them.

  *Rules:* Original, Fixed, Restored. *Since:* 0.9.2. *Register:* [B-3de49c](faithfulness/ORIGINAL_BUGS.md),
  [B-85e0e4](faithfulness/ORIGINAL_BUGS.md), [B-cf6bdb](faithfulness/ORIGINAL_BUGS.md).
- **Too many places with left items overwrite the first.** The 1992 game puts no limit on how many places can hold left
  items. The index in its file has room for 98, and the 99th store's entry lands on top of the first store's count
  and its first item, so what you left at your first stop is lost or replaced.

  **Now:** at most 62 stores are kept, and a place that would need more is refused.

  **To see it:** leave items at many places: each store keeps what was left in it.

  *Rules:* Original, Fixed, Restored. *Since:* 0.9.2. *Register:* [B-3de49c](faithfulness/ORIGINAL_BUGS.md),
  [B-85e0e4](faithfulness/ORIGINAL_BUGS.md), [B-cf6bdb](faithfulness/ORIGINAL_BUGS.md).
- **A saved game with an empty party slot is written short.** Say one of the party's slots is empty (a member has left,
  for instance), and you save. The 1992 game leaves that member's record out but still writes the full count, so the
  file is shorter than it says, and the game reads the rest of it out of step when you load.

  **Now:** every record is written.

  **To see it:** save with an empty slot in the party and load it again: the game loads whole.

  *Rules:* Original, Fixed, Restored. *Since:* 0.9.2. *Register:* [B-1cec30](faithfulness/ORIGINAL_BUGS.md),
  [B-0c7843](faithfulness/ORIGINAL_BUGS.md).
- **A party member who leaves and rejoins comes back changed.** Leave a member at an inn and later take him back. In the
  1992 game the leaving member's record is written back only in part: his saints, his formulas and his pack stay as
  they were when he last joined, not as they were when he left. A member who learned a formula or bought items before
  leaving comes back without them.

  **Now:** the whole record is written back when he leaves.

  **To see it:** leave a member at an inn after he has changed (a new saint, an item), then take him back: he has what he
  had.

  *Rules:* Original, Fixed, Restored. *Since:* 0.9.5. *Register:* [B-c48d94](faithfulness/ORIGINAL_BUGS.md).
- **A damaged saved game is refused instead of loaded as garbage.** If a saved game file is cut short, the 1992 game
  reads as far as it goes and plays on with whatever was left in memory, or the program ends back at DOS. A battle's
  own saved file that is empty, short or corrupt ends the program the same way.

  **Now:** the load is refused with a notice and nothing changes.

  **To see it:** load a saved game that is cut short: a notice appears instead of a broken game.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-e60d2a](faithfulness/ORIGINAL_BUGS.md).
- **A saved game with impossible values is refused.** A saved game whose date or place cannot be real (a month, day
  or hour that does not exist, a place that is not on the map) makes the 1992 game read past the end of its own tables and misbehave. Our
  rebuild failed on it with an error instead.

  **Now:** the load is refused with a notice.

  **To see it:** the same as above: a notice instead of a broken game. It can only meet a saved game that was edited by
  hand.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:*
  [B-e60d2a](faithfulness/ORIGINAL_BUGS.md), [B-f523d4](faithfulness/ORIGINAL_BUGS.md).
- **Two party slots naming one character no longer end the program.** If a saved game has two party slots that name the
  same character (we know of no way to make one in play; ours was made on purpose for the test), the 1992 game reads
  the character's record for one slot only. When it then loads the slots' shield pictures it looks for a picture it
  does not have, cannot open it, and the program ends on the load screen.

  **Now:** the second slot stays empty and the game loads.

  **To see it:** load such a save (only a made-up or hand-edited one has this): it loads.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-7c20ca](faithfulness/ORIGINAL_BUGS.md).
- **Alt-Q on the map, answered no, no longer risks the program.** On the travel map, press Alt-Q and answer no. The
  1992 game has by then released the map's working memory, and the next time something else frees it (a second Alt-Q,
  a click on a portrait, leaving the map) it ends with a notice about a memory error.

  **Now:** the memory stays the map's, and nothing is lost.

  **To see it:** nothing shows on the screen. You would have met the program ending a little later, after answering
  no.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-983895](faithfulness/ORIGINAL_BUGS.md).
- **The inn roster ends the program on the rows past the figures.** In the inn's roster of characters, press an arrow
  key onto a row past the end of the list of figure pictures. The 1992 game then looks for a picture that does not
  exist, cannot open it, and ends.

  **Now:** nothing is drawn on such a row and the roster goes on.

  **To see it:** in the roster, press the arrows over the last rows.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-0fd1d5](faithfulness/ORIGINAL_BUGS.md).
- **The inn roster's colour keys change the wrong character.** In the roster, the keys that change a figure's colours
  compare the highlighted row's number with the party slots' roster entries, not with the row's own character. As soon as one record
  before a member is not listed (left at another inn, say), a colour key recolours another member, or nobody. The
  colours are saved with the game.

  **Now:** the key changes the character on the highlighted row.

  **To see it:** in the roster, press a colour key on a row: that character's colours change, and no other's.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-9db08d](faithfulness/ORIGINAL_BUGS.md).
- **Heraldry or Select Image on an empty roster row changes someone else.** In the inn's roster, put the highlight on a
  row with no character on it and press Heraldry or Select Image. The 1992 game changes the shield or figure of the
  character whose record that stale row happens to point at (before any listing, the first record), and the change is
  saved with the game.

  **Now:** nobody's shield or figure changes.

  **To see it:** in the roster, press Heraldry on an empty row: the other characters keep their shields and figures.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-1d4d7c](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game) | Now |
  |---|---|
  | ![Heraldry on the empty fifth row changed a character's shield](screenshots/fixed/roster-empty-row/before.png) | ![Heraldry on the empty fifth row: the character keeps her own shield](screenshots/fixed/roster-empty-row/after.png) |
- **A ghost member after the Devil's Bridge.** Cross the Devil's Bridge and the 1992 game can leave a party slot that has
  just been emptied marked as able, with no character in it: a ghost member, and a saved game that counts one record
  fewer than the party it shows.

  **Now:** the slot stays empty.

  **To see it:** look at the party panel after the crossing: no ghost.

  *Rules:* Original, Fixed, Restored. *Since:* 0.9.6. *Register:* [B-ad9d9e](faithfulness/ORIGINAL_BUGS.md).
- **Dissolve Lock uses up the wrong item.** When a member dissolves a lock (the Dissolve Lock order), the 1992 game may use up
  some other stack in the member's pack, or a place past the last stack, which can lose the last stack or leave an
  empty pack with a count below zero.

  **Now:** only an Eater-Water is used up (the one chosen, or the weakest if it has been moved).

  **To see it:** open the member's pack after the lock opens: only the Eater-Water has gone down.

  *Rules:* Original, Fixed, Restored. *Since:* 0.9.5. *Register:* [B-dce22a](faithfulness/ORIGINAL_BUGS.md),
  [B-bf6904](faithfulness/ORIGINAL_BUGS.md).
- **The D key outside order mode uses up the wrong item.** Press D in a battle outside order mode. The
  1992 game takes an item from the member under the pointer (or from nobody at all), by a slot number that is not his:
  another member's stack, or memory that holds no pack.
  A player noticed it on the Darklands list: dissolving locks used none of her Eater-Water (Mary-Lou Quick, 1999,
  [#728](https://groups.io/g/darklands/message/728)), most likely this slip.

  **Now:** it uses up the leader's Eater-Water.

  **To see it:** open the leader's pack after pressing D.

  *Rules:* Original, Fixed, Restored. *Since:* 0.9.5. *Register:* [B-d71b85](faithfulness/ORIGINAL_BUGS.md).

- **A lone member's Use Stairs.** *Reported by senner007 ([#3](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/3)), against 1.0.0-rc2.*
  When one member is alone on another level and you give him the Use Stairs order while the screen shows the rest of
  the party's level, the 1992 game looks up his stairs on the level shown. (This and the entries that follow have one
  cause: in a dungeon or mine the party can split over two levels in a battle, the screen shows only one of them, and the
  game often reads that level's walls, doors and stairs for a member who stands on the other.) They are the wrong ones and often do not
  exist, so he may land at the corner of the map or on another level. In the keep at Rotenburg, for instance, a
  stairs record of the third level is one that belongs to the second.

  **Now:** he takes the stairs he stands on.

  **To see it:** in a battle where the party has split over two levels, send one member through the stairs alone, select
  another so the screen shows the party's level, and give the lone one Use Stairs again.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0 (fixed in the release candidate 1.0.0-rc4, before the release; the
  report was made on rc2). *Register:* [B-bdd7dd](faithfulness/ORIGINAL_BUGS.md).
- **The leader's U key on another level.** The leader's U key (use stairs) reads the stairs of the level shown, not of
  the level he is on.

  **Now:** it reads his own level.

  **To see it:** in a battle split over two levels, press U with the other level shown: he takes the stairs he stands
  on.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-afe397](faithfulness/ORIGINAL_BUGS.md),
  [B-cbc59a](faithfulness/ORIGINAL_BUGS.md).
- **A member who left through an exit strands the rest.** In a battle on two levels, when one member leaves through an
  exit and the others are still alive on another level, the 1992 game sees nobody on the enemies' level and takes it
  for a flight: the battle ends, and the others are marked Away, as if they had fled.

  **Now:** they stay in the party.

  **To see it:** look at the party panel after such a battle.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-9d748e](faithfulness/ORIGINAL_BUGS.md),
  [B-e7ca8e](faithfulness/ORIGINAL_BUGS.md), [B-d4d9e6](faithfulness/ORIGINAL_BUGS.md).
- **Doors, chests and locks on another level.** A member on a level that is not shown opens, picks or disarms a door or
  chest. In the 1992 game the order is carried out on the level shown: that level's door opens, and the one he stands
  at stays shut.

  **Now:** the order acts on his own level.

  **To see it:** in a battle split over two levels, order the other member to open a door or chest: it is the one he
  stands at.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-25f2a4](faithfulness/ORIGINAL_BUGS.md),
  [B-55c416](faithfulness/ORIGINAL_BUGS.md).
- **Traps and alarms of another level are set off.** The 1992 game tests the shown level's traps, alarms and secret doors
  at the spot of any fighter, on any level. An alarm can end the battle, a dart or spell trap can fire, and a secret
  door can be found, all because someone stands in the right spot on another level.

  **Now:** only fighters on the level itself set them off.

  **To see it:** in a battle split over two levels, step on the spot of a trap on the other level: nothing happens on
  this one.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-3f56bf](faithfulness/ORIGINAL_BUGS.md).
- **A fallen fighter's pack lands on the wrong level.** When a member falls alone on a level that is not shown, the
  1992 game drops his pack on the level shown, not where he fell.

  **Now:** the pile lies on the level where he fell.

  **To see it:** in a battle split over two levels, look where the pile is after he falls.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-fd2ef4](faithfulness/ORIGINAL_BUGS.md).
- **The way back up the stairs is recorded wrongly.** After a party member takes stairs, the 1992 game notes where the
  stairs back lead, but writes this note after the level has already changed. It is then for the wrong level, or never
  made, and a later Use Stairs sends him to the corner of the map.

  **Now:** the note is made in time and is right.

  **To see it:** in a battle split over two levels, take the stairs and then back: the stairs back lead where they
  should.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-5e9887](faithfulness/ORIGINAL_BUGS.md).
- **Followers arrive on the level shown.** When the party has taken the stairs, the enemies of the kinds that
  follow arrive one to four seconds later around the arrival spot. The 1992 game puts them on the level
  shown at that moment, not the party's own. If the screen shows a member who stayed behind on the old level (an
  unconscious one can be selected), they appear there, and the next end-of-battle test finds nobody able on the enemies'
  level and marks him Away.

  **Now:** they arrive on the party's level.

  **To see it:** hard to set up: we have shown it in our tests, but no play session has met it yet.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-e9dc75](faithfulness/ORIGINAL_BUGS.md).
- **A wave of reinforcements arrives on the party's level.** In some battles, more enemies come in waves after a kill.
  The 1992 game puts each wave on the level shown at that moment, with that level's kinds of enemy, walls and sight. If
  the screen shows a member alone on another level, the wave lands there, sometimes inside its walls or of another kind.
  An enemy stuck in a wall cannot be reached, so the battle never ends: the party must flee and leaves the field's loot.

  **Now:** the wave arrives on the party's level; the screen stays on the level you were looking at.

  **To see it:** rare: with one member alone on another level, and his level on the screen when an enemy falls.

  *Rules:* Original, Fixed, Restored. *Since:* 1.3.0. *Register:* [B-6212cc](faithfulness/ORIGINAL_BUGS.md).
- **A woken member can land inside a wall.** After a fight, the unconscious are woken and put on a free spot near where
  they lay. The 1992 game looks for that spot with the walls of the level shown, so a member woken on another level can
  land in a wall of his own level.

  **Now:** the spot is sought on his own level.

  **To see it:** hard to set up: we have shown it in our tests, but no play session has met it yet.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-fd4e71](faithfulness/ORIGINAL_BUGS.md).
- **The leader's keys act through the wrong level.** The leader's U, O, P and D keys, pressed while another level is
  shown, work through that level: at a distance, or on stairs that are not his.

  **Now:** they do nothing there.

  **To see it:** in a battle split over two levels, press these keys with the other level shown.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-afe397](faithfulness/ORIGINAL_BUGS.md),
  [B-cbc59a](faithfulness/ORIGINAL_BUGS.md), [B-b02169](faithfulness/ORIGINAL_BUGS.md),
  [B-2a15e1](faithfulness/ORIGINAL_BUGS.md).
- **Arriving by stairs with no free spot.** When no place around the arrival point of the stairs is free, the 1992 game
  leaves the member at his old coordinates, which on the new level can be off the ground, in the void.

  **Now:** he arrives on a free spot.

  **To see it:** take the stairs in a crowded battle.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-e7ca8e](faithfulness/ORIGINAL_BUGS.md),
  [B-d4d9e6](faithfulness/ORIGINAL_BUGS.md), [B-fcc034](faithfulness/ORIGINAL_BUGS.md).
- **A battle loaded from a save puts everyone on one level.** Save a battle in which the party has split over two levels
  and load it again. The 1992 game puts every member on the level shown, so a member who was alone on another level
  stands there at the coordinates of his own level.

  **Now:** each member stays on his own level.

  **To see it:** load a game saved in a split battle.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-b189d0](faithfulness/ORIGINAL_BUGS.md).
- **Fighting across levels.** Enemies' sight, missiles, and spell or potion effects use the level shown, so a shot or an
  effect can hit a target on another level, or an enemy see a member on another level.

  **Now:** all of this stays on its own level.

  **To see it:** in a battle split over two levels, shoot or cast from one level and watch what the other level sees.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-71d98a](faithfulness/ORIGINAL_BUGS.md),
  [B-de34f4](faithfulness/ORIGINAL_BUGS.md), [B-a3cd1d](faithfulness/ORIGINAL_BUGS.md).
- **Walking on a level that is not shown.** A fighter on a level that is not shown is stopped by the walls and furniture
  of the level shown, and walks through his own.

  **Now:** his own level's walls stop him.

  **To see it:** in a battle split over two levels, walk a member on the level that is not shown.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-85e0a9](faithfulness/ORIGINAL_BUGS.md).

- **The Bowyers' guild master's teacher.** Ask the guild masters of the Bowyers about special training and the 1992 game
  hires a teacher of a "skill" that does not exist. His lesson never trains the pupil: it adds a point to the next party
  member's Edged Weapons (for the fifth member, to nothing a saved game keeps), the teacher's box shows a title
  where the skill should be, and the notice says that title has changed. Our rebuild made it worse: it ended the program
  at the inn or the camp.

  **Now:** he teaches what the Bowyers' own journeyman in that town teaches (Thrown Weapons, Bows or Missile Devices,
  by the party's seed and the town), so the lesson is an ordinary one. A teacher of the old kind in an older saved game
  teaches nothing and has an empty line in the box. Only the testers' exact mode keeps the 1992 lesson.

  **To see it:** in the camp's teacher box, and in the skills after a lesson.

  *Rules:* Original, Fixed, Restored. *Since:* 1.2.0. *Register:* [B-08941b](faithfulness/ORIGINAL_BUGS.md).

- **More than 255 equal items in a loot pile.** When a fallen fighter's things join a pile near him, or the piles are
  gathered for the loot screen after a fight, the 1992 game adds up the counts of equal items in a number that stops at
  255 and starts again from 0: two piles of 200 arrows of the same quality leave 144, and the rest is gone without a word.

  **Now:** the count goes up to 255, and what is past it is a further line of the same item, as a pack already keeps arrows
  past 255 on a second line. Nothing is lost.

  **To see it:** on the loot screen after a fight with many equal arrows or bolts left on the field.

  *Rules:* Original, Fixed, Restored. *Since:* 1.3.0. *Register:* [B-e080d4](faithfulness/ORIGINAL_BUGS.md).

- **A castle attack that froze the game.** When the party attacks a castle, the 1992 game picks a room for the party by
  drawing rooms until it gets one that is not the gate room. In a castle where the gate room is the only room it can draw,
  it draws for ever and the game freezes.

  **Now:** the party starts in the gate room. Every other castle attack is set up exactly as before.

  **To see it:** in such a castle, the attack begins instead of the game hanging.

  *Rules:* Original, Fixed, Restored. *Since:* 1.3.0. *Register:*
  [B-8fdd39](faithfulness/ORIGINAL_BUGS.md).

- **Spare armour worn and thrown away with the piece being worn.** Carry two or three identical pieces of armour (the same
  kind and quality: they share one line of the pack) and wear one of them. In the 1992 game a blow, a fire or acid that
  wears the armour lowers the quality of the whole line, spares included, and when the worn piece is worn through, every
  spare goes with it.

  **Now:** the worn piece is taken off its line first; the spares keep their quality and only the worn piece is used up.
  With the pack full (64 lines) the spares are put down at the member's feet, in a pile the loot screen after the fight
  offers like any other.

  **To see it:** on the character sheet after a fight in which worn armour lost quality: the spares keep theirs.

  *Rules:* Original, Fixed, Restored. *Since:* 1.3.0. *Register:* [B-8e79e5](faithfulness/ORIGINAL_BUGS.md),
  [B-fd2f1c](faithfulness/ORIGINAL_BUGS.md).
  *Reported on the Darklands mailing list by Harry ("Inventory management", 2007, [#7894](https://groups.io/g/darklands/message/7894)); merle
  ([#7901](https://groups.io/g/darklands/message/7901)) kept spare armour one point of quality lower so it would not share the line.*

- **A battle saved after its master fell still ends with the victory.** In a castle, a mine, the Templars' monastery or
  Baphomet's citadel, the death of the enemy who holds the place (the robber knight, the mine's leader, the master)
  ends the battle with the victory. In the 1992 game a battle saved after he fell and loaded again had forgotten it: the
  battle no longer ended, and the party had to walk out, which counted as fleeing.

  **Now:** a loaded battle sees that he is gone, and ends with the victory as it would have without the save. Saved
  games stay as the 1992 game writes them.

  **To see it:** save on a battlefield after its master fell, load the game: the battle ends as a victory.

  *Rules:* Original, Fixed, Restored. *Since:* 1.3.0. *Register:* [B-61f351](faithfulness/ORIGINAL_BUGS.md).

## In every rule set: the window

Under **To see it**, each entry says how you notice it in play.

This was a mistake of our program, not of the 1992 game, and it is fixed in every rule set.

- **A window larger than the screen.** With a window size larger than the screen (`display.scale` 3 on a 1920x1080
  screen, for one), the game opened its window at that size anyway: the title bar and the edges were off the screen, and
  so were the ends of the developer console's lines.

  **Now:** the window opens at the largest whole scale that fits the screen (scale 2 there), whole and centred, and the log
  says so. The setting is kept, so a larger screen still opens the size chosen.

  **To see it:** set `display.scale` to 3 on a 1920x1080 screen and start the game.

  *Rules:* every rule set. *Since:* 1.3.0.

## In every rule set: plain display glitches

Under **To see it**, each entry says how you notice it in play.

These are drawing glitches of the 1992 game, fixed in every rule set, Original included; only the testers' exact mode keeps
them.

- **The inn roster's figure preview is drawn in the wrong place.** In the inn's roster, move through the figures. The
  1992 game draws the preview at the bottom of the party column, where nothing clears it, so each new figure lands over
  the earlier ones; it also uses the wrong colours, those of whichever slot has the row's number.

  **Now:** the preview is drawn once, in its place, as the figure is.

  **To see it:** in the roster, move through the figures.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-fd1853](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game) | Now |
  |---|---|
  | ![The preview drawn in the wrong colours, over the earlier one](screenshots/fixed/roster-figure-preview/before.png) | ![The preview drawn once, as the figure is](screenshots/fixed/roster-figure-preview/after.png) |
- **The party information flashes in a battle.** Open the party information (from the menu bar) in the middle of a battle,
  and in the 1992 game its picture flashes with the battle's water and fire colours, which go on cycling behind it.

  **Now:** the colours hold still while the screen is open.

  **To see it:** open the party information during a battle.

  *Rules:* Original, Fixed, Restored. *Since:* 1.0.0. *Register:* [B-587744](faithfulness/ORIGINAL_BUGS.md).
- **The character sheet's skill values are out of line.** *Reported by senner007 ([#4](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/4)).*
  On the character sheet of the 1992 game, the values of the skills from Healing down are printed 3 pixels to the left
  of the other two columns, so the column looks crooked.

  **Now:** they are in line.

  **To see it:** on any character sheet.

  *Rules:* Original, Fixed, Restored. *Since:* 1.1.0. *Register:* [B-c26daf](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game; 4x) | Now (4x) |
  |---|---|
  | ![The values from Healing down stand 3 pixels left of the others](screenshots/fixed/sheet-skill-column/before.png) | ![The values from Healing down in line with the others](screenshots/fixed/sheet-skill-column/after.png) |
- **Pointing at a town on the party information map shows the wrong town or none.** *Reported by senner007 ([#8](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/8)).*
  On the small map in the party information, the 1992 game finds the town under the pointer with a different scale from
  the one it uses to draw the dots, so the area that names a town lies a few pixels off its dot. With the tip of the
  hand right on the dot, 19 of the 92 towns, Erfurt and Wien among them, show nothing or a neighbouring town.

  **Now:** the town whose dot is under the tip of the hand is named, for every town.

  **To see it:** point at the towns on the map (F6).

  *Rules:* Original, Fixed, Restored. *Since:* 1.2.0. *Register:* [B-63df1f](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game; 3x) | Now (3x) |
  |---|---|
  | ![The tip of the hand on a town's dot, and the town box stays empty](screenshots/fixed/party-info-town-hover/before.png) | ![The tip of the hand on a town's dot, and the town box names the town](screenshots/fixed/party-info-town-hover/after.png) |
- **After the travel map the hand is drawn beside the mouse.** *Reported by senner007 ([#11](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/11)).*
  The 1992 game draws the hand 5 pixels further left on the travel map, and never puts it back when the map is left. From
  then on, on the cards, in the camp, at the inn and in the shops, the hand is drawn 5 pixels left of where the mouse
  acts: a card's line lights up while the hand stands beside its end, and with the card menu keys the hand stands on the
  words it should clear.

  **Now:** once the map is left, the hand is drawn where the mouse acts, as before the map. The map itself is unchanged.

  **To see it:** travel on the map, enter a town, and point at a card's lines. The pictures: a city gate after the map, the
  mouse just past the end of the lit last line; the green cross (added to the picture) marks where the mouse acts.

  *Rules:* Original, Fixed, Restored. *Since:* 1.2.0. *Register:* [B-eafe33](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game's drawing; 3x) | Now (3x) |
  |---|---|
  | ![The line lit, and the hand drawn 5 pixels left of the mouse, on the line's last letters](screenshots/fixed/pointer-after-map/before.png) | ![The line lit, and the tip of the hand at the mouse, clear of the words](screenshots/fixed/pointer-after-map/after.png) |
- **On party creation the figure does not follow a click, Delete or Kill.** *Reported by senner007 ([#17](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/17)).*
  In the menu where you create characters and put the party together (Create a Character, Add to the Party ...), the 1992
  game shows the highlighted member's figure at the bottom of the party column only after ↑ or ↓. A click on a name in the
  list moves the highlight but leaves the figure as it was, and after Delete from the Party or Kill Character the figure of
  the character who has just left stays there until the next arrow key.

  **Now:** a click on a name shows that member's figure (or none, for a character not in the party), and Delete and Kill
  clear the figure at once, or show the next member's when the highlight lands on one.

  **To see it:** on party creation, add a character, then press D; or click a member's name in the list.

  *Rules:* Original, Fixed, Restored. *Since:* 1.2.0. *Register:* [B-bdb8b5](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game; 2x) | Now (2x) |
  |---|---|
  | ![Gretchen deleted from the party, and her figure still stands below the empty party column](screenshots/fixed/creation-figure-preview/before.png) | ![Gretchen deleted from the party, and the figure place is empty](screenshots/fixed/creation-figure-preview/after.png) |
  | ![A click on Gretchen's name, a member: the highlight moves, the figure place stays empty](screenshots/fixed/creation-figure-preview/click-before.png) | ![A click on Gretchen's name: her figure is shown](screenshots/fixed/creation-figure-preview/click-after.png) |

- **On the character sheet, a dropped item stays on the figure until the sheet is drawn again.** *Reported by senner007 ([pull request 16](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/pull/16)).*
  With the Pack open on a character sheet, D drops the lit item (Shift-D the whole stack) and the figure is drawn without it.
  In the 1992 game, closing the Pack then puts back the sheet as it was when the Pack opened: a dropped worn armour or weapon
  is still on the figure, although the equipment box already says it is gone, until another member's sheet or the sheet
  again is shown. With every worn item dropped, the figure even lost the top of its helmet: the part above the Pack was drawn
  again without it, the rest put back with it (also reported by senner007 on
  [#18](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/18)).

  **Now:** after a drop, closing the Pack shows the member as they now are, as it already did after giving an item to
  another member.

  **To see it:** on a character sheet, open the Pack, drop the worn armour with D, and close the Pack.

  *Rules:* Original, Fixed, Restored. *Since:* 1.2.0. *Register:* [B-d55c17](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game; 2x) | Now (2x) |
  |---|---|
  | ![The chainmail dropped and the Pack closed: Hans still wears it, the equipment box says No V:Armor](screenshots/fixed/sheet-drop-figure/before.png) | ![The chainmail dropped and the Pack closed: Hans without it](screenshots/fixed/sheet-drop-figure/after.png) |

- **On the character sheet, the equipment and load boxes show old letters under the new ones after a scroll was open.** *Reported by senner007 ([#18](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/18)).*
  When a scroll opens on a character sheet (the Pack, Formulae, Saints), the 1992 game keeps what was on the screen under it,
  text included, in the clean background it redraws the boxes from. When an item is then readied, unreadied, dropped, given
  or drunk, the equipment box is written again over that copy: its first letter stands on a column of the old one, and the
  box loses the top line of its frame. After the tall Saints scroll, the load box does the same: "Normal Load 39/45" over
  "Heavy Load 62/45".

  **Now:** the boxes are written on a clean background, with their frames, with both interfaces. The Comfort interface
  already drew them so since 1.2.0's wide Pack scroll.

  **To see it:** on a character sheet, open the Pack and unready the worn armour with U (the equipment box's first letter);
  or open and close Saints first, then open the Pack and press U (the load box).

  *Rules:* Original, Fixed, Restored. *Since:* 1.2.0. *Register:* [B-adf28d](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game; 2x) | Now (2x) |
  |---|---|
  | ![The armour unreadied and the Pack closed: the N of No V:Armor stands on a column of the old V, the box's top line is gone](screenshots/fixed/sheet-panel-leftovers/equipment-before.png) | ![The same: the equipment box clean, with its frame](screenshots/fixed/sheet-panel-leftovers/equipment-after.png) |
  | ![Saints opened and closed, then the Pack and U: Normal Load 39/45 drawn over Heavy Load 62/45](screenshots/fixed/sheet-panel-leftovers/load-before.png) | ![The same: Normal Load 39/45 alone](screenshots/fixed/sheet-panel-leftovers/load-after.png) |

- **On the character sheet, after a Pack item is dragged to another line, the highlight stays behind.** *Reported by senner007 ([#18](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/18)).*
  In the Pack, an item can be dragged with the mouse to another line to reorder the list. In the 1992 game the item moves, but
  the highlight stays on the line it was picked from, which now holds another item. U, A, D and P then act on that other item.

  **Now:** the highlight follows the moved item, and the keys act on it.

  **To see it:** on a character sheet, open the Pack and drag the first item a few lines down.

  *Rules:* Original, Fixed, Restored. *Since:* 1.2.0. *Register:* [B-253406](faithfulness/ORIGINAL_BUGS.md).

  | Before (the 1992 game; 2x) | Now (2x) |
  |---|---|
  | ![The Crossbow dragged from the first line to the fourth: Noxious Aroma, now first, is highlighted](screenshots/fixed/sheet-drag-highlight/before.png) | ![The same drag: the Crossbow, on the fourth line, is highlighted](screenshots/fixed/sheet-drag-highlight/after.png) |
