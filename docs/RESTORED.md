# The Restored rules

**Restored** is the Fixed rules plus content the 1992 game holds in its files but never lets the player reach, put back as its
designers meant it, with as little new writing as possible. Some items were in the game in an earlier 1992 release. Original and
Fixed do not change.

**Restored is work in progress.** In 1.2 it holds four things. The restoration register lists 94 items in all: 4 built (these
four), 14 candidates, 60 that need research, 4 that wait for something, 9 rejected for now and 3 fixed elsewhere. More will come
in later versions, one at a time, each only after its sources are read and the original is checked. Nothing here is promised for a
date. What is planned: [the roadmap](ROADMAP.md) and [the register](faithfulness/RESTORATION.md), which also keeps the rejected
items and why.

Restored is offered since **1.2**. For a new game, choose it in the launcher (Advanced tab, "Rules"), on the settings screen's
**Rules for new games** row (Alt+T), with `rules.preset` = `"restored"` or with `--rules restored`
([SETTINGS.md](SETTINGS.md#the-rules-preset)); a Restored game stays Restored when it is loaded again. A game you are already
playing, also one saved before 1.2, can be switched to Restored on the settings screen's **Rules for this game** row, outside a
battle; a copy of the save is kept first ([ORIGINAL-VS-FIXED.md](ORIGINAL-VS-FIXED.md#changing-the-rules-of-a-game-you-are-playing)).
The items come together; they are not chosen one by one.

Each item is built and checked on its own: a switch of its own, tested on and off (the register:
[faithfulness/SWITCHES.md](faithfulness/SWITCHES.md)), with its sources and the decision to restore it in
[faithfulness/RESTORATION.md](faithfulness/RESTORATION.md). Each has a page of its own: what the game holds, where to find it in
play, and screenshots. The screenshots are played again from the recorded paths in
[tools/screenshots/restored](../tools/screenshots/restored/play.py); where a page sets a starting state with the developer
console, it says so. What Restored adds:

## Cities

- [The physician's second door](restored/physician-door.md): the business district gets a second door to the physician's house
  (the game reaches it only from the crafts quarter).
- [Weapons training with the city guard](restored/guard-training.md): the town hall's guard can be asked for weapons training
  while the city is not hostile to the party; once asked, again from the second morning after.
- [The clothmakers' guild by day](restored/cloth-guild-by-day.md): the guild sells its armour by day too (the game sells it
  only to a party that wakes somebody at night).
- [The prison rescue](restored/prison-rescue.md): in a city's prison, a bribe that works and a won fight free the imprisoned
  companion, as the earlier releases did (483.04 to 483.06); drawing steel first tells the party that the guards of every floor
  must fall before the cells can be searched, and a lost fight or a flight frees nobody (the last release, 483.07, frees the
  companion at once, even before a fight the party then loses).

## Saints

- [A prayer on the saint's own day](restored/saint-day-refund.md): a prayer on the saint's feast day gives back half of the Divine
  Favor offered, as the manual and the clue book promise (the game never did).

## Held out of 1.2

[The Hussite band on the road](restored/hussite-band.md) is built but not in 1.2's Restored: meeting the band marks its city as
risen and preparing for war, that war never ends, and what it changes in the game has not been weighed yet. It waits for the
study of the wars and feuds the game's texts describe.
