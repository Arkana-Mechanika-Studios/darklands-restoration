# The card map

A developer's and modder's map of the card scripts: which text blocks each card can show and under what conditions,
where each card goes, and which world state it reads and writes, joined with everything else in the code that writes
that state and with the player's own game data. It is meant to show where the texts, the code's conditions and the
world data fail to meet: texts written for situations the game never creates.

The game does not use the map. It is built by one engine, `src/Darklands.CardMap`, used by a command and by the Workshop's
Cards page (below).

## Running it

```
dotnet run -c Release --project tools/card-map -- [--root <repository>] [--game <game folder>] [--out <folder>]
```

- `--game` defaults to `DARKLANDS_GAME_DIR`; without a game folder the data and text joins are left out.
- `--out` defaults to `<DARKLANDS_ROOT>/scratch/card-map`. The command refuses a folder inside the repository: the map
  holds the game's texts, which are never committed.
- It writes `card-map.json` and a static viewer, `index.html` with `data.js` beside it. Open the page from a local web
  server (any static one); some browsers do not run a page's scripts from a plain file.

## What it reads

1. **Code graph.** All of `src/` is parsed and bound with Roslyn. Every card class is walked from its `Run` (its own or a
   shared base class's), following the card's methods, local functions, lambdas, the shared script helpers and the card
   menu. For each card the map records:
   - the message file it loads (`Show`), only names (`NameTheCard`: its texts stay the previous card's until it shows a
     picture of its own) or loads on some paths only;
   - every text block it can show: any call with a `block` parameter (`Screen.Text`, `Menu`, `new CardMenu`, `Offer`,
     `Choose`) and `menu.Block = n`, with computed indices resolved through `?:`, switches, arguments, locals and fields;
   - its exits (`c.Next = ...`, a `return` of `Run`, the saved card), with each menu line's destination;
   - its world-state reads, tests and writes: place flags and place queries, events, facts, quests, skills,
     attributes, date and time, the banks, the saved card;
   - the conditions on every path, including which menu lines can be enabled when the menu runs: a new menu starts with the
     lines its card copies from the global option flags hidden (`OptionFlagCopies`; a stale line keeps what the card before
     left), and a line set inside a test carries that test (0x7C's lines 0 and 1 need the politics quest);
   - the script's `DORMANT:`, `C:`, `BUG:` and `DIVERGENCE:` notes, attached to the code they stand above.
2. **Data join.** Every writer of every state item anywhere in `src/` (cards, rules, the monthly update, loading), the
   methods nothing calls (cycles included; a handler value no live code installs counts as uncalled), and the values the
   place flags can hold: the start values in the player's `DARKLAND.LOC`, closed under every live writer, each under its
   own conditions. A condition is *impossible* when no value the state can hold makes it true, when it needs an event,
   fact or quest that only uncalled code writes, or a building no city of the player's data has. Writes in cards that
   are entered only behind impossible conditions are left out, and the conditions are judged again.
3. **Text join.** Every block of every message file of the player's `MSGFILES` is marked *shown*, *impossible* (named
   only behind impossible conditions or on a menu line no path enables), *mode-only* (only with a Fixed or Restored
   rule), *no-entry* (only in cards with no traced way in), *maybe* (a card that loads the file computes a block number
   the map cannot resolve) or *never-named*. Blocks of one file with the same option lines and another opening are
   marked as menu twins: likely the same scene in another situation.

### Locals along the path

The walk follows the values a method's locals hold along each path, as it follows a menu's line states: a local set by a
plain assignment (`var leader = OptionState.Enabled;`, `leader = OptionState.Hidden;` inside an `if`) holds each value
under the conditions of the path that set it, and a value that comes through a branch unchanged takes the branch's
condition. So `menu[1] = leader` gives the line each state with its conditions (the clothmakers' night line to card 0x74,
hidden without the politics quest, is impossible), a block or card number in a local resolves per path, and a condition on
a local with one value there (`hit is always 0 here`) is judged. A local changed inside a lambda or a local function (a
handler runs later), passed by `ref` or `out`, counted up or down or changed in place is not followed (resolved from its
assignments, as before). A local set once from the place flags (`var state = c.HereQuery(0x20);`) is the flags in a
condition, and a rule that keeps the flags in a local (`var kind = Query(s, loc, 32); if (kind == 1)`) has its tests listed.

Values passed in from elsewhere (a menu line's chance from its hint, a battle's result, a random roll's range) are not
followed: the "value-level" class of the audit comparison stays open.

### Writers, readers and helpers

- **A card's helper.** A number a card's own method returns (`ArrivalByBoat.LookAtThePort`: the block) resolves to each value
  it returns, under that path's conditions (its ifs and the earlier `if (..) return` it got past); a card's helper that hands a
  parameter on to an event write (`RememberQuarry(c, type)`) writes, at each call in its class, the constant passed.
- **Removals.** A call that clears, removes or frees events or facts (`ClearFacts`, `Remove`, `Free`) never makes one exist: it
  is not a writer for whether a fact can be there.
- **Rule writers and their callers.** A write in the rules (Core, Simulation) that only card scripts reach (through the card
  context: `CityPolitics.ConflictOutcome`) counts when one of those cards has a traced way in, and only with a Fixed or
  Restored rule when they are reached only so. A writer the game's own loop reaches too (`Quests.StartDragon` from the monthly
  update) counts as before. The cards' own writes keep the lead rule (a card nothing points at may be placed by a battle map).
- **Rule readers.** A rule that keeps the flags byte in a local (`var flags = s.Locations[..].Flags;` in
  `Trading.LocalAdjustments`) has its tests listed, as a place query does; so do the Cards project's shared helpers (TextVariables:
  the lord's title reads the uprising flag).

### What if (hypotheses)

`CardMapSession` keeps the sources, the walked cards, the writers and the player's data, and judges the map again under a
`Scenario` in seconds: the place flags can also have some bits (on every value they can reach), the fair day is on, the
politics season is started (the politics quest and its facts exist, the party's side is politics fact 0), or any Fixed
and Restored rule (an `OriginalBehaviour` switch) is on, or the place's flags are exactly one value (`ExactFlags`: 0x81, a
risen city preparing for war; every test of the flags is judged on that value alone, so what needs another value closes). A
"can have bits" hypothesis only adds what the original's play cannot reach (except the party's side, which fixes a value, so the
other sides' branches close; *not chosen yet*, `SideNotChosen`, makes fact 0 read the city's number, as a fact scan that finds
the quest does before card 0x74 writes the side). A saved game is a hypothesis too (`SaveHypothesis`: the place's flags exactly,
the events, facts and quests at the place with their values, the season and the side from fact 0). It is never the game.

### Ways in

A card is entered in the original's play when a search from the ways in that need no card (the location data's arrival
and encounter cards, the saved card, the cards the game's code names) reaches it along possible exits. A cycle of cards
nothing outside it points at counts as entered (a computed exit the map cannot resolve enters the sea voyages so). Of the
rest:

- *no-entry* (a lead): nothing points at the card at all, or only such cards do;
- *mode-only-entry* ("Restored only"): only a Fixed or Restored rule leads there: code that names the card behind such a
  rule's switch (`if (!state.Behaviour.RestoreX) return ...;` before it, or inside `if (rule)`), or an exit only such a
  rule opens. Its writes count only with the rule on: the place flags' values and every test are judged without them
  first, and a test true only with them is *restored only*. So the Hussite band (0x119, named only by the road
  branch of its restoration switch, held out of every preset) no longer makes the city flags 0x81 in the original, and card 0x73 with its wall and gate cards are Restored only;
- *only-impossible-entries* (closed): every way in is behind a condition that can never be true; its writes are left out.

Card 0, the developers' test card, is not a way in: the saved card's 0 means "none", and the sound and band tables' 0 is not
a card.

## Limits

- *No-entry* is a lead, not a proof: some cards are placed by battle maps the game builds from its data files (mines,
  castles, the fortress), which the map does not trace.
- A condition the map cannot evaluate counts as possible. Facts written with a computed type count as possibly any type
  of their group.
- The play layer (which blocks the recorded sessions really show) is not built. It would need the headless replay to log
  each `Screen.Text` and menu block with the card's loaded file; running all recorded sessions once with that log, and
  joining the log by (file, block), gives *seen* beside *possible* and *impossible*.

## The Workshop's Cards page

The Workshop shows the map as a page of its own, **Cards** (stage 1, the explorer). Open it from the Workshop's **…** menu
(**Cards…**), or start the Workshop with `--cards`. It only reads.

- **The database.** The library `src/Darklands.Workshop.Cards` runs this engine and keeps its result as tables: cards, text
  blocks, the texts each card shows, exits with their conditions, world-state reads, tests and writes, the state items with their
  writers and readers, the scripts' notes. To them it adds a status per card (all shown, has never-shown blocks, impossible, no
  known way in, Restored only), the themes the filters select, and the pictures each card shows (the card table's picture and the numbered
  pictures of its script). It is built on demand from the player's game folder and the sources, and kept in the Workshop's own
  folder (an SQLite file, `workshop-data/cards/cards.db` next to the Workshop or, where that cannot be written,
  `DarklandsWorkshop/cards/cards.db` in the per-user Local AppData folder, [TRANSLATING.md](TRANSLATING.md#where-the-workshop-keeps-its-things);
  or in the folder given with `--cards-db <folder>`); it is built again when the game
  folder, its MSGFILES, DARKLAND.LOC or DARKLAND.CTY, the card scripts or the tables' version change. It holds the player's
  texts, so it never leaves the player's computer.
- **Themes.** *War*: a condition or test of the city's flags for bit 1 or 2 (preparing for war, besieged), or a write of them;
  *fair*: place query 35 or the fair's events; *politics*: the politics quest and facts, the uprising bit. A card entered only
  through a theme's paths takes the theme (card 0x73 and its wall and gate cards are reached only from the wartime boat
  landing). A block takes a theme from its own words in the player's texts, and a card from its never-shown blocks: the war and
  fair variants of the streets' texts light their streets.
- **Graph.** The whole map, a neighbourhood round a card (depth 1 to 4: the ways in on the left, what it leads to on the right),
  or a cluster (a theme's cards with their neighbours, or a family of cards by their texts' names). The layout is layered and
  written in the code: cycles broken by a depth-first search, layers by the longest path (or by the distance from the card),
  the order by barycentre sweeps; a tall layer is cut into sub-columns. Links are solid when possible, dashed red when
  impossible, dotted gold when only a Restored or Fixed rule takes them, with the number of exits each stands for. Drag to pan,
  the wheel to zoom, a click selects, a double click opens the card. Export as PNG or SVG.
- **Card.** The card drawn as the game draws it, from the player's files (its picture, the card window's frame and the text block
  laid out by the game's own card text layout, the variables as written), a block picker, and for the block every place that
  shows it with its conditions and source line; the exits by destination; the ways in and out; the world state it touches; the
  script's notes.
- **World state.** Every item with its writers, readers and tests, which tests can never be true, and the place flags bit by bit.

### The research layer (internal)

A developer layer over the same views, **off** unless asked for and **never in a release build**: a build with
`-p:DarklandsRelease=true` compiles the switch out (`ResearchSwitch.Available` is false), so neither the flag nor the variable
turns it on there.

- Turn it on with `--research` on the Workshop's command line, or `DARKLANDS_WORKSHOP_RESEARCH=1`.
- It shows the rows of `docs/faithfulness/restoration.csv` that name a card or a block; the lines of the local notes under
  `code\local\` (`*.md`, top folder and one level down; read only) that name the card; and the earlier releases' proven
  differences, read from the local data file `code\local\workshop-cards\release-markers.json` (a JSON list of
  `{ releases, what, file?, blocks?, card?, link? }`), which is never committed and never shipped.
- Research findings about a card (the file its code was written for, as for card 0x73 and `$CityE01`) come from the local
  file `code\local\workshop-cards\card-notes.json` (`{ card, file?, what }`), shown under the card's warnings.
- `--compare <game folder>` (or `DARKLANDS_WORKSHOP_COMPARE_DIR`) shows that release's text of each block beside the player's.
- `--research-local <folder>` reads the notes and markers from another folder than `<DARKLANDS_ROOT>\code\local`.

### What if (stage 2)

The **What if** tab sets a hypothesis and judges the whole map again under it (the first time reads the card scripts, about
half a minute; each hypothesis after takes seconds): a city's place-flag bits (with their meanings), the fair day, the
politics season with the party's side, each Fixed and Restored rule. The study's hypotheses are one click each (preparing
for war, besieged, fair day, politics season, the Hussite band). It shows what changes against the original's play, as a
summary ("opens 70 blocks, 1 exit, 5 cards ...") and as lists with their source lines: the cards that become reachable, the
exits, the blocks shown, the cards' and the rules' tests that can go a way they could not, the day jobs (DayJobs.All) that
open, the readers of a value derived from the flags (the city type behind queries 40/41 swaps when the uprising bit comes:
card 4's approach, the revolution house, the rebels' cards); and what closes. A block printed by a card that reads the previous
card's file is named with that card. *Show in the graph* draws the cards it touches, lit, with the exits it opens in their own
colour; *Graph image…* writes that graph as PNG or SVG; *Markdown…* writes the diff for a report. A hypothesis sets the flags'
bits the place can also have, or their exact value (a risen city, exactly 0x81). Every view says it is hypothetical, not the game.

A diff also lists the cards that **still have no way in**: their conditions open, or they read what the hypothesis sets, or (for
the politics season) they are the season's own cards (its `$Revol`/`$Polit` files and every card that reads its quest or
facts), but nothing sends the party there even so (0xB7, 0xB8 and 0xBF under the season), each with its senders.
*State from a saved game…* reads a `DKSAVEn.SAV` (with the player's game folder) into a hypothesis and judges it; the save's
state at the place (the card words, the place's flags, its events, facts and quests with their ends) is shown with the diff.

The **World state** tab shows, for events, facts and quests, how long each writer's item lasts (a `Create`'s hours, 9999 the
end of 1499; an `Update` that makes the record: 999 hours) and what clears it (`Remove`, `Free`, `ClearFacts` of it, of its
group, or of its group's quest; and the expiry pass when its time runs out). A card's own fields (`_revoltSeen` of the arms
quarter, kept between visits while the game runs, as the original's module flags in its data segment) are items of their own,
with the lines of the card that set and read them.

A card that names its file without loading it (0x73) has a panel "In play: the previous card's texts": for each card that leads
there, the text each named block shows from that card's file (a block the file lacks prints undefined memory in the original).

### Where the card scripts come from (the published Workshop)

The card database holds the original card texts and place names (from the player's `MSGFILES` and `DARKLAND.LOC`), and its
verdicts depend on the player's data, so it is never shipped: it is built on the player's machine from their own game folder.
What the engine needs for that is carried inside the Workshop, its **card engine bundle** (`EngineBundle`, embedded at build
time by the `CardsBundle` target of `Darklands.Workshop.Cards`):

- `cards-sources.zip`: `src/**/*.cs` exactly as committed at the Workshop's commit (`git archive HEAD`: never an untracked or a
  modified file, nothing outside `src/`; no game text, the repository's rule), about 2.9 MB;
- `cards-references.zip`: the .NET reference assemblies (`Microsoft.NETCore.App`'s targeting pack, MIT) to compile them against,
  since a single-file program lists no runtime assemblies, about 2.8 MB.

The page reads the repository's sources when the Workshop runs from it (`--sources <folder>`, else the folder above the program
with `Darklands.slnx`), and the runtime's assemblies. Otherwise it unpacks the bundle once into its data folder
(`cards\engine-<commit>`, about 15 MB, moved into place only when whole) and binds against the bundle's reference assemblies. The
stored database (`cards.db`) carries a stamp of what it was built from: the schema, the folder of the scripts (so the Workshop's
commit), the game folder and the size and time of its `MSGFILES`, `DARKLAND.LOC` and `DARKLAND.CTY`; another Workshop or other
game files build it again (about a minute, shown), the same ones open it at once. A Workshop built without git (from a source
tarball) carries no bundle, and the page says so.

### Limits of stage 1

- What the engine cannot see stays unseen here: battle-map-placed cards, computed block numbers it cannot resolve, values.

### Play this card (a scenario)

*Play this card* on a card's view (and *Play at this block* on a block) derives a **scenario**: the world the card's
conditions need, from a way in (an exit of a card the original's play reaches, else one a rule opens) and the block's own
conditions: the place's flags, the hour, events, facts and quests, the card the party came from. What it cannot set (a roll,
a skill, an item) is listed. A card that names its file without loading it (0x73) starts at the card before it, that exit's
menu choice planned, so the screen it keeps is there. The scenario is a small JSON file (`darklands-scenario/1`):

```json
{ "format": "darklands-scenario/1", "title": "...", "card": 90, "previousCard": 282, "placeFlags": 1,
  "hour": 22, "events": [ { "kind": 28, "tag": 2, "type": 0, "value": -1 } ], "steps": [0], "notes": [ "..." ] }
```

The dialog shows it before the game starts; *Play* writes it to the Workshop's folder (`scenarios/`) and starts
`DarklandsRP --scenario <file> --saves <that folder>/saves <game folder>` (the headless host: the `scenario:<file>` step). The
game first shows a short page ("Preview from a scenario: the way here was skipped"), then opens on a Quick Start party at the
card, the world set as the file says: a preview, since the way there is skipped and what the cards before it would have set
may be missing or made up (the dialog lists what it assumed). The page never covers the game's screen. *Save scenario…* writes the file to share.
Facts are created before quests (a fact scan also sees the quests, as the original's does).

### Play this branch

*Play this branch…* on a card's view lists the paths of possible exits that lead to the card (up to six steps), the original's
play first (a start it reaches, every step one nothing rules out), then the nearest. The scenario starts at the path's first
card (its own conditions, as *Play this card*), reads the conditions of every exit on the way into the world, and plays the
path's menu choices **where they can be seen** (`"watch": true`): each text and menu is drawn and stays a moment
(`pauseMilliseconds`: slow, normal or fast), the side window says which choice comes next, and the game goes on by itself. A
key or click during a pause takes over: the branch ends and the player plays on. A line the branch wants that the game does not
offer (a roll or the world went another way) ends it too, and says so.

The cards' rolls (`CardContext.Random`) while the branch plays are, by `"rolls"`: `fixed`, as the seed draws them (the same
every play); `low`, every roll at its lowest (a chance succeeds, `Random(n) < k` holds); `high`, at its highest (a chance
fails). The dialog proposes what the path's own roll tests ask for. The draw is made either way, so the generator stays in
step. Each roll is shown beside the card at the next pause ("Roll 0 (0..99), forced low (drawn 89)"); after the branch's last
choice its rolls stay its own until the next screen, which says the branch is done. Once the player takes over, the rolls are
the game's own.

### Side by side with the original (research layer)

With the research layer on (the developer switch; never in a release build), the scenario dialog has *Side by side with the
original…*. It writes the scenario as the original's saved game (the project's `game\DARKLAND\SAVES\DKSAVE0.SAV` loaded, the
scenario's world set on it, written by the game's own writer), plays the branch once in the headless host alone at that saved
game's place to learn which line of each menu drawn its choices are (hidden lines are not drawn), and runs
`tools/oracle/vis10.py` on a script of its own: both games load the saved game, take the same keys (each text continued, each
choice's line pointed at and entered) and save their screens at every step; each step's pair is composed side by side. The run
takes the heavy lock (`scratch\locks\heavy`, its owner written in it; when another run holds it, nothing runs and the dialog
says whose it is), writes into a new folder of its own (`scratch\workshop-cards\side-by-side\<card>-<time>`: the saved game,
the script, the scenario, the oracle's run and logs, the pictures) and removes nothing. The original's rolls cannot be forced:
both sides roll as the saved game's seed draws.
