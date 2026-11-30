<!-- DRAFT for the website (branch main of the website folder). Not committed. Two pieces: 1. the card line for content/news/_index.md, 2. the post content/news/1.2.0-released.md.
     The date of the post and of the card must be in the PAST when the site is built (a noon date was skipped once): use the release morning, e.g. 06:00 local. -->

## 1. The card, first line inside {{< cards >}} of content/news/_index.md (newest on top)

{{< card link="1.2.0-released" title="Darklands Restoration Project 1.2 is out" icon="sparkles" subtitle="[DATE: Month D], 2026. Version 1.2: choose Original, Fixed or Restored rules, a settings screen in the game (Alt-T), more Comfort, more of the game's texts for language packs, and a new Darklands Workshop beta." >}}

## 2. The post: content/news/1.2.0-released.md

---
title: "Darklands Restoration Project 1.2 is out"
params:
  images:
    - [FILL: /images/1.2.0/settings-screen.png]
description: "Darklands Restoration 1.2: the Fixed rules, the Original rules, a settings screen in the game, more Comfort, translation work and a new Workshop beta."
summary: "Version 1.2 lets you play the 1992 rules or the Fixed ones, adds a settings screen in the game, and gives the Workshop beta a new version."
date: [FILL: 2026-12-DDT06:00:00+01:00, a past date]
draft: false
tags: ["Darklands", "release", "rules", "workshop"]
width: wide
---

**Darklands Restoration 1.2** is out. It lets you choose the rules you play, and it mends a few places where the 1992 game did not do what its own texts say. Your saved games and settings carry over. Fixed and Restored are work in progress: Fixed does not mend every difference yet, and Restored holds four of the restorations on our list. More will follow in later versions.

<div class="drp-hero-buttons">
  <a href="/download/" class="drp-btn drp-btn-primary">Download 1.2</a>
  <a href="[FILL: Workshop release link]" class="drp-btn drp-btn-outline" target="_blank" rel="noopener noreferrer">The Workshop (beta) ↗</a>
  <a href="https://github.com/Arkana-Mechanika-Studios/darklands-restoration/releases/tag/v1.2.0" class="drp-btn drp-btn-outline" target="_blank" rel="noopener noreferrer">Release on GitHub ↗</a>
</div>

You need your own copy of Darklands (for example the GOG or Steam release, the English version 483.07). Nothing from the game is included.

## Original, Fixed or Restored

- **Original** is the 1992 game as it plays, bugs included, with only the damage to saved games and plain drawing glitches mended.
- **Fixed**, the default for new games, mends the bugs that change what the game decides. Ironarm and then Essence of Grace no longer pull a boosted Strength back down. Potions and saints last about a day, as the manual says, instead of for good. St. Edward charges a true quarter of a large purse. Your horses count when you try to outrun wolves.
- **Every fix has its entry** in [the list of fixes](/docs/fixed/) [FILL: URL]: what was wrong, what happens now, how you would notice it, and pictures where it shows.
- **A saved game keeps the rules it was started with.** Older saves load as Original.

Read [Original, Fixed and Restored](/docs/original-vs-fixed/) [FILL: URL] for what each is for, what a save records and how to switch (the launcher's Advanced tab, **Alt-T** in the game, or `--rules`).

## A settings screen in the game

Press **Alt-T**, or choose **Settings** at the end of the Game menu. The picture, the window, full screen, the interface, the rules, the language and fonts, and the sound are there, drawn in the game's own style, and the game stands still while it is open.

## The Comfort interface

Walking on the map can be steered with the direction keys. F1 to F5 open the members' sheets where you trade and on the loot page. An asterisk marks the items a member wears, so a quick key does not sell them unseen. Card menus no longer put the pointer over the line you are choosing, and Shift with an arrow in a battle only scrolls. Several of these came from players' reports on GitHub. Classic keeps the 1992 way for each.

## For translators

The docks, the traders' titles, the names the cards make up and the burnt ship's saint are now in a language pack's words. Pixel fonts for Chinese, Japanese and Korean packs now fit the shops' page and the character sheet: a pack says how far apart its rows are and can move whole columns. The Darklands Workshop gets a new beta [FILL: version], still a beta: its Cards page shows how the game's cards connect and lets you play a card or a branch in the game, and builds its database on your machine from your own copy of Darklands.

## Restored

A third choice, **Restored**, is Fixed plus four things the 1992 game holds in its files but never lets you reach: a physician's second door, weapons training with the city guard, the clothmakers' guild selling by day, and the rescue from a city's prison. Each has a page with how to find it and pictures from play.

Thank you to everyone who reported something on GitHub or the Discord. All [FILL: N] recorded battles and whole-game sessions were replayed against this build and agree with the original; the testers' exact mode still plays exactly as the original.
