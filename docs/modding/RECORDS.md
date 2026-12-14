# The game's records

For modders. The game keeps what it knows about its world in **records**: one per item, city, place, formula, saint and
enemy. This page lists every kind of record and every field in it, under the name a mod will use. It is the same list the
Workshop shows on its **Records** page (the "…" menu, *Records… (beta)*, or start the Workshop with `--records`), where you can
look at the game's own values, read from your game folder.

**A mod can change the items, the cities and the enemies** (release 1.3, beta): see [Changing records with a
mod](#changing-records-with-a-mod) below. The other kinds can only be looked at so far. The format of a mod's record files is **provisional**: it may still
change before the mod format is final, and the Records page is marked *Beta*.

## How a record is named

A record is named by its kind and its number, joined by a colon: `item:42` is item number 42, `city:3` is city number 3.
The numbers are the game's own, starting at 0. The kind words are `item`, `city`, `place`, `formula`, `saint`, `enemy` and
`enemy-template`; a mod's own id can never be one of them.

## When a change takes effect

Some records are read again whenever the game needs them; others are copied into a saved game when it starts. So a change
to a field does not always reach a game already being played. Each field below says which:

* **at once**: the game reads the field again every time, so a change reaches a game already being played;
* **at once; packs keep a copy**: as above, but a stack of the item in a pack keeps its own copy of the field; in a game
  played with a mod that changes the field, the packs take the mod's value when the game loads;
* **next battle**: a battle already in progress, saved or not, keeps the enemies it started with;
* **new games only**: a saved game holds its own copy of all the places, so a change reaches only games started with the mod;
* **words: a language pack**: names and descriptions are words, changed by a language pack (see
  [TRANSLATING.md](../TRANSLATING.md)), never by a data mod;
* **not known yet**: the field is shown, but what the game does with it is not known yet, so no mod may change it until it is.

## Changing records with a mod

A mod changes records with one file per kind in a folder `records` of its own folder: `records/items.json` for the items,
`records/cities.json` for the cities, `records/places.json` for the places ([Places](#places) says what may change), `records/enemies.json` for the enemies ([Enemy types](#enemy-types) says how an
enemy's record works), `records/formulae.json` for the formulae and `records/saints.json` for the saints' numbers. Each file names records by their id and, for each, the fields the mod sets and the
value each one gets:

```json
// comments are allowed, as in mod.json
{
  "item:59": { "value": 55 },
  "item:71": { "value": 260, "rarity": 4 },
  "city:5": { "shopMerchant": 40 }
}
```

(`city:5` belongs in `records/cities.json`, not with the items; it is shown here only to show the form.)

* **Setting a field is the only change.** The value written is the value the field gets: a mod that makes every sword a
  quarter dearer writes each sword's new value, not "+25%". (The Workshop's *Change many* does the sum and writes the
  values.) Fields a mod does not name keep the game's values.
* **Values are whole numbers** in the field's range (the tables below). Bit fields (`kinds`, `tradeBits`, `contents`) may
  also be written `"0x…"`. An enemy's weapons and armour are item numbers (the Workshop picks them by name).
* **Not every field can be changed**: words are a language pack's; a field marked *not known yet* is refused until it is
  understood; a city's `docks`, a place's `flags`, a saint's `background` and `use`, and which potion a formula makes cannot be changed in
  this version.
* **Some fields must agree.** A formula's ingredients end at its first empty slot, so a mod may not leave a gap, and a
  formula keeps at least one ingredient; a saint's least Divine Favor may not be above its most. The check takes the
  record as the mod leaves it: the game's values with the mod's changes.
* **New items only.** An id must be one of the game's own records, except a mod's new item in `records/items.json`: an
  id of the mod's own (`wayside-shrine:pilgrim-badge`) with a stand-in, one of the game's items whose type and kinds it
  keeps ([MODS.md](../MODS.md#new-items)). A mod cannot add a city, a place or any other record.
* **Two mods setting the same field** conflict (since 1.3, mod spec §6.2, D4): the later one is not played, unless it names
  the earlier in its `loadAfter` or `requires`; then its value wins, and the game's log says which mod's value was replaced.
* **The check.** When the game starts with a mod, it checks the files first. A mistake (an unknown field, a value out of
  range, an id the game does not have, a city in the items' file …) is written in the log, with the file and the record,
  and the whole mod is left out: a game is never played with half a mod. The Workshop's *Check* gives the same messages.

The changes are made in memory when the game starts: your game files are never written. Without a mod that changes
records, the game reads its files exactly as before.

## Items

From `DARKLAND.LST`. A saved game keeps, for each stack in a pack, the item's number and copies of its type and weight;
shops' stock and some events also hold item numbers. A mod may change every field here but the words and the unnamed words
(`records/items.json`).

| Name | Field | Range | A change takes effect |
|------|-------|-------|-----------------------|
| `name` | Name | 20 letters | words: a language pack |
| `shortName` | Short name | 10 letters | words: a language pack |
| `type` | Type: equipment and the combat tables compare types | 0 to 65535 | at once; packs keep a copy |
| `kinds` | Kind bits: what the item is (weapon kinds, armour, potion, mount …) | 32 bits | at once |
| `tradeBits` | Trade bits: 0x80 means shops neither sell nor buy it | 0 to 255 | at once |
| `weight` | Weight | 0 to 255 | at once; packs keep a copy |
| `quality` | Quality: the default quality | 0 to 255 | at once |
| `rarity` | Rarity: how rarely shops stock it | 0 to 255 | at once |
| `value` | Value: the base price | -32768 to 32767 | at once |
| `unnamed1` | Unnamed word 1 | 0 to 65535 | not known yet |
| `unnamed2` | Unnamed word 2 | 0 to 65535 | not known yet |

## Cities

From `DARKLAND.CTY`, with each city's description from `DARKLAND.DSC`. A saved game keeps only the number of the city the
party is in, and reads the city again whenever it loads. A mod may change every field here but the words and `docks`
(`records/cities.json`). A shop's quality is the quality of the wares it stocks; it also sets their prices.

| Name | Field | Range | A change takes effect |
|------|-------|-------|-----------------------|
| `shortName` | Short name | text | words: a language pack |
| `fullName` | Full name | text | words: a language pack |
| `description` | Description | text | words: a language pack |
| `leaderName` | Leader | text | words: a language pack |
| `rulerName` | Ruler | text | words: a language pack |
| `size` | Size | 0 to 65535 | at once |
| `cityType` | City type | 0 to 65535 | at once |
| `contents` | Buildings: which buildings the city has (town hall, fortress, cathedral …) | 16 bits | at once |
| `entryX` | Entry, column | 0 to 65535 | at once |
| `entryY` | Entry, row | 0 to 65535 | at once |
| `exitX` | Exit, column | 0 to 65535 | at once |
| `exitY` | Exit, row | 0 to 65535 | at once |
| `docks` | Dock destinations | four city numbers | at once |
| `shopBlacksmith` | Shop quality: blacksmith (0: no such shop) | 0 to 127 | at once |
| `shopMerchant` | Shop quality: merchant | 0 to 127 | at once |
| `shopSwordsmith` | Shop quality: swordsmith | 0 to 127 | at once |
| `shopArmorer` | Shop quality: armorer | 0 to 127 | at once |
| `shopGunsmith` | Shop quality: gunsmith | 0 to 127 | at once |
| `shopBowyer` | Shop quality: bowyer | 0 to 127 | at once |
| `shopTinker` | Shop quality: tinker | 0 to 127 | at once |
| `shopJeweler` | Shop quality: jeweler | 0 to 127 | at once |
| `shopClothier` | Shop quality: clothier | 0 to 127 | at once |

## Places

From `DARKLAND.LOC`: the 414 places of the map, the cities (0 to 91) first, then the villages, castles, monasteries, mines
and other sites. A saved game holds all 414 places in full and never reads the file again, so a change to a place reaches
**new games only** (since 1.3, `records/places.json`). A game started without the mod keeps the game's places when it is
loaded with it, and the player is told so once; a game started with it keeps the mod's places when it is loaded without it.

| Name | Field | Range | A change takes effect |
|------|-------|-------|-----------------------|
| `name` | Name | 20 letters | words: a language pack |
| `icon` | Map icon: how the map draws it (not a city's) | an icon of the game's places: 1 to 6, 8, 9, 13, 16 to 26 | new games only |
| `x` | Map column: where it stands, on land (not a city) | 1 to 325 | new games only |
| `y` | Map row: where it stands, on land (not a city) | 1 to 929 | new games only |
| `noticeRange` | Notice range: how far away a travelling party notices it | 0 to 65535 | new games only |
| `danger` | Danger: added to the weight of encounters near it | 0 to 65535 | new games only |
| `arrivalCard` | Arrival card: the card shown when the party arrives | a game card (0 to 365) or one of the mod's own | new games only |
| `encounterCard` | Encounter card | a game card (0 to 365) or one of the mod's own | new games only |
| `size` | Size | -128 to 127 | new games only |
| `reputation` | Reputation: the party's standing there at the start | -32768 to 32767 | new games only |
| `flags` | Flags: the marks the game's events leave (a destroyed village) | 0 to 255 | cannot be changed |

What the check refuses, and why:

* **A city does not move.** A city's square is part of the world map itself (`DARKLAND.MAP`): moved, it would still be
  drawn and entered at its old square. A city's `x`, `y` and `icon` stay; its other fields may change.
* **The dragon lairs stay the game's** (places 131 to 138, hidden from the map): the game's dragon events use them.
* **A moved place stands on land**, inside the map: not on sea, a river, a ford or bridge, or a city's square. The map
  draws it there with its icon, and the party enters it there.
* **A place leading to one of the mod's own cards** (366 and up) needs the card to name a `savesAs`: a saved game holds
  that game card in the place's record, and the companion file the mod's number, which comes back when the game is loaded
  with the mod. If a game card later changes the place's card (a village burnt down), the game's change stands.

The check also warns, without refusing: when such a card saves as another card than the one the place shows in the game
(a game loaded without the mod shows the `savesAs` there), and when a moved place stands next to another: arriving, the
game enters the first place by number within a square of the party, so two places that close share their arrivals.

No place is found by its position in the game's code: its events find places by their records (their icon, their
distance), so a moved village is found where it stands. A mod cannot add a place: the game and its saved games hold
exactly 414.

## Formulae

From `DARKLAND.ALC`, with the names from `DARKLAND.LST`. A saved game keeps which formulae each member knows, one bit each,
with room for exactly 66.

| Name | Field | Range | A change takes effect |
|------|-------|-------|-----------------------|
| `name` | Name | text | words: a language pack |
| `shortName` | Short name | text | words: a language pack |
| `description` | Description | text | words: a language pack |
| `potion` | Makes: formula *f* makes potion item 95 + *f* / 3, at grade *f* % 3; it follows from the number | fixed | not known yet |
| `mysticNumber` | Mystic number: taken from the brewing chance, 100 + Intelligence + Alchemy − mystic number (+ the philosopher's stone), kept in 0 to 99. The game's run from 80 to 210; above 255 every alchemist's chance is already 0 | 0 to 255 | at once |
| `risk` | Risk: 0 low, 1 medium, 2 high, how badly a failed brew goes. The file holds more, but no other value's effect is known | 0 to 2 | at once |
| `ingredient1Count` … `ingredient5Item` | Ingredient 1 to 5, each two fields: `ingredient1Count`, how many a batch takes (0: the slot is empty, and the ingredients end there; the game's use 1 to 5), and `ingredient1Item`, which ingredient: one of the items 72 (Pure Gold) to 94 (Melancholic Base), the only ones the brewing bench counts in the packs | count 0 to 99, item 72 to 94 | at once |

Formula *f* makes potion item 95 + *f* / 3 at grade *f* % 3 + 1; a mod changes what a formula takes, never what it makes,
and the game keeps its 66 formulae. A brew already started keeps the chance it was started with.

```json
// records/formulae.json: a formula needing one Pure Gold less, and easier
{ "formula:12": { "mysticNumber": 90, "ingredient1Count": 1 } }
```

## Saints

The names from `DARKLAND.LST`, the descriptions from `DARKLAND.SNT`; the numbers are in the program itself, not in a file. A
saved game keeps which saints each member knows, one bit each, with room for 160 (136 are used). What a prayer to a saint
does is written in the program's code, not in a record.

| Name | Field | Range | A change takes effect |
|------|-------|-------|-----------------------|
| `name` | Name | text | words: a language pack |
| `description` | Description | text | words: a language pack |
| `feastDay` | Feast day: the day of the year, shown as a date on the saint's prayer screen (1: 1 January, 32: 1 February, 364: 30 December). The screen's date cannot show 31 December: day 365 (and 0) show as "January 0". The game's saints use 1 to 351. In the Restored rules a prayer on that day gives back half of the Divine Favor offered ([the saint's own day](../restored/saint-day-refund.md)) | 1 to 364 | at once |
| `background` | Picture: the prayer screen's picture | 0 to 13 | at once |
| `minFavor` | Least Divine Favor: a prayer spends at least this much, and a member with less cannot pray to the saint | 0 to 99 | at once |
| `maxFavor` | Most Divine Favor: a prayer spends at most this much; not below the least | 0 to 99 | at once |
| `minVirtue` | Least Virtue: a member with less cannot reach the saint | 0 to 99 | at once |
| `baseChance` | Base chance: a prayer's chance is (Virtue − least Virtue) / 2 + base chance + favor spent − least favor | 0 to 100 | at once |
| `use` | Member chosen: a set of bits saying where the player picks the member a saint is prayed for. 1: when praying from the character sheet; 2: also when a card's saint pop-up asks (otherwise the leader). In the game's files St. Charity (20) has 3, every other saint 1; none has 2 | 1, 2 or 3 | at once |

The limits stop at 99, the most a member's Divine Favor and Virtue can be, so a higher one could never be met. What a
prayer does when it is heard is the program's code, the same for every saint's numbers.

```json
// records/saints.json: a saint easier to reach
{ "saint:22": { "minVirtue": 10, "baseChance": 40 } }
```

## Enemy types

From `DARKLAND.ENM`. A mod changes them in `records/enemies.json` (release 1.3, beta).

**An enemy's record changes its kind's sheets.** Each enemy type (what a card or a battlefield names: `enemy:7`) fights with
a **kind**, and a kind has one to five **sheets**, its variants: the attributes, skills, weapons and armour a fighter starts
with. A battle picks the variant by the band's quality (a band of quality 2 fights with variant 2; one of a higher quality
than the kind has variants fights with the last). Without `"variant"` a record changes every sheet of the kind; with
`"variant": n` only that one:

```json
{
  "enemy:7": { "attributeStrength": 26, "skillEdgedWeapons": 50, "weapon2": 3 },
  "enemy:15": { "variant": 5, "armourQuality": 40 }
}
```

* **Several types share a kind.** A change to a kind's sheets changes every type that fights with it: `enemy:7` shares its
  kind with seven other types. The Workshop's enemy form lists them; the example mod's description says so.
* **Name each type once**, with all its fields. To make one variant different from the others, give the record a
  `"variant"`; a record changes one variant or all of them.
* **Weapons and armour are item numbers** (`-1`: none), the item's own type written beside it, as the game keeps them. The
  battle gives each fighter one of the hand weapons its type may carry (`weapons`); `-1` ends the list. What an enemy
  leaves behind stays as the game sets it, so a worn piece the game leaves is now the new one.
* **How many enemies a band has** is the battle's, not the enemy's: it comes with the battles of 1.3 (cards).
* **When it takes effect:** from the next battle. A battle saved in progress (`.BSV`) keeps its own copy of each enemy on
  the field and goes on as it began.

| Name | Field | Range | A change takes effect |
|------|-------|-------|-----------------------|
| `name` | Name | text | words: a language pack |
| `template` | Template: the first sheet of the kind it fights with | -32768 to 32767 | next battle |
| `weapons` | Weapons it may carry: which of the sheet's hand weapons | 6 bits | next battle |
| `usesMissiles` | Uses missiles | yes or no | next battle |
| `castsSpells` | Casts spells | yes or no | next battle |
| `attributeEndurance` … `attributeDivineFavor` | Attribute, on the sheet: endurance, strength, agility, perception, intelligence, charisma, divine favor | 0 to 127 | next battle |
| `skillEdgedWeapons` … `skillWoodwise` | Skill, on the sheet: one per skill, in the game's order (as the templates below) | 0 to 127 | next battle |
| `armour1` | Armour, first piece: the item worn; its type follows it | an item number, or -1 for none | next battle |
| `armour2` | Armour, second piece: the item worn; its type follows it | an item number, or -1 for none | next battle |
| `armourQuality` | Armour quality | 0 to 127 | next battle |
| `shield` | Shield | an item number, or -1 for none | next battle |
| `shieldQuality` | Shield quality | 0 to 127 | next battle |
| `missileWeapon` | Missile weapon | an item number, or -1 for none | next battle |
| `missileQuality` | Missile weapon quality | 0 to 127 | next battle |
| `ammunition` | Ammunition | an item number, or -1 for none | next battle |
| `ammunitionCount` | Ammunition count: how many it carries | 0 to 255 | next battle |
| `weapon1` … `weapon6` | Hand weapons 1 to 6: the battle picks one of those the type may carry; -1 ends the list | an item number, or -1 for none | next battle |
| `weaponQuality` | Hand weapon quality | 0 to 127 | next battle |

`template`, `weapons`, `usesMissiles` and `castsSpells` cannot be changed by a mod in this version (a type of its own is a
later step). An item's type must be 0 to 127 to go on a sheet; the check says so for one that is not.

## Enemy templates

From `DARKLAND.ENM`: the sheets themselves, numbered as the file keeps them, to look at. A mod changes them through the
enemy types above, never by these numbers. A battle saved in progress keeps its own copy of each enemy on the field.

| Name | Field | Range | A change takes effect |
|------|-------|-------|-----------------------|
| `name` | Internal name: a name for the program, never shown | 10 letters | not known yet |
| `image` | Figures: the battle figures' family | 4 letters | next battle |
| `variantCount` | Variants: on the first template of a kind; -1 on the others | -128 to 127 | next battle |
| `load` | Base load | -128 to 127 | next battle |
| `armourQuality` | Armour quality | -128 to 127 | next battle |
| `shieldQuality` | Shield quality | -128 to 127 | next battle |
| `weaponQuality` | Weapon quality | -128 to 127 | next battle |
| `missileQuality` | Missile weapon quality | -128 to 127 | next battle |
| `ammunitionCount` | Ammunition | 0 to 255 | next battle |
| `attributeEndurance` … `attributeDivineFavor` | Attribute: endurance, strength, agility, perception, intelligence, charisma, divine favor | -128 to 127 | next battle |
| `skillEdgedWeapons` … `skillWoodwise` | Skill: one per skill, in the game's order (edged weapons, impact weapons, flails, polearms, thrown weapons, bows, missile devices, alchemy, religion, virtue, speak common, speak Latin, read and write, healing, artifice, stealth, streetwise, riding, woodwise) | -128 to 127 | next battle |

The templates hold more than this page lists (the potions and components an enemy may carry, its weapons and armour by
item, what it leaves behind, its group's bonus dice and money). They will be added here, with their names, before a mod can
change them.
