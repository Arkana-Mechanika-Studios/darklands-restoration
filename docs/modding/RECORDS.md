# The game's records

For modders. The game keeps what it knows about its world in **records**: one per item, city, place, formula, saint and
enemy. This page lists every kind of record and every field in it, under the name a mod will use. It is the same list the
Workshop shows on its **Records** page (the "…" menu, *Records… (beta)*, or start the Workshop with `--records`), where you can
look at the game's own values, read from your game folder.

**Nothing can be changed yet.** Release 1.3 adds mods that change records; this page and the Records page come first, so
that the names can be checked before anyone writes a mod with them. Until then the names may still change, and the
Records page is marked *Beta*.

## How a record is named

A record is named by its kind and its number, joined by a colon: `item:42` is item number 42, `city:3` is city number 3.
The numbers are the game's own, starting at 0. The kind words are `item`, `city`, `place`, `formula`, `saint`, `enemy` and
`enemy-template`; a mod's own id can never be one of them.

## When a change takes effect

Some records are read again whenever the game needs them; others are copied into a saved game when it starts. So a change
to a field does not always reach a game already being played. Each field below says which:

* **at once**: the game reads the field again every time, so a change reaches a game already being played;
* **at once; packs keep a copy**: as above, but a stack of the item in a pack keeps its own copy of the field; in a modded
  game the copy will be refreshed when the game loads;
* **next battle**: a battle already in progress, saved or not, keeps the enemies it started with;
* **new games only**: a saved game holds its own copy of all the places, so a change reaches only games started with the mod;
* **words: a language pack**: names and descriptions are words, changed by a language pack (see
  [TRANSLATING.md](../TRANSLATING.md)), never by a data mod;
* **not known yet**: the field is shown, but what the game does with it is not known yet, so no mod may change it until it is.

## Items

From `DARKLAND.LST`. A saved game keeps, for each stack in a pack, the item's number and copies of its type and weight;
shops' stock and some events also hold item numbers.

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
party is in, and reads the city again whenever it loads.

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
| `shopBlacksmith` | Shop quality: blacksmith (0: no such shop) | -128 to 127 | at once |
| `shopMerchant` | Shop quality: merchant | -128 to 127 | at once |
| `shopSwordsmith` | Shop quality: swordsmith | -128 to 127 | at once |
| `shopArmorer` | Shop quality: armorer | -128 to 127 | at once |
| `shopGunsmith` | Shop quality: gunsmith | -128 to 127 | at once |
| `shopBowyer` | Shop quality: bowyer | -128 to 127 | at once |
| `shopTinker` | Shop quality: tinker | -128 to 127 | at once |
| `shopJeweler` | Shop quality: jeweler | -128 to 127 | at once |
| `shopClothier` | Shop quality: clothier | -128 to 127 | at once |

## Places

From `DARKLAND.LOC`. A saved game holds all 414 places in full and never reads the file again, so a change to a place
reaches new games only.

| Name | Field | Range | A change takes effect |
|------|-------|-------|-----------------------|
| `name` | Name | 20 letters | words: a language pack |
| `icon` | Map icon | 0 to 65535 | new games only |
| `x` | Map column | 0 to 65535 | new games only |
| `y` | Map row | 0 to 65535 | new games only |
| `noticeRange` | Notice range: how far away a travelling party notices it | 0 to 65535 | new games only |
| `danger` | Danger: added to the weight of encounters near it | 0 to 65535 | new games only |
| `arrivalCard` | Arrival card: the card shown when the party arrives | 0 to 65535 | new games only |
| `encounterCard` | Encounter card | 0 to 65535 | new games only |
| `size` | Size | -128 to 127 | new games only |
| `reputation` | Reputation: the party's standing there at the start | -32768 to 32767 | new games only |
| `flags` | Flags | 0 to 255 | new games only |

## Formulae

From `DARKLAND.ALC`, with the names from `DARKLAND.LST`. A saved game keeps which formulae each member knows, one bit each,
with room for exactly 66.

| Name | Field | Range | A change takes effect |
|------|-------|-------|-----------------------|
| `name` | Name | text | words: a language pack |
| `shortName` | Short name | text | words: a language pack |
| `description` | Description | text | words: a language pack |
| `potion` | Makes: formula *f* makes potion item 95 + *f* / 3, at grade *f* % 3; it follows from the number | fixed | not known yet |
| `mysticNumber` | Mystic number | 0 to 65535 | at once |
| `risk` | Risk: 0 low, 1 medium, 2 high | 0 to 65535 | at once |
| `ingredient1` … `ingredient5` | Ingredient 1 to 5: how many of which item | count and item number | at once |

## Saints

The names from `DARKLAND.LST`, the descriptions from `DARKLAND.SNT`; the numbers are in the program itself, not in a file. A
saved game keeps which saints each member knows, one bit each, with room for 160 (136 are used). What a prayer to a saint
does is written in the program's code, not in a record.

| Name | Field | Range | A change takes effect |
|------|-------|-------|-----------------------|
| `name` | Name | text | words: a language pack |
| `description` | Description | text | words: a language pack |
| `feastDay` | Feast day: the day of the year | 0 to 365 | at once |
| `background` | Picture: the prayer screen's picture | 0 to 13 | at once |
| `minFavor` | Least Divine Favor | 0 to 255 | at once |
| `maxFavor` | Most Divine Favor | 0 to 255 | at once |
| `minVirtue` | Least Virtue | 0 to 255 | at once |
| `baseChance` | Base chance | 0 to 100 | at once |
| `use` | Prayed for: 1 the praying member, 2 the whole party; one saint has 3, not yet known | 1, 2 or 3 | at once |

## Enemy types

From `DARKLAND.ENM`. A battle saved in progress keeps its own copy of each enemy on the field.

| Name | Field | Range | A change takes effect |
|------|-------|-------|-----------------------|
| `name` | Name | text | words: a language pack |
| `template` | Template: the template of its first variant | -32768 to 32767 | next battle |
| `weapons` | Weapons it may carry: which of the template's hand weapons | 6 bits | next battle |
| `usesMissiles` | Uses missiles | yes or no | next battle |
| `castsSpells` | Casts spells | yes or no | next battle |

## Enemy templates

From `DARKLAND.ENM`: what an enemy type is made of. A battle saved in progress keeps its own copy of each enemy on the
field.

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
