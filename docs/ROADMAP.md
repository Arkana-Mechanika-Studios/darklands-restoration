# Roadmap after 1.0

Version 1.0 was the first release of the faithful game: Darklands 483.07 rebuilt in C#, every rule checked against the
original program. This page says what comes after it and in what order. It gives no dates: releases ship when they are
ready. How work is proposed, decided and reviewed is in `docs/GOVERNANCE.md`; how to take part is in `CONTRIBUTING.md`.

## The promise that does not change

- **The original stays the reference.** The original program is the reference. The Original rule set is the faithful game,
  checked against the original in every release; tag v1.0 records its first release. Where our game is found to differ
  from the original (our mistake), the fix goes into Original, and so into every rule set, and the release's notes list it.
  The original's own bugs stay in Original and are fixed in Fixed. Nothing below may make Original less faithful.
- **Everything new is a switch.** Every departure from the original has an id, and the original path stays beside it.
- **Presets** gather the switches into the games players choose between:
  - **Original**: the original game, its bugs included (only bugs that damage saved games, and plain display glitches, are
    fixed in every preset). It is the reference for checking and for purists. (Not the Interface switch's Classic, which is
    about how orders are given.)
  - **Fixed**: the original content with the original game's bugs fixed. It is meant to become the default.
  - **Restored**: Fixed, plus content the original game holds but never uses and what its designers meant to do.
  - **Custom**: any choice of switches.
- **Saved games stay compatible with the original** wherever the rule set allows it, and each save records the rules it
  was played with.

## Tracks

The work is organised in ten tracks. Each has its own goal, its own standard of evidence and its own entry points;
`CONTRIBUTING.md` (section 3) describes each one for contributors, and the issue labels use the same names.

| Track | Goal |
|---|---|
| Faithfulness | Keep the original game exact: the checks against the original, the registers of differences, bugs and unused code. |
| Engine structure | Separate the game's rules from its screens, text, data and rules settings, so the tracks below can build on it. |
| Original bug fixing | The Fixed rule set: each bug of the original reproduced, registered with an id, then fixed behind its own switch. |
| Restoration and research | The Restored preset: content made or meant by the designers, each item with its sources; the history of the game. |
| Localisation | The game, its card texts included, in other languages, with fonts that fit. |
| Interface and features | An in-game settings screen, quality-of-life options and new screens, never changing what the game decides. |
| Graphics, sound and fonts | Optional new art, sound, music and sharper fonts; the original pixels stay the reference picture. |
| Modding | A mod format, the Workshop, and tools to make mods: pictures, sounds, texts, items, cards, rules, maps and screens. |
| Platforms | Linux, macOS, handheld PCs; packaging; finding the player's game files. |
| Testing and documentation | Playtesting and problem reports; the manual of the restoration's own features and switches, the FAQ, the website. |

## Releases

### 1.0 and 1.0.x: the faithful game
The faithful game, and then only fixes where it differed from the original. No new switches.

### 1.1: localisation
The game made translatable, with the rules of 1.0 (shipped, with the patches 1.1.1 to 1.1.5):

- **language packs** that change every word the game writes (card texts, screens, the names of items, places and saints,
  battle messages), in Latin, Greek and Cyrillic letters and in Chinese, Japanese and Korean;
- **font packs**: pixel fonts in the game's style, and sharp TrueType fonts (the HD fonts pack for English);
- the **Interface** switch: **Comfort**, the default, changes how orders are given and never what the game decides;
  **Classic** is the 1992 interface;
- the **Darklands Workshop**, a separate download in beta: the translators' editor, with the game's own check and short
  sample packs.

### 1.2: Fixed, Restored and the Workshop
The rules become a choice:

- the **rules presets** Original, Fixed (the default for new games) and Restored, each fix and restoration a switch of
  the rule table, and a saved game that keeps its rules inside the `.SAV`, which the original game still loads
  (`docs/ORIGINAL-VS-FIXED.md`, `docs/FIXED.md`, `docs/RESTORED.md`);
- the **first fixed rules** and the **first restorations**: neither is complete yet, and both grow in later versions;
- an **in-game settings screen** (Alt-T), more Comfort conveniences, and input recording in problem reports;
- more of the game's texts for language packs, and pixel fonts on a grid for Chinese, Japanese and Korean;
- a new **Workshop** beta with the **Cards page**: the game's cards and their links as a graph, played from any card.

### 1.2.x: patches
They ship as each is ready, the rules of every preset checked against the original as in every release:

- the battle engine restructured, checked against the original after every change, and then the battle fixes (among them
  the party-split bugs);
- the remaining sets of fixes of the original's bugs, set by set;
- fixes for the problems players report; restorations that need only wiring may come here too, one by one.

### 1.3: mods
The mod system and its tools, built so that the mod format is fixed only once:

- the mod specification, after a community review of the draft (`docs/modding/SPEC-DRAFT.md`);
- the parts of the engine mods need: game data as data, cards described as data, the world's structure, and a registry
  of screens;
- one mod format and its loader: today's picture, sound, language and font packs become mods, with a checker that
  explains every problem, packing, and one Mods row in the launcher; the **Custom** preset for a game whose switches
  differ from its preset;
- **Workshop editors** for each kind of mod, each with a sample mod, showing its change in the running game;
- a **developer mode** in the game (an inspector that names what is under the cursor, live reload).

### Later
What the mods show is missing; more of Restored as each item is researched; more platforms as they become ready
(Linux and the Steam Deck are experimental today).

## What you can do now

- **Play 1.2 and report** anything that seems wrong or differs from the original (Ctrl+F12 in the game packs a report,
  with a recording of what you did).
- **Choose your rules** and tell us about the fixes and restorations: `docs/FIXED.md`, `docs/RESTORED.md`.
- **Read the mod specification draft** and tell us what you think.
- **Research**: what the designers meant, what the manual and the hint book say that the game does not do, the history
  behind places, saints and alchemy.
- **Translators**: the Workshop is ready for you (`docs/LOCALISATION.md`); say on Discord which language you are working
  on.
- **Artists and musicians**: picture and sound packs already work (`docs/PACKS.md`), and so do font packs.
