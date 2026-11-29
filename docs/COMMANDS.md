# The command layer

New code, not the game's. It makes the player's intentions explicit, so that a later interface convenience or a script plays
the game only as a player could: the same keys and clicks, in a valid order, with no time skipped and no random draw added or
left out. Classic play is unchanged: with no command waiting, every screen reads the host exactly as before (the replay of the
816 whole-game sessions agrees as before).

## Two levels

1. **Player commands** (`Darklands.Presentation.Commands.PlayerCommand`): what a hand can do. `PressKey(key)`,
   `ClickAt(x, y)`, `PointAt(x, y)`, and `ChooseLine(n)`: line n of the list the screen is choosing from, which the screen
   turns into the pointer moved onto that line in one pass and a click there in the next (`GameUi.CommandTargets`). These are
   the only things a script or a convenience may issue: `GameUi.Commands.Enqueue(...)`.
2. **Screen intents** (`CardIntent` for the card screens): what an action means on that screen. The input side reads the
   player's action (`GameUi.Poll`) and names the intent (`CardIntent.Of`: `PressOnPortraits`, `PressAt`, `Confirm`,
   `MoveHighlight`, `ChooseByNumber`); the screen carries it out and judges whether it does anything (a highlighted line, the
   pointer over the list, an open box), exactly where the original's loop tests the key and the button.

## How a command is carried out

Every loop that reads the player through `GameUi.Poll` takes the next waiting command instead of the host's input, one per pass,
through the same code as a typed key or a click: a commanded key goes through F12, F10 and the hot keys; a click moves the pointer
with the mouse driver's function 4 (as the game's own cursor keys do) and is a left press there. So a command is a key or a click
made at the screen's next look at the input: one a player could always make. A command never reaches the screen through another
door (no direct call of a menu's choice, no state written by the caller).

`ChooseLine` on a card's item or saint line opens the box and chooses nothing, as the player's click does; the box's entry is the
next `ChooseLine`. While a box is up, `ChooseLine` names the box's lines.

The keyboard convenience of the card menus (`GameUi.KeyboardCardMenus`, off unless a host turns it on; the SDL host's `input.cardMenuKeys`, on by default, [SETTINGS.md](SETTINGS.md)) is built on these commands,
so it is player-equivalent: the key itself is dropped, as the original's menu drops it, and stands for commands carried out in the
next passes. A digit 1..9 is `ChooseLine(digit - 1)` (on an item or saint line it opens the box; the next digit names the box's
line). Up / Down is `PointAt` the line they name (from no highlight Down the first line, Up the last), which the menu then lights
from the pointer, over a line too (since 1.2.0: the original's keys there light the next line without the pointer crossing it, so
an item or saint line's box never opened). On the box's line Down is `PointAt` the box's first line, wherever the pointer stands
(inside the box, or left of it on a card whose lines end before the box). In a box they name the box's lines, wrapping round; Up
with no line of the box lit and Left close the box and are `PointAt` the menu's line above or below. In a box the point is at
the box's right edge, past its words; when the box of the line the keys reached opens, the pointer is moved at once into the
box's top corner, above its first row (as the original's own keys move it), so the hand covers no word. Reported by
senner007 ([#15](https://github.com/Arkana-Mechanika-Studios/darklands-restoration/issues/15)), fix by senner007. On a host that cannot move
the pointer those Up / Down do nothing (the digits still choose: the click is at the line).

Walking on, a comfort feature of the Interface switch ([SETTINGS.md](SETTINGS.md), "The Interface switch"), is built on them too:
after a direction tapped twice or pressed with Shift, each pass of the overland map in which the player gives nothing of his own
(no key waiting, no button, no direction held) is given `PressKey(direction)`, which takes the same case of the map's key handler
as a typed key. Any key or click of the player's stops it and is carried out as ever.

## Game commands (1.1)

Below the player commands, the screens change the game only through the rules: `Darklands.Simulation.GameCommands` (`Lead`,
`SetDifficulty`, `ToggleSaintlyChanges`) and the rule functions the list screens already call (`Trading`, `LootSharing`, `Storing`,
`Inventory`, `BrewingBench.GiveBack`, ...). A screen keeps the original's own test before the command: the five places that change the
leader test five different things (an able member, a present one, none), so the command tests nothing itself. The architecture rule
`ViewsDoNotWriteTheGameModel` lists the screens that still write the model inline.

## Screens on the layer (1.0)

| Screen | Intents | Notes |
| --- | --- | --- |
| A card's option menu (`CardScreen.Select`: every city, shop and event menu) | all five | `CommandTargets` = the main list, or the box while one is up |
| A card's wait after a text (`CardScreen.WaitToContinue`) | `Confirm`, `PressOnPortraits`, `PressAt` | |

Every other screen that reads through `GameUi.Poll` takes player commands already (they are a key or a click there too), but reads
its actions without named intents. Loops that read the keyboard or the button themselves (`PollWithoutBar`, `PollKeyOnly`,
`ReadKey`, the battle screen's own mouse tests, the driver's release count) do not take commands yet; a command waits until a
`Poll` loop comes. The battle screen comes last (PLAN-1.0).

## Known gaps

- A commanded click is a press and its release in one pass: the host's buttons never show it. Loops that test the held button
  themselves (`WaitForButtonRelease` returns at once, the battle screen, the button held on the map) do not see it; such a click
  is lost, no impossible action is made. During a commanded pass the host's buttons are not sampled: a hand pressing at the same
  moment is seen one pass later.
- A `Poll` loop that keeps only part of what it reads (a timed wait or a film that ends on a key, `WaitForKey`) uses up a click
  or pointer move queued for the next screen, as it loses a player's click there. A script waits for the screen it means
  (e.g. `CommandTargets` set) before it queues.
- `ClickAt` and `PointAt` points off the screen are taken to its nearest edge (0..319, 0..199), as the hosts keep a real pointer.
- A host that cannot move its pointer (`IInput.MovePointer` ignored) keeps its own pointer after a commanded click; the SDL and
  headless hosts move it.

The architecture test (docs/ARCHITECTURE-RULES.md) keeps the views on the path: they read the host only through `GameUi`.
