# Battle figures of a mod

A mod can draw an enemy type anew for the battles: the figures a band of that type walks, fights and dies with. Only the
pictures change. The type fights exactly as before: its steps, its size on the battlefield, its blows and the number of
frames of every move stay the game's, so a redrawn type wins and loses as the game's does.

This page is for artists. A mod's other content is in [MODS.md](../MODS.md); the new enemy types a mod adds are in
[MODS.md, New enemy types](../MODS.md#new-enemy-types).

## Which types

* **A new type of the mod.** A new enemy type copies a game type, its base, and at first looks like it. Its figures make it
  look like itself.
* **A type of the game.** A mod can also redraw one of the game's 82 types, the way a picture pack redraws a picture. The
  battle draws by **kind** (the sheets a type fights with), and several of the game's types share one kind: the Bandit's
  figures are also those of the Brigand, the Madman, the Pirate and others. The Workshop and the mod check name the types
  a figure also redraws.
* **Not the party.** The party's figures stay the game's in this version.

When two mods redraw the same kind, the later one in the load order is drawn, and the mod check says so.

## The folder

```
my-mod/
  mod.json
  figures/
    enemy-7/          the game's type 7 (the Bandit), and every type of its kind
      WKSW.png
      CBSW.png
      DY.png
    road-robbers/     the mod's own new type wayside-shrine:road-robbers (its name after the mod's id)
      WKSW.png
```

`figures/` counts as the `pictures` kind of `mod.json`. A folder is named `enemy-N` for the game's type N, or by the name
of one of the mod's own new types (the part of its id after the colon).

In a folder, one PNG per animation of the type. Its name is the name of the game's animation file without the type's
picture code: `WK` (walking) or `CB` (fighting) followed by the letters of the weapon the figure holds (`SW` a sword,
`CL` a club and so on), and `DY` for dying. A type has the animations of the weapons it may carry. An animation the mod
leaves out stays the game's, so a mod may redraw only the walk, or only the dying.

## The picture

Each PNG is a grid: a row for each of the eight directions the figure faces (from the top: back view, back right, right,
front right, towards you, front left, left, back left), and a column for each frame of the move, as many frames as the
game's animation has. Every cell is as large as the game's largest frame of the animation; a frame keeps to the width the
game gives its direction, and a pixel past it is refused.

* **Colours.** The battle is drawn in the game's 256 colours. Use a palette PNG with the game's palette (the templates
  have it): every pixel is drawn in the colour of its index. Colour 0 is transparent and colour 5 is the shadow. The 16
  colours of the type's colour scheme (from 32, 48 or 64 on, as in the templates) are those that change between the
  variants of a kind, so a figure drawn in them looks as different between variants as the game's does. Any other PNG is
  drawn in the nearest of the battle's colours (a pixel at least half transparent is transparent).
* **Size.** Exactly the game's size: the game draws its battle at 320x200 pixels, and a figure is a few dozen pixels tall.

## The Workshop

On the Records page, *Enemy types*, every type shows **Battle figures**: its animations, each with its size and whether
the mod draws it (*the game's*, *the mod's*, or why the mod's is not drawn). **Write the templates** writes the game's own
frames of the type into the mod's folder, one PNG per animation, in the battle's colours: the grid to draw over. A PNG
already there is never overwritten. *Fight a band* starts a battle against the type, drawn with the mod's figures.

**The templates are the game's art.** They are a starting point on your computer, not something to share: draw over every
one you keep, and delete the others. As long as a PNG is still the game's own frames, the Workshop and the mod check say
so.

## The mod check

The mod check (the launcher's Mods tab, the Workshop's *Check*, `--check-mod`) names what will not be drawn as you made
it: a folder that names no type, a PNG that names no animation of the type, a PNG of another size or with a pixel outside
a direction's width, a PNG that is the game's own figure unchanged, and another mod that draws over the same kind. None of
these leaves the mod out: where a figure is not drawn, the game's is.

## What a figure cannot do (yet)

Figures with frames, steps or sizes of their own, the party's figures, and battle sprites other than the fighters' (the
battlefield, the missiles) come with a later version.
