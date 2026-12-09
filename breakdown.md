# Breakdown

How the hand-made visuals and systems in this project work, and the tricks behind them.
Each section names the files involved, so you can jump straight to the code.

- [1. Pixel font](#1-pixel-font) - `PixelFont.cs`
- [2. Pixel text on a Canvas](#2-pixel-text-on-a-canvas) - `PixelText.cs`
- [3. Inventory UI pixel art](#3-inventory-ui-pixel-art) - `InventoryPixelArt.cs`, `InventoryHUD.cs`
- [4. Pickup prompt](#4-pickup-prompt) - `PickupItem.cs`, `InteractPrompt.cs`
- [5. Letter burn animation](#5-letter-burn-animation) - `LetterBurn.cs`, `ClueMinigame.cs`
- [5b. The potion hunt on the island](#5b-the-potion-hunt-on-the-island) - `ClueMinigame.cs`, `ClueMap.cs`, `ClueMapArt.cs`
- [5c. Cursive clue writing itself](#5c-cursive-clue-writing-itself) - `CursiveWriter.cs`
- [6. Night sky](#6-night-sky) - `Materials/NightSkySkybox.shader`
- [7. Lighting the sprite player](#7-lighting-the-sprite-player) - `SpriteLightTint.cs`
- [8. Fixing the map on import](#8-fixing-the-map-on-import) - `Editor/IslandLampLights.cs`
- [8c. Glowing windows](#8c-glowing-windows) - `WindowLamp.cs`, `WindowGlow.cs`, `Materials/WindowLightRays.shader`
- [9. Fixing the FBX itself](#9-fixing-the-fbx-itself) - one-off scripts
- [10. Title screen](#10-title-screen) - `TitleScreen.cs`, `PixelButton.cs`, `OpeningVoyage.cs`
- [11. Talking to the gravestone](#11-talking-to-the-gravestone) - `TalkInteractable.cs`, `InteractPrompt.cs`
- [12. Dig site skill checks](#12-dig-site-skill-checks) - `DigSite.cs`, `DigSparkles.cs`, `Interactables.cs`
- [15. Dolphin statue letter puzzle](#15-dolphin-statue-letter-puzzle) - `DolphinWordPuzzle.cs`
- [16. The magician's lantern](#16-the-magicians-lantern) - `PlayerLantern.cs`, `MagicianEncounter.cs`
- [17. The alchemist's letter](#17-the-alchemists-letter) - `AlchemistEncounter.cs`
- [18. Antelope comes out of his door](#18-antelope-comes-out-of-his-door) - `CachudCallout.cs`, `CachudDoorway.cs`
- [19. Door beacons](#19-door-beacons) - `DoorBeacon.cs`
- [20. Night mood: hard light for a murder mystery](#20-night-mood-hard-light-for-a-murder-mystery) - `LampGlow.cs`, `SampleSceneProfile.asset`
- [21. Island terrain, rock shore and foliage](#21-island-terrain-rock-shore-and-foliage) - `Editor/IslandTerrain.cs`, `Editor/IslandScenery.cs`
- [22. The story, the dialogue box and Orca](#22-the-story-the-dialogue-box-and-orca) - `Dialogue.cs`, `StoryDirector.cs`, `OrcaSpirit.cs`, `WandSpell.cs`
- [23. Wind: falling leaves, flying petals, swaying plants](#23-wind-falling-leaves-flying-petals-swaying-plants) - `IslandWind.cs`
- [24. The lighthouse's final game: spirits and lightning](#24-the-lighthouses-final-game-spirits-and-lightning) - `LighthouseMouseTrap.cs`, `MouseTrapLightning.cs`, `MouseTrapWalls.cs`
- [25. The final game in two stages: the spirits' powers and the sea](#25-the-final-game-in-two-stages-the-spirits-powers-and-the-sea) - `LighthouseMouseTrap.cs`, `MouseTrapBoard.cs`, `MouseTrapSea.cs`, `MouseTrapMarks.cs`
- [26. End credits](#26-end-credits) - `EndCredits.cs`, `TitleBanner.cs`
- [27. Controls: mouse + keys](#27-controls-mouse--keys) - `ControlSettings.cs`, `CameraFollow.cs`, `ShellMinigame.cs`, `WorldHatStage.cs`, `DolphinWordPuzzle.cs`
- [28. Menus and settings](#28-menus-and-settings) - `SettingsPanel.cs`, `TitleScreen.cs`, `PauseMenu.cs`
- [29. The final game's music](#29-the-final-games-music) - `MouseTrapMusic.cs`, `Editor/MusicImport.cs`
- [30. The final game's third stage: the fog](#30-the-final-games-third-stage-the-fog) - `LighthouseMouseTrap.cs`, `MouseTrapDark.cs`, `MouseTrapFog.cs`
- [31. The game's music](#31-the-games-music) - `GameMusic.cs`, `MusicSetting.cs`, `Editor/MusicImport.cs`
- [32. Ollie: the third draft of the story](#32-ollie-the-third-draft-of-the-story) - `StoryScript.cs`, `OpeningPhoneCall.cs`, `StatueOllie.cs`, `RiddleCard.cs`, `OllieVanish.cs`, `OrbMagic.cs`
- [33. Sound effects and the island's ambience](#33-sound-effects-and-the-islands-ambience) - `GameSfx.cs`, `IslandAmbience.cs`
- [34. The boat's sail and foam, the lantern, the jump](#34-the-boats-sail-and-foam-the-lantern-the-jump) - `BoatSail.cs`, `BoatWake.cs`, `PlayerLantern.cs`, `PlayerController.cs`
- [Shared rules for crisp pixel art](#shared-rules-for-crisp-pixel-art)

---

## 1. Pixel font

**File:** `Assets/PixelFont.cs`

A bitmap font: every character is drawn by hand as a tiny grid, all characters are
packed into one texture, and text is drawn as one small textured rectangle per letter.

### Glyphs are strings in code

```csharp
{ 'A', new[] { ".#.", "#.#", "###", "#.#", "#.#" } },
{ 'g', new[] { "...", ".##", "#.#", "#.#", ".##", "..#", "##." } },
```

- One string per pixel row, top to bottom. `#` is ink, `.` is empty.
- **Height:** the grid is 7 rows. Capitals and digits use the top 5 (`CapHeight = 5`);
  descenders (g j p q y , ;) drop into rows 6-7. Shorter glyphs are padded with blank rows.
- **Width:** the string length is the glyph width, so the font is proportional
  (`i` is 1 wide, `M` is 5, most letters 3).
- **Spacing:** 1 pixel between letters (`Spacing`), 8 pixels between lines (`LineHeight`).
- Any missing character draws as `?`.

Why strings: no image file to manage, every pixel is visible and editable in a diff,
and adding a character is one line.

### Packing the atlas (`EnsureAtlas`)

On first use, all glyphs are written side by side into one texture 7 pixels tall:

1. Walk every glyph, writing a white, opaque pixel for each `#`.
2. Leave a 1-pixel gap between glyphs so neighbours never bleed into each other.
3. Remember each character's slice (`RectInt` x, width) in a lookup table.
4. **Flip rows** while writing: textures count rows from the bottom, the glyph strings
   are written top-down.
5. **Point filtering**, so scaling never blurs a pixel.
6. Ink is white so it can be tinted to any colour when drawn (`GUI.color` / vertex colour).
7. `HideAndDontSave` and `Apply(false, true)` - no mipmaps, CPU copy released.

### Drawing

- Move a pen left to right; for each character draw a rectangle the glyph's size using
  only its atlas slice (`GUI.DrawTextureWithTexCoords`), advance by width + 1.
- `\n` returns the pen to the line start and moves down `LineHeight`.
- **Shadow:** draw the same text 1 pixel down-right in the shadow colour first.
- **Two APIs:** `Draw(x, y, ...)` works in GUI units under whatever `GUI.matrix` is set
  (used inside the inventory grid); `Draw(Vector2 screenPos, text, pixelSize, ...)`
  sets up a whole-number scale matrix itself for plain screen-space use.
- Only draws on `EventType.Repaint`, so IMGUI's layout passes cost nothing.

### Layout helpers

- `Measure(text)` - widest line in font pixels (sum of widths + gaps, minus the trailing gap).
- `MeasureHeight(text)` - `(lines - 1) * LineHeight + Height`.
- `Wrap(text, maxWidth)` - greedy word wrap at spaces and existing newlines.
- `GetGlyph(c)` / `GetRows(c)` - atlas slice or raw rows, for code that draws glyphs itself
  (`PixelText`, `LetterBurn`).

---

## 2. Pixel text on a Canvas

**File:** `Assets/PixelText.cs`

A drop-in replacement for `UnityEngine.UI.Text` that draws `PixelFont` on any uGUI Canvas.

- **It's a `MaskableGraphic` that builds its own mesh.** `OnPopulateMesh` emits one quad
  (two triangles) per glyph, plus a second set for the shadow, all using `PixelFont.Atlas`
  as `mainTexture`. One draw call for the whole label.
- **Font size is cap height** in canvas units, not points.
- **Pixel-perfect size:** the size of one font pixel is
  `round(fontSize / CapHeight * canvas.scaleFactor) / canvas.scaleFactor` - always a whole
  number of *screen* pixels, so glyphs never get uneven columns.
- **Pixel-perfect position:** each line's origin goes through `Snap()`, which converts the
  point to the root canvas, rounds it to the screen-pixel grid, and converts back.
- **Rebuild on resize:** `Update` watches `canvas.scaleFactor` and dirties the mesh when it
  changes, because window resizes don't always trigger a graphic rebuild.
- **Key highlighting:** with `highlightBrackets` on, characters between `[` and `]` use
  `keyColor`, so `[ESC] CLOSE` gets a gold key and a plain label with one string.
- Alignment is read from `TextAnchor` (all nine positions), lines are centred/left/right
  per line.

---

## 3. Inventory UI pixel art

**Files:** `Assets/InventoryPixelArt.cs`, `Assets/InventoryHUD.cs`

### Art as palette-indexed text

The same idea as the font, but with colour: a palette maps characters to colours, and each
piece of art is an array of strings.

```csharp
{ 'K', new Color32(26, 15, 10, 255) },    // outline
{ 'W', new Color32(92, 58, 33, 255) },    // wood
{ 's', new Color32(168, 172, 180, 255) }, // iron highlight
{ '.', new Color32(0, 0, 0, 0) },         // transparent
```

```
".KKKKKKKKKKKKKKKKKK.",
"KssiKHHHHHHHHHHKssiK",   iron stud, light wood edge, iron stud
"KHLWKBbbbbbbbbbKLWDK",   wood side, dark well, wood side
```

- **Pieces:** `Slot` (wood frame, iron studs), `SlotFilled` (gold studs, warmer well),
  `Banner` (parchment scroll).
- **Shading is in the letters:** top/left edges use lighter wood (`H`, `L`), bottom/right use
  darker (`W`, `D`), so everything reads as lit from the top-left. Corners use
  three-tone studs (`s`/`i`/`I` or `y`/`g`/`G`) for a bevel.
- **Rounded look for free:** the frame's corners are `.` (transparent), which knocks off one
  pixel and softens the silhouette.
- **Typos are loud:** a character missing from the palette becomes bright magenta.
- `Build(rows, name)` turns a map into a point-filtered, sRGB texture (flipping rows), lazily,
  once.

### 9-slice

Each texture comes with a `RectOffset` border (e.g. `SlotBorder = (6, 5, 6, 5)`). Drawn
through a `GUIStyle` with that border, Unity keeps the corners exactly as drawn, repeats
the edges and stretches the centre. That's how one 20x20 slot drawing becomes a 32x26 slot,
and how the banner widens to fit any title without distorting its rolled ends.

### Drawing on an art-pixel grid

`InventoryHUD.OnGUI` sets

```csharp
GUI.matrix = Matrix4x4.TRS(panelTopLeft, Quaternion.identity, new Vector3(p, p, 1));
```

where `p` is a **whole number** (`pixelSize * UIScale()`, rounded; 3 at 720p). After that,
one GUI unit is one art pixel, so every layout number is in art pixels (slot 32x26, gap 2)
and every art pixel lands on an exact `p x p` block of screen pixels.
The panel origin is rounded to whole screen pixels first.

Per frame, in order: slot frames, the item's own sprite fitted into the well
(`DrawTextureWithTexCoords` with the sprite's texture rect), gold slot number, item name wrapped
to two lines under the slot. Fading is just `GUI.color.a`. There is no "INVENTORY x/5" banner.

**Elastic row:** only `VisibleSlots` show - one per item carried, at least one, at most
`SlotCount` (5) - so a new game shows just the lantern's slot. A float `grown` eases towards that
count at one slot per `SlideDuration`, and each slot's slide-out is capped by `grown - i`: a slot
for a new pickup slides out of the backpack after the others, and an emptied one tucks back in.
`PanelRect`, `SlotAt` and the hover-to-keep-open area all use the visible count.

A selected item (`InventorySystem.IsInUse`: the lantern held up, the clue letter held) draws
exactly like any other slot: no lift, no gold rim, no light-yellow halo. It only keeps the bar open.

---

## 4. Pickup prompt

**Files:** `Assets/PickupItem.cs`, drawing shared with talkable objects in `Assets/InteractPrompt.cs`

- **The drifting bug:** `WorldToScreenPoint` measures y from the *bottom* of the screen,
  IMGUI from the *top*. Mixing them made the prompt climb as you walked closer. Fix:
  `Screen.height - screenPos.y`.
- **Stable anchor:** the prompt projects a fixed point - the top of the sprite's bounds
  measured once at rest (`anchorHeight`) above `restPosition` - not the live transform, so
  it doesn't follow the bob.
- **Constant gap:** the offset above the item is in screen pixels (scaled by UI scale), so it
  looks the same at any distance.
- **Two runs, one string feel:** `[E]` (gold) and ` PICK UP` (parchment) are drawn as two
  `PixelFont.Draw` calls; the second is offset by `Measure("[E]") + Spacing` so they join
  exactly.
- **Fade:** `promptAlpha` moves toward 0/1 each frame and is shaped with smoothstep
  (`a*a*(3-2a)`).
- **Bob:** `restPosition + up * sin(t * speed * 2pi + randomPhase) * height`. The random phase
  keeps several items from bobbing in sync.

---

## 5. Letter burn animation

**Files:** `Assets/LetterBurn.cs`, `Assets/ClueMinigame.cs`

Plays on the held clue letter when the potion hunt runs out of steps or is restarted with `R`
(two random fires near the bottom, no headline; see 5b). The letter burns away, the hunt is
cleared while it's ash, and the letter re-forms showing the cleared map.

### Flatten the UI into one bitmap (`Capture`)

The letter is many UI objects: paper sprite, board texture, 84 border tiles, swatches,
`PixelText` labels. To burn them as one sheet, they're flattened into a single `Color32[]`
at the paper sprite's own resolution (384x240):

- **Walk every active `Graphic`** under the surface in hierarchy order (parents before
  children = back to front), and composite each into the buffer:
  - `RawImage` / `Image` with a sprite - read the texture back (below) and blend it in.
  - `Image` without a sprite - fill its rect with its colour (the colour swatches).
  - `PixelText` - re-rasterise the text with `PixelFont.GetRows`, using the same layout maths
    as `PixelText` itself (cap-height sizing, alignment, bracket colours, shadow), at the
    bitmap's resolution.
- **Where things go:** `GetWorldCorners` -> surface local space -> bitmap pixels. Generic, so
  any new element added to the letter is captured automatically.
- **Reading any texture back without Read/Write:** `Graphics.Blit` the texture (with the
  sprite's UV rect as scale/offset) into a temporary sRGB `RenderTexture` at the target
  size, then `ReadPixels` + `GetPixels32`. This works on textures that aren't CPU-readable
  and downsamples them in the same step. Results are cached per capture by
  `(texture, uv, width, height)`, so the 84 border tiles cost only a handful of readbacks.

### Swap the real UI for the bitmap

- A `RawImage` overlay ("Burn") stretched over the surface shows a point-filtered texture of
  the buffer.
- The real children are hidden with a `CanvasGroup` at alpha 0 - **not** `SetActive(false)`.
  That matters: the game's own `Redraw()` toggles objects active/inactive, and the second
  capture reads `activeInHierarchy` to know what the new state shows. Alpha leaves all of
  that untouched.

### Timelines instead of simulation

Everything is driven by a per-cell **"when"** value in 0..1, computed once:

- **Cells:** the bitmap is animated in 2x2-pixel cells (`Cell = 2`) for a chunky, hand-made
  look while the letter art underneath stays full resolution.
- **Burn order:** distance to the nearer of two random ignition points near the bottom,
  plus noise, normalised to 0..1. The noise is what makes the flame front ragged instead of
  two perfect circles.
- **Rebuild order:** distance to the nearest edge (so edges re-form first and it closes in on
  the middle), plus a little noise.
- **Noise:** two octaves of smooth value noise from an integer hash - no textures, no
  `Random` state, cheap per cell.

Global progress runs 0 -> `1 + Band`. A cell's local age is
`(progress - when) / Band`, so every cell lives through the same short sequence, just
offset in time, and the whole sheet is guaranteed done at the end.

### Burn look (per cell, by age)

| age | look |
|---|---|
| slightly below 0 | paper pulled toward scorch brown (squared, so it browns late and fast) |
| 0 - 1 | fire ramp: pale yellow, orange, flame orange, red, ember, char |
| above 1 | transparent (burnt away) |

- A random **flicker** (+0-12% age) per cell per frame makes the flames shimmer.
- Cells only burn where the original had paper (alpha > 16), so transparent margins
  never catch.
- **Embers:** cells at age 0.25-0.6 have a small chance to spawn an ember: rises 18-45 px/s,
  jitters sideways, lives 0.5-1.3 s, cools down the fire ramp and fades. Drawn on the same
  2x2 grid. Capped at 500.

### Rebuild look

- **Ash specks:** ~380 specks, each assigned a random paper cell of the *new* letter.
  Each starts 15-55 px away, waits, then eases in (smoothstep) to land exactly when its cell
  re-forms (`arrive = when * duration / (1 + Band)`). Colour warms from ash grey toward the
  seam colour as it flies. Visually, ash gathers where the paper is about to appear.
- **Glowing seam:** a re-forming cell is the new letter tinted toward warm orange, fading as
  its age goes 0 -> 1, so a soft glow line sweeps inward.

### Losing: fixed ignition and the flame headline

- `Play(midpoint, origin, headline)`. With an `origin` (0..1 on the letter) the burn order
  is the distance from that single point plus noise, so the fire fans out from the board's
  centre; `E`/`R` pass none and get two random fires near the bottom.
- **Flame text** ("OUT OF STEPS"): built from `PixelFont` capitals, each font pixel a 2x2
  cell block, centred on the origin and drawn on top of the burn.
  - **Three frames:** for every column of every letter, each frame gets 0-2 flame-tongue
    pixels above the top ink pixel; frames loop at 9 fps. Colours run white-hot at the
    bottom to red at the tongues, shifted per pixel per frame by a hash so it flickers.
  - **Random order, growing in:** letters are shuffled and their start times spread over
    the burn (0.1-1.0 s). Each letter has a random seed point inside its box; a pixel
    appears when a growing radius (0.35 s, smoothstep) passes its distance from the seed
    plus a little hash jitter for a ragged front. Newly grown pixels flash white.
  - Dark 1-cell outline drawn in a first pass so the text reads over fire and paper.
  - The pause after burning is 1.2 s when there's a headline (time to read it); during the
    rebuild the text crumbles away pixel by pixel (hash threshold over 0.4 s).

### Sequence and integration

1. `Play(midpoint)` captures the current letter, hides the real UI, starts **burn** (1.1 s).
2. **Pause** (0.3 s): only embers.
3. Run `midpoint` - `ClueMinigame` clears the hunt (potions, marks, trail) and, for `R`,
   starts a new one where the player stands, while the letter is invisible.
4. Capture again (now the new game), start **rebuild** (1 s).
5. Hide the overlay, restore `CanvasGroup` alpha.

- Input is ignored while `IsPlaying`; time uses `unscaledDeltaTime` (clamped to 50 ms so a
  hitch doesn't skip the animation).
- Closing the letter mid-animation calls `Cancel()`, which still runs the midpoint so the
  reset is never lost.
- Cost: ~23k cells and 92k pixels rewritten per frame on the CPU, plus one texture upload.
  The two captures do a few GPU readbacks each - a small one-off stall, invisible behind
  the animation.

---

## 5b. The potion hunt on the island

**Files:** `Assets/ClueMinigame.cs` (the hunt and the held letter), `Assets/ClueMap.cs`
(survey, routes, potion placement), `Assets/ClueMapArt.cs` (map art, potions, meshes),
`Assets/Resources/ClueMap/ClueGridLight.shader` (light walls and beams)

The clue letter used to open a 20x20 colour maze in the inspection view. Now the board is the
island: the letter holds a map of it, and the hunt is walked.

- **Holding the letter:** its inventory number (or a click on its slot, which gets the gold
  rim like the lantern) toggles `IsHeld`; `InventoryInspection` never opens it. The letter
  (`Letter_screen.png` with the map on it) covers about a fifth of the screen in the
  bottom-right corner and slides up from below it (ease-out cubic, 0.35 s). It ducks away
  while a conversation, the inspection view, the title or the pause menu is up, and comes back.
- **Surveying the island** (`ClueMap`): the ground block `IslandDemo:pCube1` is cut into
  `CellsAcross` (24) cells along its longer side, and each cell into 8 x 8 spots. Per spot: is
  there ground under it (`Collider.Raycast` on the ground only) - if not it's sea, or a pier
  when something flat sits just above sea level; what a ray from the sky meets first (trees,
  buildings and the sea by their names/parents, low wide surfaces are paths and slabs, the
  rest is "structure"); the height the player stands at; whether the player's capsule fits
  there; and whether the sky is open above it. Then, per pair of neighbouring spots, whether
  they're walkable between: height difference under 1 m and nothing hit by rays at 0.5 m and
  1.3 m (with `queriesHitBackfaces` on, so single-sided walls block too). The player's own
  collider is ignored. It runs 1500 spots a frame after the title screen closes (by then the
  opening's boat is moored and solid), about 30 frames in all.
  The survey only sees colliders, so every model on the island must have them: the alchemist's
  house (`building3.fbx`, its own model beside `IslanddemoV3.fbx`) imported without any, so it was
  missing from the map, walkable and open to potions, until its import got Generate Colliders on.
- **Steps are cells:** a 0-1 breadth-first search over the spots, free inside a cell and one
  step across a border, gives the fewest cells crossed between any two spots, walking round
  fences and houses.
- **Placing potions** (`PlanHunt`): candidates are spots reachable from the player, open to
  the sky, with a clear 2.2 x 1.7 x 2.2 m box above them and all eight neighbours walkable -
  so nothing spawns inside, under or against a structure. Five are picked farthest-first: each
  scores its distance (in cells) to the start and the potions so far, and one is drawn at
  random from those scoring at least 65% of the best, in a cell of its own and at least 4 cells
  from the rest (relaxed if the island runs out of room). They spread over the whole island.
- **Budget** (`ClueMap.BudgetFor`): a fair route plus a little for walking. The fair route is the
  nearest-potion-first one (what a player picking the closest potion each time walks), capped at
  15% (`FairShare`) over the best order (all 120 orders tried), so a poor nearest-first order isn't
  paid for; then 8% of the best (`WalkSlack`, at least 3) for crossing a border and back. Measured
  over 38 hunts on the island: best route 47 steps on average, nearest-first 50, the old budget
  (best + 25%) 60, the new one about 54. A semi-optimal route fits; a wandering one doesn't.
- **Playing:** `R` with the letter up starts a hunt where the player stands (refused off
  the ground, on the pier or in the sea). A cell only counts as left 0.6 m past its border, so
  walking along a line doesn't eat steps; crossing with no steps left burns the letter (see 5,
  no "OUT OF STEPS" headline) and the hunt is cleared, to start again anywhere. `R` mid-hunt
  burns and starts a new one. A potion is collected by walking within 1.3 m of it. The player
  walks 60% faster while a hunt is on (`PlayerController.SpeedMultiplier`).
- **On the island:** each potion is a billboard sprite of the flask art with a point light in
  its colour and a 9 m beam (two crossed additive cards). Light walls stand on every cell
  border over walkable land: one mesh of quads following the surveyed ground, brightest at
  the foot and fading upwards, faint (intensity 0.23). Only the borders round the player
  light: the shader works out from each fragment's position (and UV1, which way its border
  runs) which two cells it parts, and glows 100% on the four sides of the player's cell, 40% on
  the rest of the 3 x 3 cells round it, nothing beyond; a move to another cell cross-fades over
  0.25 s. They fade in with a hunt and out when it ends.
- **The map** (`ClueMapArt.DrawMap`, drawn once from the survey): up is world +x and right is
  world -z, as the island looks from above in the editor (pier at the bottom). Washes of sea
  (with wave dashes), grass, paths, the pier's planks, tree canopies, shingled roofs; ink on
  the coast and around houses and trees; the cells as a checkerboard with pen lines; the
  fountain and every lamp post as landmarks; an inked frame. Washes are slightly see-through
  so the paper shows. On top: potions and crosses for collected ones, a ring at the start, a
  crayon trail (rough dabs every half letter pixel, gaps where the paper's tooth misses) and a
  blinking "you are here" ring. Status line: steps left and potions found.
- **Finishing:** with all five, the letter comes up with a pulsing glow over `building3`.
  Talking to the alchemist then (`AlchemistEncounter`) plays placeholder lines and calls
  `Deliver()`: "Fell" is revealed to the word bank and, once the room closes, the letter comes
  up and writes it in cursive on a cleared patch (see 5c). Before that the door just says to
  keep looking.
- **Script reloads:** the survey, potions and pixel buffers are `[NonSerialized]` and
  rebuilt; a reload in Play mode surveys again.
- **Other NPCs wait** (`ClueMinigame.HuntUnderway`, `Assets/BusyNotice.cs`): from starting the hunt
  until the potions are handed to the alchemist (`Playing` and `Found`), the magician and Al
  Cachud won't start a conversation. E at them still works but only puts their `BusyLine`
  ("...you are busy. Come back later...") in the bottom speech panel for 3 s. There's no camera
  move, no door opening and no input lock, and being sent away doesn't count as the magician's
  visit (his windows stay dark). The twenty-one game hangs off Cachud's conversation, so it waits
  too. The alchemist, the gravestone, the dolphin statue and dig sites are unaffected. Once the
  hunt is delivered, or runs out of steps and goes back to `Idle`, everyone talks again.

---

## 5c. Cursive clue writing itself

**Files:** `Assets/CursiveWriter.cs`, `Assets/ClueMinigame.cs` (`ShowClue`), `Assets/ShellMinigame.cs`

When the alchemist finishes the potion hunt, "Fell" is written onto the clue letter in
cursive (the magician's letter writes its keyword the same way), stroke by stroke in real
writing order, with drops of ink flicking off the nib.

- **Glyphs are pen paths, not bitmaps.** Each glyph is a list of strokes (pen down ... pen
  up); each stroke is a list of *pieces*, each a Catmull-Rom spline through hand-placed
  points. A new piece starts a sharp corner (the bottom of an ascender loop in `k`/`h`)
  without lifting the pen. Units: baseline 0, x-height 1, ascenders ~1.95, descenders ~-0.85.
- **Joined words:** lowercase letters enter near (0, 0.18) and exit low on their right, so
  `JoinIn`/`JoinOut` letters are appended to one continuous stroke - a whole word is one
  pen movement. Capitals like F and T end their stroke; J joins on.
- **Correct stroke order:** i-dots are `Later` strokes, collected and written after the
  word, the way people actually dot their i's. F and T are bar, stem, (crossbar).
- **Broad-nib pen:** every ~0.35 texel along the path, a thin capsule is stamped along a
  fixed nib angle (35 deg). Moving along the nib gives hairlines, across it gives full
  width - the thick/thin contrast of calligraphy for free. Starts and ends taper
  (smoothstep over 1.5 nib widths) like pressure.
- **Ink buffer only grows:** coverage is max-blended into a byte buffer, so overlapping
  stamps never darken past solid ink; the frame is rebuilt from it each tick.
- **Animation:** constant pen speed chosen so the whole text takes ~4 s, a 0.14 s pause on
  each pen lift. Ink drops spawn at the tip (~220/s, 3-6 texel squares, some double size), shoot backwards/sideways from the
  motion, slow down, fall slightly and fade in 0.2-0.55 s; drawn as small square pixels.
- **Showing it:** a `RawImage` on the letter, sized from the layout's bounds. Writing plays
  when the letter comes up after the alchemist's room closes; rebuilding the letter later
  shows it finished (`Complete()`). The writer is `[NonSerialized]` and rebuilt on demand.
- **Adding letters:** only the glyphs the clues need exist (F J T e f h i k l r ,). Add
  more in `BuildGlyphs()`; missing characters log a warning and leave a gap.

---

## 6. Night sky

**Files:** `Assets/Materials/NightSkySkybox.shader`, `Assets/Materials/NightSky.hlsl`

Fully procedural skybox - no textures. The stars and aurora live in `NightSky.hlsl`
(`NightSkyLights(dir, t)`).

- **Gradient:** horizon -> zenith with `pow(up, 1 / sharpness)`, a darker colour below the
  horizon.
- **Stars without a texture:** the view direction is scaled into a 3D grid
  (`dir * density`); every cell hashes to "has a star or not", a jittered position, a
  brightness and a tint. Working in 3D around the viewer avoids the stretching you'd get
  at the poles with a 2D sky map.
- **Bright stars are rare:** brightness is `pow(random, 6)`, so most stars are faint and a
  few are bright - like a real sky.
- **No shimmer when turning:** star radius is clamped to at least ~1 screen pixel via
  `fwidth(p)`, with energy conserved (`size^2 / radius^2`), so stars stay steady instead of
  sparkling from aliasing.
- **Twinkle:** product of two sines at different speeds per star - irregular, never in sync.
- **Two star layers** at different densities add depth.
- **Aurora:** 16 samples up a thin vertical slab; each projects the view ray onto a plane
  at that height and reads ridged, domain-warped noise (`1 - |2n - 1|` raised to a high
  power gives thin curtains). Colour goes green at the bottom to violet at the top.
- **Fading in and out:** a slow large-scale noise mask makes patches come and go, times a
  "breathing" envelope (`_AuroraFadePeriod`) that never drops below `_AuroraMinVisibility`.
- Bright aurora slightly dims stars behind it, like real sky glow.

**Replacement pixel-art ocean** (`Assets/Materials/PixelWater.shader`,
`Assets/Materials/OceanWaterMat.mat`, `Assets/Materials/Water.png`): the scene's existing ocean
material now uses the supplied art directly, not the old procedural water shader. The water
is flat and unlit to preserve the image's palette, with no generated waves, reflections,
specular highlights or foam drawn over it. World-space X/Z tiling gives one 256-pixel tile
per 16 metres, independent of the imported mesh's UVs and scale. Point filtering keeps
pixels crisp up close, mipmaps stop distant shimmer, and repeat wrapping joins tiles.
`_TextureScroll` gently drifts the tile; scene fog still softens the distant horizon.

**An ocean without edges** (`Assets/FarOcean.cs`, `Assets/OceanHorizon.cs`, the horizon fade in
`PixelWater.shader`): the map's ocean is a square, and from the title's orbit its edges showed
against the sky.
- **Far ocean:** `Far Ocean` in SampleScene is Unity's built-in plane, scaled to 8 x 8 km, with
  the ocean's material. Its `FarOcean` component (`[ExecuteAlways]`, so it shows in the Scene
  view too) keeps it centred under the `ocean` object, 2 cm below it, and sized, and gives it the
  ocean's material. The water is tiled from world positions, so it carries straight on past the
  old edges. Where the two overlap the ocean itself wins on depth, and both draw the same water
  anyway. It has no collider and casts no shadows. On every scene load `OceanHorizon` refreshes
  it, or lays one (and logs it) in a scene that has an ocean but no far ocean. A first version
  only built it at runtime, and it didn't show up on the title screen.
- **Melting into the sky:** the water shader blends distant water into the night sky's own
  colour for that direction, between 45% and 85% of the camera's far plane (never nearer than
  150 m, so the water round the island stays water). The sky colour comes from the skybox's
  gradient (horizon to zenith, sinking to its ground colour below the horizon), which
  `OceanHorizon` passes in as `_Sky*` globals. Past 85% the water is exactly the colour the
  skybox draws beyond the far plane, so there's no line where the geometry stops. The far plane
  grows with the title's orbit, so the same shares work there and in play.

---

## 7. Lighting the sprite player

**File:** `Assets/SpriteLightTint.cs`

The player sprite is unlit, so it can't react to light by itself. This component estimates
the light reaching it and tints the sprite.

- **Samples:** three points on the body (feet, middle, head) from the `CharacterController`.
- **Same falloff as URP:** point/spot lights use inverse-square times URP's smooth window
  `(1 - (d^2/r^2)^2)^2`, so the estimate matches what the 3D scene shows. Spots add the cone
  factor.
- **Shadows:** for lights that cast shadows, a ray from each sample to the light. Only
  colliders whose renderers actually cast shadows count (cached per collider), so lamp heads,
  invisible walls and triggers don't make fake shade. Children are checked too, which is
  how the lamp poles' shadows-only copies count. Like URP, a renderer only blocks a light
  when its rendering layers overlap the light's `renderingLayerMask` (URP keeps that equal to
  the light's shadow layers), so lamp lights ignore the poles and the moon doesn't.
- **Soft edges:** each light contributes the *fraction* of samples that see it, so stepping
  half into a shadow gives half the light.
- **Exposure curve:** `1 - exp(-energy * exposure)` maps any amount of light into a brightness
  between `minBrightness` and `maxBrightness` without hard clipping.
- **Colour:** the sprite takes on a fraction (`lightColorTint`) of the incoming light's hue.
- **Smoothing:** exponential ease (`1 - exp(-dt / smoothTime * 3)`), frame-rate independent.
- Light list refreshes once a second instead of every frame.

---

## 8. Fixing the map on import

**File:** `Assets/Editor/IslandLampLights.cs` (an `AssetPostprocessor` on `IslanddemoV3.fbx`)

Changes made at import time live inside the imported model, so they survive re-exports from
Maya and follow the map into any scene.

- **Version bump to reimport:** `GetVersion()` is part of the import's identity; raising it
  makes Unity reimport the model with the new rules. Every change below bumped it.
- **`DependsOnSourceAsset(FoliageMatte.mat)`:** editing the material reimports the map, so
  its colour carries into all generated shades.
- **Lamp lights:** a `LampGlow` light (a wide spot aimed down, see 14) is added inside every `lampN/pCube1`, placed at
  the mesh's bounds centre. `LampGlow` owns the Light's settings (sodium orange, intensity 280,
  range 32, hard shadows - see 20. Night mood) and turns off shadows on the lamp head,
  otherwise the head would block its own light.
- **Glowing lamp heads:** the light sits inside the head, so the head's outer faces never
  catch it and stayed dark. Each head's own material slots (the panels; slots sharing a
  material with the pole/caps are the frame and stay) get `Materials/LampHeadGlow.mat`, a
  URP Lit material with HDR emission (warm, ~10x in linear) that the scene's bloom
  (threshold 1) turns into a halo. It's a project asset assigned directly, so tune the glow
  there with no reimport. The hand-placed `lamp5 (1)` copy in `SampleScene` points at it too.
- **Lamp poles - no shadow from their own lamp:** the light sits just above the pole's top,
  so the pole threw a disc of shade round its foot. Unity can't turn one caster off for one
  light, but URP filters shadow casters per light by **rendering layer**. So the pole's
  renderer stops casting and a hidden `ShadowsOnly` child with the same mesh casts instead,
  on rendering layer 8, "Lamp Pole Shadows" (`LampGlow.PoleShadowLayer`). `LampGlow` turns on
  Custom Shadow Layers for every lamp light with that layer left out; the scene's
  Directional Light (moon) has Custom Shadow Layers = Default + Lamp Pole Shadows, so poles
  still cast full-length moon shadows. The visible pole stays on Default so every light
  lights it. A light added later that should get pole shadows needs that layer in its shadow
  layers too.
- **Foliage materials:** every `pSphere` in `bigtrees`, `mediumtrees`, `shrubs`, `hedges`
  gets a leaf shade; every `pCylinder` in the tree groups gets a bark shade.
  - **Shades:** 8 copies of the matte template per colour, each shifted in HSV (hue,
    saturation, value jitter). A few shared materials instead of one per object keeps
    batching working.
  - **Stable choice:** FNV-1a hash of the name picks the shade - stable across sessions,
    unlike `string.GetHashCode`. Trees hash the tree's name (one tone per tree); shrubs and
    hedges hash name + index of each sphere (speckled bushes), because sphere names repeat.
- **Inverted normals (sidewalk not showing shadows, then black patches):** the sidewalk slab
  (`IslandDemo:pCube2`, renamed `IslandDemo:sideWalk` in SampleScene) came out of Maya with a mix
  of faces: most with normals facing opposite their triangle winding, some (the ramp along the
  south edge and other sections) correct. Faces still draw (culling uses winding), but lighting
  uses normals, so lights see the back of a flipped face: at night it renders pure black. The
  old fix voted per mesh and flipped all normals, which repaired the majority and broke the
  rest. `FixInvertedNormals` now works per vertex: it sums the area-weighted face directions
  (`Cross(b-a, c-a)`) of the triangles using each vertex and flips that vertex's normal and
  tangent when they disagree. Vertices that already agree stay as they are.
- **Transparent map material (dock's far sides showing through its top):** the FBX has one
  Maya material, `openPBR_shader1` (opacity 1, no transmission), on 96 objects including
  `IslandDemo:Dock` and its posts. Unity imports it as URP Transparent (premultiplied, queue 3000,
  no depth write), so triangles draw in mesh order, and on the L-shaped dock the far walls drew
  over the top from some angles. `MakeImportedMaterialsOpaque` runs first in the import, while
  every material on the map is still one the import made. It sets any Transparent material whose
  base colour alpha is 1 back to Opaque, the same way URP's inspector does (surface, blend,
  depth write, keywords, `RenderType` tag, Geometry queue, depth and shadow passes).
- **Inside-out slab (player stuck in `pCube86`):** `pCube86` is mirrored by a negative Y scale
  and its faces are stored pointing inward. Unity flips culling for mirrored objects and PhysX
  flips their collider triangles, so the stored direction wins: the slab rendered and collided
  inside out, the player walked in through faces pointing away and the inner faces boxed them in.
  `FixInsideOutMeshes` welds each mesh by position, and if it is closed with a negative enclosed
  volume it reverses the winding, flips the normals and the tangent sign. Only `pCube86` trips it.
- **Gravel sidewalk:** the slab gets a matte copy of `Assets/Materials/SidewalkGravel.mat`
  (URP Lit, smoothness 0, specular highlights and environment reflections off - the Arnold
  import was glossy) with a hand-drawn 32x32 gravel tile from
  `Assets/Editor/SidewalkGravelArt.cs` as its base map. `ExtraSidewalkNames` (`pCube86`) get the
  same material and metre UVs (normals via the inverse transpose, so squashed slabs keep their
  walls) but no spill.
  - **Bitmap as text:** same idea as `InventoryPixelArt` - one string per pixel row, one
    palette letter per pixel. Styled on Minecraft gravel: grey stones packed edge to edge
    (mid, pale, dark and a rare faintly warm grey), each lit from the top-left (light rim
    top/left, dark rim bottom/right) with dark gaps where stones meet. The tile wraps on both
    axes. Point filtering plus mipmaps: crisp up close, no crawling far away.
  - **UVs in metres:** the importer box-projects new UVs per vertex (tops use X/Z, walls the
    vertical plane they face), in model units x `MapSceneScale` (209.3, the map's scale in the
    scene). So the template's tiling is tiles per metre: 0.5 = one tile per 2 m, 16 px/m,
    about a 30 px tall player.
  - **Reimport on edit:** `GetVersion()` mixes in `SidewalkGravelArt.ContentHash()`, so
    editing the art reimports the map; `DependsOnSourceAsset` does the same for the material.
  - **Depth without geometry:** a height field is derived from the same bitmap - each
    stone is a dome rising with distance from the nearest gap pixel (pale stones a bit proud,
    dark ones sunk, gaps lowest). From it the importer builds a tangent-space normal map
    (central differences, `GravelNormalStrength`) and a height map for URP's parallax
    (`_Parallax` on the template). Both point-filtered, so the bumps stay pixel-crisp; tangents
    are recalculated after the new UVs so the normal map lines up.
- **Grass ground:** `Assets/Materials/Grass Texture.png` is a repeating, point-filtered
  256x256 tile on `GroundMat.mat` (one tile per 8 m, with mipmaps for distance).
  `IslandLampLights` gives the ground block (`IslandDemo:pCube1`) metre-based box UVs at
  import time, so the texture covers the island at a consistent scale. The scene overrides
  that mesh's material with `GroundMat`; the grass stays matte and uses its original colours.
- **Gravel spilling over the edges** (`Assets/Editor/SidewalkSpill.cs`): instead of the slab's
  90 degree walls, a ragged gravel slope runs from every top edge down to the ground.
  - **Finding the edges:** weld the slab's vertices by position, keep upward-facing
    triangles, and the edges only one of them uses are the outline. Outward is the side away
    from the triangle's third corner; corners use the averaged direction of both edges, so
    neighbouring strips meet without gaps.
  - **Finding the ground:** the ground block's upward triangles (`IslandDemo:pCube1`) are
    queried directly - barycentric point-in-triangle in X/Z, highest surface below the edge.
    No physics needed at import time.
  - **Shape:** samples every 0.5 m. Width = 0.35 m + 1.2 x drop (roughly gravel's angle of
    repose), +-45% value noise so the foot is ragged, capped at 2.5 m; a bend row at 45% gives
    a slightly convex heap with a little bump noise. Drops over 3 m are skipped.
  - **Loose heaps:** small seven-sided cones scattered just past the foot, positions and sizes
    from a position hash so reimports give the same result.
  - Same metre UVs as the top, so pebbles carry on over the edge. Built as a `Sidewalk Spill`
    object in the model with a `MeshCollider`, so the player walks up the slope.
- **Paved scene slabs** (`Assets/Editor/ScenePaving.cs`): the `sideWalkAlch` group in SampleScene
  is plain Unity cubes, not part of the model, so the importer never sees them. An editor
  script does the same job in the scene: every child gets the material of `IslandDemo:sideWalk`,
  a copy of its mesh with metre box UVs (`SidewalkSpill.MetreUVs`, shared with the importer,
  measured in the group's frame) and a `Sidewalk Spill (<slab>)` sibling with a `MeshCollider`,
  sloping onto `IslandDemo:pCube1`, the map's paved slabs or another slab in the group.
  - **Baked, not built at runtime:** the map's meshes aren't Read/Write, so a build couldn't
    read the ground. The meshes are saved to `Assets/Generated/sideWalkAlch/` and rebuilt in
    place (`EditorUtility.CopySerialized`), so the scene's references survive; meshes and spills
    of removed slabs are deleted, but only once nothing in the scene still shows or collides
    with them. (Moving slabs into a sub-group used to count as removing them, which deleted
    their meshes and left them invisible.) Slabs in sub-groups are paved like direct children,
    the group itself can sit anywhere in the hierarchy, and a slab that has lost its mesh is
    paved again from a cube.
  - **Rebuilt when slabs change:** a poll every 0.5 s in edit mode hashes the group (slab names,
    poses, sizes, active state) and repaves when it differs from the last paving this session,
    waiting for a scene-view drag to finish. `Tools/Orca/Repave Scene Sidewalks` forces it. Add
    another group by name to `GroupNames`.
- **Fountain water** (`IslandDemo:pCylinder3`, a single mesh: basin, tapered column, spout
  pipe): measured from its own surface, the same barycentric query as the spill. Walking in
  from the outer edge, the top stays at rim height across the rim, drops at the inner wall
  (lowest point inside = floor), and climbs again at the column. Water line = 75% of the way
  from floor to rim. The column sits a little off the basin's centre, so the column radius
  is the widest of eight directions and the spout tip is the average of the pipe's top
  vertices. A `Fountain Water` object with `FountainWater` goes on the tip; see section 8b.

---

## 8b. Fountain water

**Files:** `Assets/FountainWater.cs` (spray, pool), `Assets/FountainWaterArt.cs` (the art),
`Assets/Materials/FountainSpray.mat` and `FountainPool.mat` (templates)

- **A spray of single droplets, not streams:** a firework-like burst of ~3500 pixel-art
  droplets a second (`dropletsPerSecond`, ~10k in the air), as a world-space particle
  system. Every droplet is a real particle with a depth-tested, alpha-clipped material, so
  the column hides the ones behind it from every side. (The first version drew streams on
  camera-facing sheets; a flat sheet can't go round the column, so they cut through it.)
- **Firework shape from drag:** linear drag (1.8/s) makes droplets burst out fast, slow
  into a dome over the spout (tops out ~3.5 m above it), then drift down at `g / drag`
  (~5.5 m/s) in a curtain round the column. The long hang time is what keeps so many in
  the air.
- **Drag in a particle job, not the Limit Velocity module:** Unity's built-in drag (with
  "multiply by velocity" off) takes a fixed amount off every particle's speed, whatever
  its speed, so fast droplets carried on 9-21 m and the spray covered the whole plaza. With
  "multiply by velocity" on it's quadratic instead. Neither matches the launch maths, so
  `OnParticleUpdateJobScheduled` schedules an `IJobParticleSystemParallelFor` that scales
  every velocity by `e^(-drag * dt)` after each step. Simulated with Unity's step order, landing
  is within 0.07 m of the aim at 60 fps and 0.15 m at 30 fps. The callback only reaches
  components on the particle system's own object, so the spray lives on `Fountain Water`.
- **Aimed to land in the basin:** droplets are emitted from `Update` with chosen velocities
  (`Emit` with `EmitParams`). Each picks an upward speed (-2 to 13 m/s) and where to come
  down (column + 0.25 m to wall - 0.4 m, packed towards the column so it's covered). With
  linear drag, height is `y(t) = (v + g/k)(1 - e^-kt)/k - g t/k`: Newton's method gives the
  flight time to the water, and sideways distance levels off at `speed / k`, so
  `speed = k * landing / (1 - e^-kT)`. Sideways travel happens early and the fall is near
  vertical, so a droplet that lands clear of the column's foot clears its narrower top too.
- **Pixel art:** 7x7 hand-drawn cells at 16 px/m (droplets cropped to their used 5x5 middle). Droplets: 4 variants (rows, picked at
  random) x 4 stages over the flight (sparkle bursting from the spout, round drop, small drop,
  falling streak). A plane at the water line kills droplets and 15% spawn a splash (4 frames,
  drawn in the top half of the cell, since it's centred on the landing point and the bottom
  half is under the water). Sheets have no mipmaps: neighbouring cells would bleed and
  alpha-clipped droplets would fade out in the distance.
- **Lit like the world:** both materials are URP Lit, so the plaza lamps light the droplets
  and the pool. The particle system is scaled `Shape` only, so sizes and speeds stay in metres
  under the map's 209x scale.
- **Pool:** a flat ring at the water line, from well inside the column to just inside the
  wall, with a texture laid flat over the basin at 16 px/m (UVs map the basin's square to
  0-1). Deeper colour against the walls, broken ripple rings running out from where most
  droplets land, churned water and foam clumps there, and blinking glints on a jittered
  grid. 12 frames at 10 fps swapped through a `MaterialPropertyBlock`; every cycle divides 12
  so the loop has no seam.
- Built in `Start`, so it only shows in Play mode.

---

## 8c. Glowing windows

**Files:** `Assets/WindowLamp.cs` (every lit window), `Assets/WindowGlow.cs` (the older rays
effect, now switched off), `Assets/Materials/WindowLightRays.shader` and `.mat` (the rays),
`Assets/Materials/WindowGlow.mat` (emissive glass template)

### Lamp-lit windows (`WindowLamp`)

- **Which windows:** every renderer named `magHW...`, `alHW...` or `chudHW...` (the magician's,
  the alchemist's and Al Cachud's houses, named in the scene) plus `glowWindow1` and
  `glowWindow2`. They are found on every scene load (`sceneLoaded`, plus `AfterSceneLoad` for the
  first), so a renamed window needs nothing else. It runs before the windows' `Start`, so the
  `WindowGlow` on `glowWindow1/2` is switched off before it builds and all windows look alike.
- **Glass:** a copy of the lamp heads' material (`LampHeadGlow`, which the map import puts on
  `maplamp:pCube1`, borrowed from whichever renderer in the scene wears it) in a warmer, softer
  colour: base (1, 0.58, 0.24), emission (1.1, 0.48, 0.13) against the lamps' (2.8, 1.85, 0.84),
  matte (smoothness 0.15). Paler and brighter, the night grade's ACES and desaturation washed the
  panes out to near white, and a whole pane at the lamps' brightness felt blinding.
  Only the glass glows, the way the lamp heads keep their black stripes: a slot glows when its
  colour is at least 60% as light as the window's lightest slot (and not near-black), so the
  dark bars, stripes and supports keep their own material; so does any slot the rest of the
  house also uses (frames, walls). A window of one material glows whole; if nothing qualifies,
  its lightest slot does. Glass painted with a texture gets a copy of the lamp material with
  that texture as base and emission map, so painted stripes stay dark too. Without a lamp head
  loaded, a stand-in with the same colours. The originals come back when it's disabled.
- **Light:** a shadowless spot (amber (1, 0.68, 0.3), intensity 10, range 10 m, 130 degree cone, tipped down
  0.2 m per m) just outside the glass, on its own root object. Out is the thinnest axis of the
  window's box, on the side away from the rest of the house, as below. The PC renderer is
  Forward+, so the extra lights aren't limited per object.
- **Glow on the wall round it** (`Assets/Resources/WindowSpill/WindowSpill.shader`,
  `Orca/Window Spill`): the spot points away from the wall, so the wall stayed pitch black around
  a bright pane, and the window looked painted on rather than lit. A real point light out in
  front didn't fix it. The walls hardly showed it, and it threw a hot specular spot off the
  glossy bars. Instead an additive card lies on the window's outside face, lifted 2% of the
  pane's smaller side. It covers the window plus `SpillMargin` (0.4) x that side all round and
  adds the light's amber at `SpillIntensity` 0.12. Nothing is added over the window itself
  (UV1 carries the window's share of the card); from its edge the glow fades out to the card's
  border (`pow(1 - d, 2)`). Being added light rather than lighting, it shows on dark walls too
  and has no highlight. Fog fades it to black. One shared material, one small mesh per window.
  It sits under the spot's object, so it shows, hides and is removed with it. It's in
  `Resources` so builds include the shader.
- **Round windows (glass drums, `alHWRound...`):** these are closed cylinders, not panes. Their
  thinnest box side was their height, so "out" came out as straight up or down: the spot shone
  down from the bottom face and the spill card lay flat on it. A window counts as a drum when its
  two level sides are within 75% of each other (`DrumRoundness`) and it is at least a quarter as
  tall as it is wide (`DrumHeightShare`). That rules out panes in walls and flat skylights;
  round panes set in a wall still count as panes. A drum gets a point light in its middle,
  shadowless so the glass doesn't stop it, shining out all round. Its intensity is the pane
  spot's x ((radius + 3) / 3)^2, so 3 m past the glass is lit like 3 m in front of a pane, with
  range radius + 10 m. The spill becomes an open tube 2% outside the glass, `SpillMargin` x the
  drum's height taller above and below it. The same shader reads it as a card that is all
  window across, so the glow only rises and falls from the drum's top and bottom edges, the same
  all round.

### The older rays effect (`WindowGlow`)

Still on `glowWindow1` and `glowWindow2` (the FBX's `world/building1/pCube79` and `pCube56`,
renamed in the scene) but switched off by `WindowLamp`. How it worked:

- **Which way is out:** each window is a thin box. Its thinnest axis is the glass normal, and of
  its two faces the one away from the centre of the rest of the house is the outside, so the
  same component works on any wall.
- **Glass:** slot 0 (`glassSlot`) gets a copy of `WindowGlow.mat` in `color`, emission
  `color x 2.6` (HDR, so bloom spreads it); slot 1, the window bars, stays the house material.
  The original materials come back when the component is disabled or destroyed.
- **Rays:** a mesh of additive cards from the glass outwards. Nine shafts (`shafts`) start at
  spread-out spots on the glass, each two crossed cards (one flat, one upright) 12-30% of the
  window wide and 55-100% of `rayLength` (2.6 m) long. They widen by `raySpread` (45%) and lean
  down by `rayDroop` (0.25 m per m). Two upright and two flat haze cards fill the beam between them.
- **`Orca/Window Light Rays` shader:** brightest at the glass, fading out along the card
  (`(1 - y)^1.8` after a quick rise off the glass), soft sides, and faded when a card is seen
  edge-on so no shaft shows as a hard line. Each shaft brightens and dims on its own phase
  (UV z), about one slow pulse every 3 s. Vertex colour carries the light colour and each
  shaft's brightness.
- **Light:** a shadowless spot (intensity 22, range 14 m, 120 degree cone) on the glass,
  tipped down like the rays, with a slow Perlin waver of up to 8%. It sits outside the window's
  collider so `SpriteLightTint` doesn't count the window as blocking it.
- **Switching on:** `litBy` points at the house's door (`MagicianEntrance`'s `MagicianEncounter`).
  The windows stay dark until `HasVisited` (the first E at the door) and the player is back
  outside (`!InRoom`: idle, the fade back out, or the outdoor trick), so the player sees them come
  on. Then everything (light intensity, ray intensity, glass emission, and the glass colour from
  its unlit colour) fades in over `fadeInTime` (1.5 s, smoothstepped), `glowWindow1` half a
  second (`switchOnDelay`) after `glowWindow2`. Once on they stay on. Left empty, a window is
  lit from the start. Each window keeps its own copy of the ray material, so the fades don't mix.
- The rays and the light live on a root object (`glowWindowN Light Rays`): not under the window,
  whose uneven scale would stretch them, nor under the house, whose bounds frame the hat trick.
  Built in `Start`, so they only show in Play mode.

---

## 9. Fixing the FBX itself

One-off Python scripts (not in the repo) read and rewrote the binary FBX directly.

- **Reading binary FBX:** a node is `end offset, property count, property length, name`,
  then typed properties; arrays (`f d l i b`) may be zlib-compressed. Writing back recomputes
  every end offset and keeps the footer's padding rules. Verified by round-tripping the
  file byte-for-byte before changing anything.
- **Walk-through heights:** the map was baked in Unity's scene units (scale 346, offset y)
  and probed with a height-field: rays down at a grid of points, flood-filled from spawn
  using the `CharacterController` limits (0.3 m step, 45 deg slope, 1.82 m height). That
  found the ledges and fences that trapped the player.
- **Sloping a slab's edges:** the buried bottom corners were pushed outward along the side
  faces' normals (least-squares for corners shared by two faces) so walls became ~34 deg
  ramps.
- **Inside-out meshes:** Unity's mesh colliders only block from the front, and
  `CharacterController` ignores back faces. Two checks:
  - *winding vs stored normals* - catches meshes whose triangles disagree with their own
    normals;
  - *signed volume of closed meshes* - catches meshes where both are flipped consistently
    (the one that actually mattered here).
  The fix reverses each polygon's corner order and permutes every per-corner layer
  (normals, UV indices) to match, negates normals, and rebuilds the edge list.
- Originals are kept in `Backups/`.

---

## 10. Title screen

**Files:** `Assets/TitleScreen.cs`, `Assets/PixelButton.cs`, art maps in `Assets/InventoryPixelArt.cs`,
orca sheet in `Assets/Resources/TitleScreen/Orca Sprite.png`

Shown once when play starts; no extra scene. PLAY flies the camera out to the player's boat
for the opening (below).

- **Seeing the island at night:** from the orbit the scene's fog (density 0.009) and the dim
  moon hid the island entirely. While the title is up, through the flight and the crossing,
  the fog is thinned to `TitleFogDensity`: `0.45 / distance from the camera to the island`,
  never thicker than the scene's, which keeps the island about 80% clear (exp2 fog,
  `e^-(0.45^2)`). Closing in during the crossing, it thickens back towards the scene's. The
  moon (`RenderSettings.sun`) is 1.8 x brighter. Both ease back to the scene's own values over
  the 1.2 s hand-off (or the flight, without a crossing). They are restored exactly when the
  title finishes or is destroyed.

### Opening: arriving by boat

**File:** `Assets/OpeningVoyage.cs` (TitleScreen owns the timing, the shot and the input lock)

- **First, Ollie's call:** the boat is held where it sets off (`OpeningVoyage.Held`) while the phone
  rings and the call plays (`OpeningPhoneCall`, section 32); it drifts in once the call is over.

- **Where from and to:** the dock is `IslandDemo:Dock` in the map, an L whose leg runs out to
  sea along x at the island's -x edge (the bottom of the editor's top view). The boat comes in
  along x from the side away from the middle of the island block (`IslandDemo:pCube1`), so it
  never crosses land, and moors 0.5 m off the leg's end, lined up with where the jump lands:
  1.6 m in from the end, 1 m to the right of the walkway's middle (found scanning across z for
  the dock's own upward surface), kept 0.6 m in from its edge. If the follow camera would be
  blocked there (`CameraFollow.HasClearView`, the same sphere cast it uses; a post such as
  `IslandDemo:pCylinder2` pulled it in for an awkward close-up), the landing moves further right
  in 0.2 m steps until the view is clear or the walkway ends. It sets off on that
  line 20 m inside the edge of the `ocean` object's bounds (kept between 60 and 400 m out), and
  the crossing takes distance / 9 m/s, held to 10-20 s, easing out so it slows as it comes in.
- **The boat:** a placeholder cube (2.4 x 0.8 x 4.2 m, wood-brown copy of the default material)
  riding 0.35 m above the water, bobbing and rocking a little. The player is placed on its deck
  each frame with the CharacterController off; the cube's collider stays off until it moors.
- **The shot:** right behind the player, 5.5 m back, 1.4 m to their right and 2.6 m above their
  feet, looking 8 m ahead the way the boat goes; it follows them through the jump (along the
  jump's line, not its arc, so it doesn't bounce). The player stands with their back to the
  camera (`PlayerController.FaceAway`, then the idle frame). The letterbox stays up; no message is
  shown over the ride.
- **Getting off:** once it's in, "[SPACE]" fades in over the player. SPACE jumps them in a
  0.75 s arc (1.4 m above the straight line, back-walk frames away from the camera) onto the
  landing spot, its height read from the dock's own collider (not a post or lamp on it).
  Landing ends the opening: the follow camera faces up the dock towards the island
  and the view blends into it over 1.2 s while the letterbox opens. The boat stays moored, solid.
- **Interrupted** (scene reload mid-crossing): the boat moors and the player is put on the dock,
  their controller back as it was. No dock in the map: PLAY just flies down to the player.

### Bootstrapping into the gameplay scene

- `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` creates it in any scene with a `CameraFollow`,
  the same trick the pause menu uses - nothing to place by hand.
- **Freezing gameplay:** it disables every enabled `CameraFollow`, `PlayerController`, `InventoryHUD`,
  `InventoryInspection` and `PickupItem`, remembers them, and re-enables exactly those afterwards.
  `TitleScreen.IsOpen` stops Esc from opening the pause menu.

### Camera

- **Framing:** bounds of every renderer under `IslanddemoV3` except the `ocean` child. Distance is
  `radius / tan(fov / 2)`, so the land fills the view whatever the map's scale.
- **Orbit:** `Quaternion.Euler(pitch, yaw, 0)`; position is the island centre pushed back along that
  rotation. Pitch 35, yaw creeps 3 deg/s, starting from the gameplay camera's heading.
- **Fly-in:** PLAY re-enables `CameraFollow` first. `TitleScreen` runs at execution order 100, so in
  `LateUpdate` the follow camera has already placed itself; the title lerps/slerps from the frozen title
  pose to that live pose with a smoothstep. The target keeps moving correctly because it is re-read
  every frame. Player control and the HUD come back when the flight lands.

### Layout and art

- Same rules as the pause menu: IMGUI under a `GUI.matrix` of whole-number scale, one GUI unit = one
  art pixel, positions in art pixels from the top-centre of the screen.
- **Title:** the pause menu's parchment banner and `PixelFont`, drawn under a second whole-number
  scale (up to 3x) so it stays crisp. The scale is the largest that fits 80% of the screen width.
- **Block centring:** orca + scroll + divider + button + hint are centred as one block; the scroll lands
  mid-screen.
- **PLAY / EXIT buttons:** `PixelButton`, shared with the pause menu's KEYBINDS / HOME / BACK buttons. EXIT quits.
- **Selection:** both menus keep a selected button (arrows/W/S or a moving mouse change it; Enter presses it).
  `PixelButton.DrawSelection` flanks it with gold `>` `<` glyphs whose gap steps 0,0,1,2,3,3,2,1 px every
  0.12 s - whole-pixel moves, no sub-pixel easing. No on-screen key hints.
- **Back to the title:** the pause menu's HOME reloads the active scene. `TitleScreen` subscribes to
  `SceneManager.sceneLoaded` (registered `BeforeSceneLoad`), so it opens on every load, not just the first.
- **Orca:** the sheet is two 64x64 frames (each texel block is 4x4, so one frame = 64 art pixels). Drawn
  1:1 in art pixels with `DrawTextureWithTexCoords`, alternating halves at 3 fps, bobbing one pixel.
  Drawn before the scroll so the tail tucks behind it. Imported with point filter, no mips, no compression.
- **Hand-made pieces** (string maps in `InventoryPixelArt`, same palette plus four fire colours R/O/Y/w):
  - `Corner` - gilded corner bracket, drawn once and mirrored into all four corners by negative UV width/height.
  - `ChainLink` - tiles vertically from the screen top down behind the scroll's rolled ends.
    The scroll (and the orca with it) sways +-2 art px every 5 s on a half-sine, half-triangle wave,
    snapped to whole screen pixels rather than art pixels: art-pixel snapping left only five positions
    and the sine parked at each end for over a second. Texels stay p x p, just shifted. Each link is
    offset by `sway * depth`, depth 0 at the screen top to 1 at the scroll, so the chains lean like a
    pendulum. Translation only - rotating would smear the pixels.
  - `Torch` + three `TorchFlame` frames - wall torches either side, 8 fps flicker, offset per torch.
  - Torch glow - a procedural 25x25 texture of three stepped alpha rings (no soft gradient), alpha
    flickered with Perlin noise. Embers are single art pixels rising and cooling yellow -> orange -> red.
  - `Gem` on a gold rule between scroll and button.
- **Shade:** a light dim plus four stepped dark bands along the top and bottom edges (a pixel vignette).
  A black veil fades out over the first 1.2 s to hide the scene popping in.

---

## 11. Talking to the gravestone

**Files:** `Assets/TalkInteractable.cs` (on `graveStone1` in the scene), `Assets/InteractPrompt.cs`,
the shared dialogue box (section 22)

Walk up to the gravestone, press E, and the player (or Orca, when he travels along) asks Panther's
spirit where the Magician's wand is; Panther answers that it is behind a tree in the forest
(`StoryScript.PantherGrave`). The conversation is the shared dialogue box over the game.

### Prompt and who answers E

- `[E] TALK` uses the same `InteractPrompt.Draw` as pickups (same radius 2.5, gap, fade).
- `graveStone1` is a group whose meshes live on children, so the anchor is the top-centre of the
  combined child renderer bounds, measured once in `Awake`.
- Pickups, talkables and dig sites all register with `Interactables`; only the one nearest the
  player shows its prompt and answers E, so one press never does two things.

### Conversation

- `speaker` (default Panther) picks the lines: Panther plays his part of the story; any other speaker
  just says `line`. Phases are `Typing` and `Waiting` per line, then `Idle`.
- `TalkInteractable.IsTalking` is true from the press until the last line is dismissed. It feeds
  `Interactables.Busy`: `PlayerController` stands still, pickups and inspection ignore input, and
  Esc doesn't pause (Esc on a finished line ends the talk).
- Runs at execution order -50, before the player and pickups, so the opening E press moves nothing.
- Pausing freezes it; the click that resumes is swallowed so it cannot move the talk on.
- `Tick(deltaTime, advance)` holds all the logic, so `Editor/TalkInteractableTests.cs` drives it
  without a scene.

---

## 12. Dig site skill checks

**Files:** `Assets/DigSite.cs` (on `digSiteMinigame2`, reward `ClueLetter2`), `Assets/Interactables.cs`,
bar frame map `SkillBar` in `Assets/InventoryPixelArt.cs`, burying in `Assets/PickupItem.cs`

Walk up to the dig site (radius 1.75, 30% under the other interactables), press E, and hit three
Dead by Daylight style skill checks with Space. Clearing them raises `ClueLetter2` out of the ground.

### Checks

- A needle rests at the left of the bar for 0.35 s, then crosses it in 1.3 s. The gold zone is open
  0.5 s, then 0.3 s, then 0.2 s (`windows`), so its width is `window / 1.3` of the track.
- Timing is judged in needle seconds, not pixels: a press counts when
  `ZoneStart <= needleTime <= ZoneStart + window`. The zone opens somewhere between 30% of the sweep
  and 0.08 s before the end.
- Space early, Space late or letting the needle run past the zone all fail.
- Phases: `Appearing` -> `Sweep` -> `Hit` (zone flashes, pip turns gold) -> next `Sweep` ...
  -> `Complete` -> `Dug`. A fail goes `Failed` (red tint, 1 px shake) -> `Shatter` -> `Idle`, and the
  next dig starts from the first check.
- Space is also jump. While `Interactables.Busy`, `PlayerController` sets `jumpLocked`, and only a release
  clears it, so the press that ends a check never jumps.
- `DigSite.IsDigging` (part of `Interactables.Busy`) locks the player from the E press until a check
  succeeds or fails. The player is free while the shards fall, but the site only shows its prompt
  again once they are gone.

### Shattering

- On a fail the bar is cut into columns 9-16 px wide, each split at a random height into a top and a
  bottom shard, so the break is jagged.
- Each shard flies outward from the bar's middle (top shards jump higher) and falls under gravity.
  Positions come from `v*t + g*t*t/2` and are rounded to whole art pixels; alpha fades in quarter steps.
- A shard is drawn by clipping the whole bar with `GUI.BeginGroup(shardRect)` and drawing the bar offset
  by the shard's source position. No textures are cut up.

### The reward

- `DigSite.Start` calls `reward.Bury()` (after every `Awake`, so the letter has recorded its rest
  position): its renderers and glow are switched off and it is not interactable. Place the letter in the
  scene where it should rise.
- `Unearth` drops it below its resting bottom edge and eases it up over 1.2 s with a small shudder; the
  ground hides the part still underground. Its glow brightens with it. The bob phase is reset so the
  bob starts from zero. After that it is a normal pickup with its own `[E] PICK UP` prompt.
- A buried `MagicWand` keeps its leaking magic (`WandMagic`'s glints and light) dark until it has risen
  (`PickupItem.IsBuried`), so before the gravestone talk nothing lights the site.

### Sparkles after the gravestone

**File:** `Assets/DigSparkles.cs`

- `TalkInteractable.HasSpoken` turns true when a conversation finishes (the panther has left). The dig
  site's `revealedBy` points at the gravestone; left empty, `Start` uses the scene's only talkable object.
  Until then the site looks as it always did.
- Seven glints, each a `SpriteRenderer` with a 1x1 dot, a 3x3 plus or a 5x5 star built from
  `InventoryPixelArt.Build` (32 px per unit). Each one plays dot -> plus -> star -> star -> plus -> dot
  over about a second while it rises 0.35 units, waits a random moment, then reappears at a random
  spot within half the dig radius. They are turned to the camera's rotation every frame.
- One shadowless point light (intensity 1.5, range 3) breathes slowly with a little shimmer, so the
  ground around the site picks up the glow.
- Everything fades in over 1.2 s and fades out the same way once the last check is cleared.
- The sparkles live on their own root object, not under the site, whose uneven scale would stretch them.

---

## 13. Debug fly / noclip

**File:** `Assets/PlayerController.cs` (`SetDebugFly`, `UpdateDebugFly`)

- The backquote key toggles it. Toggling is skipped while paused, while the inventory is open,
  or while `Interactables.Busy` is set.
- On: the `CharacterController` is disabled, so nothing collides, and the transform moves
  directly at 5x `moveSpeed`. WASD moves relative to the camera, Shift flies up and Ctrl flies down.
- Off: the controller comes back with zero vertical velocity, so normal gravity drops the player
  to the ground. `jumpLocked` is set, so Space has to be released before the player can jump.

---

## 14. Running on weaker GPUs

Goal: smooth on integrated graphics (e.g. Intel Arc in a Core Ultra 7 155H) without
removing anything. Where the time went: the map is 5058 separate meshes, ~3.2M triangles
(~2.8M of them leaf spheres in shrubs, hedges and trees), and every shadowed point light
renders it six more times - with 15 lamps that was ~90 extra passes, plus four moon
cascades, plus a full re-render for SSAO's depth-normals prepass.

- **Lamp shadows by distance** (`LampGlow`): in play mode only the 2 lamps nearest the
  camera keep shadows (was 6, which kept all four round the fountain plaza). The rest
  fade `shadowStrength` to 0 over 0.6 s and switch shadows off; coming closer fades them back
  in, so nothing pops. Every lamp keeps its light. Ranked 4x a second; in the editor every
  lamp keeps its shadow. With fewer lamps sharing the 4096 shadow atlas, each one also gets
  a sharper shadow map than before. `SpriteLightTint` follows automatically (it only casts
  rays for lights with shadows on).
- **Mesh LOD on the map** (`generateMeshLods` in the FBX import settings): Unity builds
  simplified versions of each mesh and picks one by screen size, in the main view and in
  shadow maps. Close up nothing changes.
- **Hidden things aren't drawn:** GPU occlusion culling is on in the GPU Resident Drawer
  (already enabled), so objects behind buildings and terrain are skipped. Depth priming
  (Auto) reuses the depth prepass so overlapping leaf spheres are shaded once per pixel.
- **Cheaper, same effects:** SSAO at half resolution from depth only (no depth-normals
  prepass), Gaussian blur; moon shadows 2 cascades instead of 4 (same 50 m distance);
  soft shadows off altogether since the night-mood pass (hard shadows are also the cheapest).
  The opaque-texture copy is off - nothing samples
  `_CameraOpaqueTexture`.
- **Aurora early-out** (`NightSky.hlsl`): visibility (patches x breathing x horizon fade) is
  worked out first and the 16-layer loop is skipped where it's
  zero. Identical output.
- **Adaptive resolution** (`AdaptiveResolution`, installs itself): reads GPU frame time from
  `FrameTimingManager` (Frame Timing Stats is on in Player Settings). Over 14.5 ms it lowers
  the pipeline's render scale in 0.05 steps (never below 720 rows); under 11 ms it raises it
  back. UI stays at full resolution; the 3D image is upscaled with FSR. A GPU that keeps up
  never changes. Without GPU timings it only lowers, on frames clearly missing vSync. The
  asset's original render scale is restored when play stops.
- **Frozen backdrop** (`FrozenBackdrop`, installs itself): while the pause menu or the
  inspection view is open, the world is rendered once (`RenderPipeline.SubmitRenderRequest`)
  into a texture shown on a canvas beneath all other UI, and the camera draws nothing
  (culling mask 0, no shadows, post-processing or skybox) until it closes.
- **Small things:** vSync on (laptops share power between CPU and GPU; uncapped frames only
  cost heat); the fountain stops launching droplets beyond the distance where an art pixel
  is under 0.1 screen pixel (farther than the title view); `CameraFollow` uses a
  non-allocating sphere cast.
- **Lamps are downward spot lights** (`LampGlow`): looking at the fountain plaza cost ~40%
  of the frame at any distance. Measured, the fountain itself was noise; the four plaza
  lamps' shadows were the cost: as point lights each rendered the map six times (cube
  faces), 24 extra shadow views, +3.2M triangles and +3,850 shadow casters a frame, and only
  while they're in view. Now each lamp is a 150-degree spot (soft edge from 110) aimed
  straight down: one shadow view per lamp. Nothing above about 15 degrees under the lamp
  heads is lit.
- **Fountain spray:** lit per vertex in `Orca/Fountain Spray` (the pixel shader is a texture
  read, clip and multiply), droplet quads cropped from 7x7 to 5x5 cells, launch rate falls
  with screen size below one screen pixel per art pixel (down to 25%), and the pool's
  property block is only set when its frame changes. Small savings; the spray was never the
  bottleneck.
- **Foliage merged per plant** (`IslandLampLights.MergeFoliage`, at import): the frame was
  main-thread bound on draw submission (~5300 meshes, mostly leaf spheres, each culled and
  drawn separately in the main view, depth prepass, moon cascades and lamp shadows). Each
  tree, shrub and hedge's leaf and bark parts are combined into one mesh per shade material
  in the plant's space (full-detail triangles; mirrored parts get their winding and tangent
  sign turned), with Mesh LODs generated for the result. Same triangles and materials, so it
  looks the same. The parts keep their GameObjects and colliders, and a `MergedRenderer` on
  each points at the renderer that draws it now; `SpriteLightTint` follows it so foliage
  still shades the player.
- **Depth priming stays:** on desktop, URP's Auto depth priming always runs the depth prepass
  (~2 ms of main thread here), whatever SSAO needs. Turning it off would trade that CPU time
  for leaf overdraw on the GPU, which hurts the integrated GPUs this section targets.
- **FPS counter** (`FpsCounter`, installs itself): `]` toggles a pixel-font readout in the
  top-right corner, averaged over half a second on unscaled time so it keeps counting while
  paused. `GUI.depth` -2000 draws it over the pause menu and title screen. The label string is
  only rebuilt when the number changes.

---

## 15. Dolphin statue letter puzzle

**Files:** `Assets/DolphinWordPuzzle.cs`, `Assets/Scenes/SampleScene.unity`

- Walk within 2.5 m of the `DolphinStatue` and press E to open a pixel-art menu.
  Its prompt sits near the closest side of the base, not above the 13 m-tall model.
  While it is open, player movement and other interactions are locked; Esc closes it.
- The clue line shows **Fell, Jerk, Thief** all at once for now. Later progression can
  gate these words. The letter bank uses exactly these letters, without spaces.
- The thirteen movable letter tiles start in clue order. Click a tile, then an empty slot or
  another tile to move or swap it. The answer slots have gaps after JEFF and THE.
  When they exactly spell **JEFF THE KILLER**, the menu says **YOU WIN** and keeps
  the completed arrangement on reopening.

---

## 16. The magician's lantern

**Files:** `Assets/PlayerLantern.cs` (on `Player`), `Assets/PlayerController.cs` (sprites),
`Assets/InventoryInspection.cs` and `Assets/InventoryHUD.cs` (equipping), art in
`Assets/Sprites/lanternPlayer/`

- **In the bag from the start:** `PlayerLantern.Start` puts the lantern (item `"Lantern"`,
  `itemSprite` = `Lantern.png`, set on the Player in SampleScene) in the bag when the game
  starts, and again on every reload since the bag starts empty. It's not held yet, and it's never
  added twice. `startWithLantern` switches it off. The magician no longer hands one over: his
  `LanternGift`, `LanternNoRoom` and `HasGivenLantern` are gone, so without the wand he asks for
  it and sends the player out, and with it the thanks leads straight to the trick.
- **Equipping:** pressing the lantern's slot number (1-5) toggles holding it instead of opening
  the inspection view, and clicking its slot in the inventory strip does the same. While held, its
  slot gets a gold rim and a gold name. Losing the item puts it away.
- **Sprites:** `lanternFrontIdle`, `lanternFrontWalk`, `lanternLeftWalk`, `lanternRightWalk` on
  `PlayerController` (512 px frames like the rest, two-frame sheets sliced top then bottom). There
  is no back view with the lantern: from behind the body hides it, so the normal back sprites stay.
- **Light:** a warm shadowless point light (intensity 4, range 9 m, Perlin flicker up to 15%) on a
  child of the player, moved to the hand holding it: the sprite's left from the front and walking
  left, its right walking right, and in front of the player when they face away.
- **Lighting the holder:** `SpriteLightTint` would otherwise see a light a few centimetres from the
  sprite and burn it white. Lights inside the player count as at least 1 m away and at 40%
  (`heldLightShare`), so the lantern brightens the player without washing them out.

---

## 17. The alchemist's letter

**Files:** `Assets/AlchemistEncounter.cs`, `Assets/PickupItem.cs` (`Collect`)

- **Same cinematic as the magician:** E at `alchDoor` ("Knock") fades into the room
  (`Magician/Room`), which stays the backdrop while Iguana's spirit talks in the shared dialogue box
  (section 22): Enter finishes typing then continues, Esc leaves, and it fades back out. The lines
  are `StoryScript`'s (`IguanaMeetingFor`, `GrimoireRequest`, `GrimoireReturned`, `PotionsRequest`, `LetterGiven`,
  `KeepLooking`, `PotionsFound`, `ClueRead`).
- **Sets itself up:** nothing is placed in the scene. On every scene load (`sceneLoaded`, plus
  `AfterSceneLoad` for the first) it finds the object named `alchDoor` and puts an
  `AlchemistEntrance` at the bottom centre of what it renders (FBX nodes keep their pivot at the
  model's origin), so renaming any door to `alchDoor` moves the encounter there.
- **The letter changes hands:** the world's `Clue Letter` pickup is switched off when the entrance
  is set up, and after the introduction `PickupItem.Collect()` puts it in the bag with its own
  sprite, exactly as picking it up would, so its number holds up the hunt's map (see 5b). A full
  bag gets `LetterNoRoom`; the next visit skips the introduction and offers it again.
- **The grimoire first:** the scene's `Grimoire` pickup (`Assets/Sprites/Grimoire.png`, two frames
  stacked, sliced as `Grimoire_0` (top, shown) and `_1`, PPU 256; in the crevice where the stairs meet
  the wall below the Orca statue's plinth) is switched off with the letter. The meeting ends on her
  asking for help first, then `GrimoireRequest` (Panther wrote it for her and hid it around the
  island; she hints, in her own words, that Panther once let slip it is round the Orca statue's
  mound: `GrimoireHint`) and it is switched on; visits without it get `GrimoireStillMissing`, the hint again. With it in the bag she
  takes it back (`GrimoireReturned`, a slot freed), asks for her potions (`PotionsRequest`) and hands
  over the letter. What she says follows on from the meeting: a player who had already heard from
  another guardian asked about the orb (`AskedAboutOrb`, kept), so she offers to tell more about it;
  otherwise "something useful". Orca leads to the grimoire while she waits for it. Without one in
  the scene she asks for the potions straight after the meeting (`HasRequestedPotions`).
- **Later visits:** while potions are still out there, one line (`KeepLooking`); with all five
  found, `PotionsFound`, then `ClueMinigame.Deliver()` and `PresentClue()`: the letter slides up
  over the room (its canvas lifted to sort order 160) and "Fell" is written on the paper *under*
  the map, so it never covers it (phase `Writing`). Once written it holds a moment, goes away and
  Iguana reads it (`ClueRead`); after that a goodbye.
- **Blocking:** `AlchemistEncounter.IsOpen` joins the others in `Interactables.Busy` and
  `BlocksMovement`, hides the inventory strip, stops Esc from pausing and holds the camera.

---

## 18. Antelope comes out of his door

**Files:** `Assets/CachudCallout.cs` (the meeting and conversation), `Assets/CachudDoorway.cs`
(the door and the walk out; it was the old opening's walk-out)

- **Waiting indoors:** on `Start` he finds his door (`CachudDoorway.FindDoor`: the object named
  `chudDoor` in `IslanddemoV3`, as SampleScene renames it, else the model's
  `pasted__building2/pasted__pCube54`) and, until he has come out, hides his sprite and turns his colliders off, so he
  isn't an invisible obstacle where he was placed. The door is the interactable: "[E] KNOCK"
  over it within 3 m. There is no longer a "HEY, YOU!" call-out by distance.
- **Knocking:** the camera pans to a shot from out in front of the door (1.25 s, as before),
  and the player is set down 4.2 m out and 1.4 m to the side, back to the camera, if that spot is
  clear. Then the door swings 105 degrees about its hinge edge (it has a centre pivot, so it is
  rotated about a world-space hinge without touching the model), a dark unlit quad covers the
  solid facade behind it, he walks from 0.9 m inside to 2 m outside with a small lift on each
  step (he has no walking frames), and the door shuts behind him (3.8 s). Which face is the
  outside comes from where the player knocked.
- **Then the conversation** (`StoryScript`, shared dialogue box, section 22): two tasks. First
  the dice he hid (`AntelopeMeeting`; they lie by the fountain, `AntelopeWaiting` until they are
  back); with them back, "Now the real test begins" and Orca's "Just trust ME"
  (`AntelopeDiceReturned`), then twenty-one, which starts once the camera is back. After a win he
  talks over the table (`TwentyOneGame.Phase.Talking`) and his last line reveals LOSS and AIR. Escape or a cancel mid-entrance finishes it at once:
  door shut, him outside.
- **Afterwards:** he stays where he stopped outside the door and E talks to him again, with the
  usual side-on shot. Without the door in the scene (tests), knocking just starts the
  conversation where he stands.
- **His art** (Antelope's spirit; the class keeps Al Cachud's old name): `Assets/Sprites/Antelope_Sprite.png`,
  two 256 px frames stacked, sliced tight to the antelope (164x204, pivot at his hooves) as
  `Antelope_Sprite_0` (upper) and `_1`. The scene's sprite and the twenty-one table's opponent use
  `_0`; his dialogue portrait, credits sticker and spirit in the lighthouse game use the ghost head
  `Assets/Sprites/Ghost_antelope_head.png` (the `DialoguePortraits` entry's `ghostHead`, like the
  other guardians). At the table
  (`TwentyOneTable`) he is scaled to `OpponentHeight` (1.75 m) and stands 0.3 m up on the chair,
  so above the table he shows from his back up, horns and all.
- **The dice:** the pickup by the fountain is `Assets/Sprites/dice/diceWorldSprite.png` (Sprite, PPU
  192). The counting die's three faces are `Assets/Resources/Dice/dice1-3.png`, loaded once and
  shared by `TwentyOneDieArt.Face`: the table's 3D die (each face fills its quad), the 21 panel and
  the antelope's die in the final game. Shared assets, so nothing destroys them.

---

## 19. Door beacons

**Files:** `Assets/DoorBeacon.cs`, `Assets/Resources/DoorBeacon/DoorBeacon.shader`

- **Which doors:** after every scene load (same `BeforeSceneLoad` + `AfterSceneLoad` bootstrap as
  the alchemist) it looks up `alchDoor`, `magDoor` and `chudDoor` by name and stands a
  `Door Beacon (<door>)` object at the bottom centre of what each door renders. Renaming another
  object to one of those names moves its beacon there.
- **The beam:** one quad, `1.2 x` the door's width and `4 x` its height, sized from the door's
  bounds so it fits any map scale. The shader (`Orca/Door Beacon`, additive, no depth write)
  turns it to the camera about the vertical axis, so it never shows edge-on. It is brightest at
  the ground and fades out upwards (`pow(1 - v, _FadePower)`), has a bright core with a soft halo
  across its width, a slow pulse and faint bands drifting up. It is pulled `0.75 x` the door
  width towards the camera so the wall behind the door doesn't cut it in half. No shadows, no
  real light. It lives in `Resources` so builds include it.
- **Only when exploring alone:** the beacons stay dark unless the player answered NO to Orca's
  offer of help at the dock (`StoryDirector.ExploringAlone`); with Orca along, he shows the way.
- **When it shows:** it fades in and out over 0.6 s. It's hidden while `Interactables.Busy` (any
  conversation, cinematic or the magician's outdoor trick) or while its door is inactive.
  Al Cachud's goes out for good once he has come out, since from then on E talks to him, not the door.
- **Fades as you walk up:** on top of that, its brightness follows the player's ground distance
  from its foot: full beyond 14 m, eased (`SmoothStep`) down to nothing at 4 m, just before the
  door's own "[E]" prompt shows at 3 m. Walking away brings it back.
- **Renamed doors:** the scene renames the model's doors for this (`chudDoor` was
  `pasted__pCube54`, `magDoor` was `building1/pCylinder1`), so `CachudDoorway.FindDoor` and
  `MagicianEncounter.FindDoor` look for the new name first and fall back to the model's.

---

## 20. Night mood: hard light for a murder mystery

**Files:** `Assets/Scenes/SampleScene.unity` (moon, ambient, fog), `Assets/LampGlow.cs`,
`Assets/Settings/SampleSceneProfile.asset` (post-processing), `Assets/Settings/PC_RPAsset.asset`,
`Assets/Settings/PC_Renderer.asset` (SSAO), `Assets/Materials/NightSkySkybox.mat`,
`Assets/Materials/LampHeadGlow.mat`

The old look was soft: no moon, every lamp reaching 70 m, so the island was a single warm wash
with soft-edged shadows. The new look is a noir night: cold moonlight with crisp shadows,
tight sodium-orange pools under the lamps with real darkness between them, murk in the
distance, and a desaturated, high-contrast grade.

- **Moon (the scene's `Directional Light`):** re-enabled. It is Realtime (it was Baked with
  no bake, so it lit nothing), cold blue-white `(0.58, 0.68, 1)`, intensity 0.35, hard
  shadows at full strength. It's lowered to 32 degrees (was 50) so houses, fences and trees
  throw long shadows. Its Custom Shadow Layers still include Lamp Pole Shadows. It is also set
  as `RenderSettings.sun`, which the player's shadow quad follows.
- **Lamps (`LampGlow`):** sodium orange `(1, 0.66, 0.3)`, intensity 280, range 32 (was 70), hard
  shadows. The pool under each lamp stays about as bright, but it ends within about 25 m, so
  the ground between lamps is moonlit only. The lamp heads' glow (`LampHeadGlow.mat`) is
  shifted to the same orange. The importer's version was bumped so the map's lamps pick up
  the new defaults, and the four lamps placed in the scene were updated to match.
- **Shadows:** soft shadows are off in `PC_RPAsset`, so every shadow has a hard edge. SSAO is
  stronger (0.6, was 0.4) for darker contact shadows where walls meet the ground.
- **Ambient:** Trilight, cold and low - sky `(0.022, 0.03, 0.06)`, equator
  `(0.012, 0.015, 0.026)`, ground `(0.004, 0.004, 0.006)`. Shadowed areas stay dark blue rather
  than black, so the player can still read the ground.
- **Fog:** exponential squared, density 0.009, colour `(0.03, 0.05, 0.1)`, close to the sky's
  horizon so distant shapes sink into it. About 80% of the scene is still visible at 50 m and
  16% at 150 m, so the island comes out of the murk during the opening crossing.
- **Sky:** aurora down to 0.12 (was 0.33). The bright green curtains read whimsical, not tense.
- **Post-processing:** ACES tonemapping (filmic, more contrast than Neutral). Colour
  Adjustments: post exposure +0.3 (to make up for ACES), contrast +22, saturation -28 and a
  slightly cold filter. Split Toning: teal shadows `(0.38, 0.47, 0.62)`, warm highlights
  `(0.62, 0.53, 0.42)`, balance -20. Vignette 0.38 (smoothness 0.4). Film Grain Medium 1 at
  0.2. Bloom 0.3 with tighter scatter (0.4) so the lamp haloes don't smear.
- **Tuning:** moon brightness and angle are on the Directional Light. The size of the lamp
  pools is `range` in `LampGlow` (also serialised on the four scene lamps). The grade is in
  `SampleSceneProfile`. How far you can see is the scene's fog density (Lighting window >
  Environment).

---

## 21. Island terrain, rock shore and foliage

**Files:** `Assets/Editor/IslandTerrain.cs` (levels, ground, moving what stands on it),
`Assets/Editor/IslandScenery.cs` (trees, undergrowth, boulders, shore),
`Assets/Generated/IslandTerrain/` and `Assets/Generated/IslandScenery/` (the baked meshes),
`Assets/Materials/CliffMat.mat`, `SceneryMat.mat`, `Scenery Palette.png`

The island came out of Maya flat: a 122-vertex slab with everything standing on it at one
height, and forty trees that were all the same two trees. Two editor tools reshape and dress it.
Nothing is hand-modelled; every mesh is built in code and baked into the project, so the
result is the same on every run and the model itself is never edited.

- `Tools/Orca/Raise Island Terrain` runs once on the flat island. It refuses to run twice.
- `Tools/Orca/Regrow Island Scenery` can be run any time; it deletes what it grew and regrows
  it from the same seed. Run it after the terrain.

### Heights: a border drawn on the map, then blurred

The island sits at four levels: the harbour and start house at sea level, the lower town (the
square and the well) at +5 m, the upper town (both big houses, the north road, the magician's
dell) at +9.5 m, and wooded heights round the dell and on the south-west lobe at +15 m. East of
the east road the town falls away to the beach.

- **A level is a yes/no map.** Each of the three `Levels` is a rise in metres and a test for
  "is this spot inside" (an outline polygon for the lower town, plain x/z comparisons for the
  others). It is rasterised at one sample per metre: inside is the rise, outside is 0.
- **The slope comes from blurring that map**, box-blurred twice by `Blend` metres either side.
  Two box blurs make a tent, so each slope is a smooth S: level at the top and bottom, steepest
  halfway. Three things fall out of the one number: the slope is about `4 x Blend` long, the
  ground is exactly level again `2 x Blend` from the border, and the steepest point is
  `Rise / (2 x Blend + 1)`. That gives 18 degrees into the lower town, 22 up to the upper town
  and 23 on the wooded banks.
- **The three maps are added**, and the sum is the rise at any spot (`HeightField.At`, read
  with bilinear filtering). Everything else in the tool asks only that one question.
- **Where the borders go is the design.** Because the ground is exactly level `2 x Blend` from
  a border, a building that far inside one keeps a level floor. Borders run through lawns and
  cross the paths at right angles, so a path climbs head-on and never leans sideways. The
  lower-town edge is bent for this: it meets the west diagonal road and the path to the east
  gate square on, and passes south of the well.

### Re-cutting the ground

- **The slab is too coarse to bend,** so its triangles are split: every edge longer than 3 m is
  halved, again and again, until none is left (122 vertices become about 39,600). An edge is
  judged by its two end points alone, so both triangles sharing it make the same choice and the
  surface stays closed. Midpoints interpolate the UVs, so the grass keeps its metre scale.
- **Only the top rises.** A vertex's share of the rise goes from 1 at the top surface to 0 at
  the slab's underwater rim, so the sides stretch into cliffs and the sea bed stays put.
- **Rock on the steep faces.** After reshaping, each triangle goes into one of two submeshes by
  its own normal: grass, or `CliffMat` where it is steeper than about 52 degrees. The cliff
  texture is drawn in code like the gravel: banded strata in the grass texture's chunky pixels.
- **A crack in the model:** the slab had a hairline wedge open across its top, east from the
  square (two corners at the shore 27 cm apart that should be one). Flat, it never showed;
  raised, the lawn would split along it. Corners closer than 0.4 m are welded before cutting.
  `RepairJunctions` also cuts any edge that has another corner sitting partway along it, the
  other way a flat mesh hides a crack.
- The model is untouched: the new mesh is saved as `Ground.asset` and the scene's ground object
  points at it, keeping its name, so `ClueMap`, the paving and the opening still find it.

### Moving everything that stood on it

Every object is visited once, parents before children, and given one of four treatments.

- **Lifted whole** by the rise under its middle: anything under 8 m across, each shrub, and
  anything named as a tree, lamp, building, house, statue or grave. A building's parts all get
  the same rise because the borders keep clear of it.
- **Trees go by the lowest ground under the trunk,** not the middle. A trunk is cut off flat,
  so on a slope its downhill side would hang in the air.
- **Hedges are lifted and leant.** A hedge is one 17 m row; lifted level on a slope, its ends
  would be metres out. It is tipped to the slope measured between its two ends, turning about
  its middle.
- **Bent:** a single long mesh that crosses a slope (the road slab, its gravel spill, fence
  rails, the alchemist's path) gets a copy with every vertex raised by the rise under it.
  Vertical lines stay vertical, so nothing tips over. Normals are corrected by the slope
  instead of being recalculated, which would put seams in smooth shading. Coarse meshes are
  split first (2.5 m edges) so they follow the curve.
- **Positions are absolute.** Each object's new place is worked out from where it stood before
  anything moved, so a child never also rides its parent's lift.
- `ScenePaving` is told to re-lay the alchemist's path last. Its old meshes are deleted first:
  it normally rebuilds them inside their files, and the editor keeps drawing the old shape of a
  mesh rebuilt that way until it restarts.

### Modelling the plants

No two trees are alike: each is grown from its own random numbers, not copied from a few
models.

- **Broadleaf:** an 8-sided trunk of five rings, wide at the foot and buried 0.7 m (so a slope
  never shows under it), with a slight bend. It forks into 3-5 boughs rising at 22-48 degrees.
  Each bough ends in a leaf mass, with a crown on top and one filler mass.
- **A leaf mass** is a ball of triangles (an icosahedron split twice, 162 points) with every
  point pushed in or out by Perlin noise, and the underside flattened to 60%. That lumpiness is
  what separates them from the model's perfect spheres.
- **Poplar:** tall and narrow. Four or five leaf masses stacked up the trunk, each taller than
  wide and smaller than the one below.
- **Pine:** 4-6 tiers of boughs. Each tier is a cone whose rim alternates long and short points
  (9-11 of them) and droops, with an underside so it looks right from below, where the player
  is. Pines are flat-shaded; the leaf masses are smooth.
- **Bushes** are 3-5 small leaf masses. **Ferns** are 6-10 arching ribbons from one root.
  **Grass tufts** are 5-9 tapering blades. **Flowers** are a stem and a five-sided double cone.
  Ribbons and blades are drawn on both sides and lit as if they faced up, so they shade like the
  ground they grow from.
- **Boulders** are a coarse ball (42 points) with every corner pushed in or out by up to 26%,
  squashed, turned at random and flat-shaded.
- **One material for everything.** `Scenery Palette.png` is 4 x 16 pixels: sixteen rows, each
  four shades of one thing (three leaf greens, pine, two barks, grass, fern, four petal
  colours, rock, wet rock, cut wood and one spare). A vertex's V picks the row and its U says how light it
  is, lighter where it faces the sky. The texture is point-sampled, so the shading steps in
  four flat bands. That keeps the cartoon look and means bark, leaves, petals and rock all
  draw with `SceneryMat`.
- **The model's own trees** that still face the way the model left them (36 of the 40) are each
  turned (25-335 degrees), resized (big ones 80-108%, medium 82-122%) and leant up to 3.5
  degrees about the foot of the trunk. The numbers come from a hash of the tree's name, so they
  never change, and a tree already turned is left alone. Fifteen stood a little above the
  ground; each is lowered until its trunk is 0.3 m in the earth all the way round.

### Placing them

- **Zones set the density.** Eleven rectangles (`Zones`) give trees, bushes, ferns and flowers
  per 100 square metres and the split between broadleaf, poplar and pine: 1.5-1.6 trees in the
  three woods, 1.0 in the west grove, 0.1-0.7 on the lawns, pine-heavy on the north head and
  south-west.
- **A jittered grid, not random points.** `Scatter` walks the island in cells (3 m for trees),
  picks one random spot in each and plants there with probability density x cell area. Plants
  can't pile up, and a fixed seed gives the same island every time.
- **Woods grow in clumps.** In a wood the density is multiplied by a slow Perlin noise, 0 to
  1.7, which leaves clearings and thickets.
- **Every spot is checked before anything grows:** ground under it and above the tide line;
  not too steep (trees stay under about 30 degrees); nothing within reach from just above the
  grass to overhead (one capsule query that catches paths, walls, fences, trunks and posts);
  clear of building footprints by the tree's own spread; 7 m from any lamp, so the pools of
  light stay; outside a ring round everything the player has to find or use (the player's
  start, both doors, the letter, dice, wand, dig site, gravestone, statue and the dock); and
  not crowding another new tree.
- **Undergrowth follows the same rules with smaller numbers.** Ferns come in stands of one to
  three, flowers in patches of five to ten of one colour, grass tufts everywhere there is
  grass. Boulders are sparse on the flat and thick where the ground slopes over about 17
  degrees, so the banks between levels look like banks.

### The rock shore

The slab's sides are sheer and showed as a dark gap above the water. A bank of rock now runs
from the island's edge down into the sea, all the way round (about 1 km).

- **Finding the coast:** take the ground's upward faces, and the edges only one of them uses
  are the outline. Chained end to end they make one loop, resampled every 2 m, each sample with
  the direction out to sea (averaged over its neighbours so corners don't fan open).
- **The bank** is eight rows of points at each sample: one tucked under the turf, a raised lip
  at the edge, then six stepping out and down to 1.7 m under water. It reaches further out the
  higher the cliff (2.2 m plus half a metre per metre of height). Each row is jittered in and
  out and up and down, in blocks two samples wide, which gives ledges instead of a smooth ramp.
  Faces are flat-shaded, and anything near the waterline takes the darker wet-rock row.
- **Boulders** sit at the waterline on about four samples in ten, with more partway up cliffs
  over 3.5 m.
- **The dock's foot is left smooth:** within 3 m of it the lip and the jitter go away and no
  boulders are placed.

### Baking it

- **One mesh per patch.** Plants are written straight into a builder for the 48 m patch they
  stand in, in three layers: trees and boulders (cast shadows), ground cover (no shadows) and
  shore (also the collision mesh). About 2,500 plants and boulders and the whole shore come to
  97 meshes and one material, the same idea as the model's merged foliage.
- **Packed small.** Normals are stored as bytes and UVs as 16-bit, 20 bytes a vertex, because
  these meshes (about 325,000 vertices) are saved in the project.
- **Colliders are separate and simple:** a capsule for each trunk, a sphere for each crown
  (kept 2.4 m clear of the ground so the player walks under it), a sphere for each bush and
  larger boulder. Each carries a `MergedRenderer` pointing at the mesh that draws it, like the
  model's plants, so `SpriteLightTint` shades the player under them.
- **The clue map** reads the new trees and bushes as foliage by name. `ClueMap` treats anything
  named `rock` as in the way, and only an unnamed flat surface over the sea counts as a pier,
  so the shore doesn't draw as dock.

### Changing it

- **Heights and slopes:** the `Levels` table at the top of `IslandTerrain.cs`. To run it again,
  first put back the flat island: both the scene and `Assets/Generated/sideWalkAlch` from the
  commit before the terrain, since the paving's meshes are bent too.
- **How much grows where:** the `Zones` table in `IslandScenery.cs`; `Seed` for a different
  arrangement; `KeptClear` for the rings nothing grows in.
- **Colours:** the `Ramps` strings, four hex colours per row; the palette is rewritten on the
  next regrow.

---

## 22. The story, the dialogue box and Orca

**Files:** `Assets/Dialogue.cs` (`DialogueRunner`, `DialoguePortraits`, `DialogueLine`, `Speaker`),
`Assets/DialoguePortraitSet.cs` + `Assets/Resources/DialoguePortraits.asset`, `Assets/StoryScript.cs`,
`Assets/StoryDirector.cs`, `Assets/OrcaSpirit.cs`, `Assets/WandSpell.cs`

### One dialogue box for every conversation

- `DialogueRunner` is a plain class every talker owns (gravestone, Antelope, the 21 table, Iguana,
  the Magician, the story director, Ollie's phone call and statue visit). The owner ticks it with `DialogueInput` and calls `Draw()`
  from `OnGUI` at depth -900; what is behind it is the owner's: the game itself, or the
  Magician's room for him and Iguana.
- Layout, in art pixels (3 screen px at 720p): a wide parchment box (the 9-sliced speech bubble)
  across the bottom, 4 px from the edges, at least two lines tall. The words are drawn bigger than
  the frame (5 screen px a font pixel at 720p, `TextScale`), so the box is filled by them. Portraits stand behind it with
  their lower part hidden: the NPC on the left, the player on the right, and Orca beside the player
  while he travels along. They slide in over 0.25 s.
- Whoever speaks bobs (|sin| x 3 px) while their line types; the others are dimmed. Their name is
  on a wooden tag over the box's edge on their side.
- Enter or a click finishes the line, the next press moves on. A line can end in a choice (number
  keys, up/down + Enter, or a click) or in typing the player's name (letters, Backspace, Enter;
  blank means Alethi). `{NAME}` in any line becomes that name, `{NAME!}` the name in capitals.
- Portraits (`DialoguePortraits`): the asset's ghost head first, else the character's sprite, else
  art found at runtime (the player's front idle, the title's orca, the
  panther sheet). The Magician uses `Assets/Sprites/magician.png`. Transparent margins are trimmed (read
  back through a render texture), so a small figure in a big canvas still fills its portrait. A
  conversation can bring its own portrait (the `DialogueRunner.Play` overload that takes one;
  `DialoguePortraits.Stacked` animates a sheet of stacked frames): Ollie's call shows the phone.

### The story

- `StoryScript` holds every line of the game script's third draft (Ollie's, section 32). Lines Orca says while travelling with the
  player have versions without him (`StoryDirector.OrcaFollowing`).
- `StoryDirector` sets itself up on every gameplay scene load. Orca's spirit (`OrcaSpirit`: the
  title's orca sprite, floating with a blue glow) waits by the dock while the boat comes in. Once
  the title is gone he greets the player (`Arrival`), asks their name and whether he may help.
  Yes: he leads the way and the player follows him (below), and he joins every conversation. No:
  he fades away, and comes back to wait
  at the Orca statue once the player holds FELL, JERK and THIEF; pressing E at the statue then plays
  his lines first, and he travels along from there.
- **Leading the way** (`StoryDirector.TryGetDestination`, `OrcaSpirit.StepLead`): every 0.5 s the
  director picks the story's next stop in the script's order (Antelope, the fountain's dice,
  Antelope for the dice and the game, Iguana, her grimoire, Iguana with it, Iguana again with the potions, the Magician, Panther's
  grave, the dig site, the Magician, the statue, the boat). Orca floats there at the player's own
  walking speed (`PlayerController.WalkSpeed`, so the hunt's boost too) along the sidewalks (`SidewalkRoute`): over the potion hunt's island survey (`ClueMap`),
  a step onto a spot of `sideWalkAlch`, `IslandDemo:sideWalk`, `Front Path` or `sidewalkToACC` (or
  anything under them, such as the gravel spills) costs 1 and any other step 6, and a Dijkstra search
  from the stop gives the cheapest walk, which keeps to the sidewalks and only crosses grass for the
  last stretch. Which spots are sidewalk is found by looking straight down at each, a slice a frame;
  until then he takes the plain shortest walk (`ClueMap.StepDistances`). Stops in a walled-in pocket
  (a door, the statue's plinth) use the nearest spot on the island's main stretch of walkable
  ground (`NearestOnIsland`). He aims 2 spots, about 4 m, ahead to round the corners, steps back
  onto the way if a corner cut leaves him off it, and crosses straight to a stop beyond the
  island's walkable ground (the boat at the end of the dock); straight at the stop before the
  survey is ready. He stops while the player is more than 7 m
  behind and goes on once they are within 4.5 m; if they go ahead he hurries (x1.25). At the stop
  (2.5 m, or as close as walking gets) he hovers and faces the player. With nowhere to lead (the
  potion hunt, the lighthouse) he trails the player instead; conversations and games hold him still.
- Solving the statue closes it after 1.6 s; the riddle card comes up (section 32), then the riddle's
  conversation sends the player back to the dock.
- The Magician's trick: after the win, his line in the room, then outside `WandSpell` writes THIEF
  in the air with a Unity ParticleSystem (pixel font capitals, one particle per pixel, left to right,
  glitter falling off the tip) and sketches the Orca statue under it, then the reaction. It goes up
  in the open beside the player, never inside the house: spots 5.5-13 m away are tried, the
  camera's right first, and the first whose 4.2 x 3.4 m box overlaps no collider and that the
  camera can see (rays to the middle, both ends and the top) wins. The camera pans across to it
  (0.9 s) before the writing starts and back as it fades, with the follow rig off meanwhile.
- **Hat trick controls** (`ShellMinigame.HandleKeys`): in the magician's window the hats are picked
  with A/D (or the arrows), not the mouse. A guess opens with the middle hat picked (then the one
  nearest the last hat lifted); A/D step to the next hat still down on screen and stop at the ends;
  the picked hat is raised and marked. Enter, Space or E lifts it, and after a result the same keys
  start the next round or the retry (the controls line reads "[ENTER] NEXT ROUND").
- **The lighthouse island** (`LighthouseIsland` on the island prefab): only its landmarks (tower,
  tower foot, ferry landing and berth) and whether it is open, which is once the Orca statue's
  anagram is solved. The old stacking game that started at the tower's foot is gone (its match,
  view, gold start ring, section/lantern prefabs and debug-menu entry). Until the anagram is
  solved the ferry shows no prompt at all (it used to say "[LOCKED] Solve anagram to unlock
  ferry") and ignores E.
- At the lighthouse the villain is Ollie (section 32): `al_cachudOrb.png` holding the orb on the
  island, `al_cachud.png` once it breaks, facing the camera and leaning into his hops.
- Aiming at the lighthouse (`LighthouseMouseTrap.MoveAim`): WASD/arrows pick the neighbouring hex
  most nearly the way pressed, judged on the ground from the lantern's point of view (up = away
  from the lighthouse through the aimed hex, right = across that), not in screen pixels, so the
  camera swinging after the aim no longer bends the controls. Where no neighbour lies straight
  that way (up and down on this grid) it zigzags between the two either side, held to the line it
  started on, which is kept in world space. A key pressed while a strike or the villain's hop
  plays is made once aiming resumes instead of being dropped.
- **No objective banner:** the gold "GO BACK TO THE DOCK / CLIMB THE LIGHTHOUSE" box that
  `DockGuide` drew at the top of the screen once the anagram was solved is gone; its in-world
  beam, distance marker and edge arrow still point the way. On the lighthouse island they point to the door itself:
  the final game's entrance just in front of it (`LighthouseMouseTrap.Entrance`), not the island's own
  entrance at the tower's foot, which ended up behind the door once it moved onto the stair house.
- **Orca on the ferry** (`OrcaSpirit.StepEscort`): while `LighthouseFerry.Crossing` he no longer
  follows (and teleports after the boat once 30 m behind). He glides over at least 0.5 s to a slot
  beside the boat (`EscortDistance`: half its beam + 1.6 m), keeps the side he started on and
  rides along with its eased heading. On landing or cancel (`EndEscort`) he rejoins the player by
  gliding (no teleport while `rejoining`), and `OnFerryLanded` no longer recreates him.
- **The 21 hint names the real tiles** (`TwentyOneGame.OrcaHintFor`): the last tile is random
  (20-30), so after the first loss Orca lists that board's own winning stops from
  `TwentyOneMatch.IsOptimalStoppingTile`, e.g. "4, 8, 12, 16 or 20" for 21, "2, 6, 10, 14, 18 or
  22" for 23. The next board is dealt before the hint, so it names the board about to be played.

---

## 23. Wind: falling leaves, flying petals, swaying plants

**Files:** `Assets/IslandWind.cs` (sets itself up in gameplay scenes), `Assets/Resources/Wind/WindParticles.mat`

- **The wind:** it blows one way, wavering about ±20° over a minute or so (Perlin noise), as a faint
  breeze (strength 0.12). Every 7-16 s a gust comes through: up over 1 s, held, down over 1.5 s,
  3.5-6.5 s in all, peaking at 0.7-1. `StartGust` starts one at once.
- **Falling leaves:** pixel leaves (a 6x6, four-frame tumble: flat, turning, flipped, edge-on,
  white and grey, tinted per leaf) let go of trees within 32 m of the player: about one every 3 s
  in the breeze, six a second in a full gust. They come from the scenery's tree meshes (every 23rd
  leaf-coloured vertex) and from inside the model's canopies. Each falls at 0.75 m/s and lives just
  long enough to reach the ground under where it started (measured on `IslandDemo:pCube1`),
  shrinking away at the very end. Their colours are lighter than the crowns' own, with a few
  autumn yellows and oranges, so they catch the moonlight.
- **Flying petals:** 3x3 two-frame pixel petals hop off the flower heads within 22 m (one every
  8 s in the breeze, three a second in a gust), in the flower's own colour, and drift for 2.5-4.5 s.
- **Drift:** both are Unity ParticleSystems in world space. Their velocity over lifetime is set
  every frame to the wind as it is now (0.6 + 4.2 x strength m/s downwind) plus the fall, so
  everything in the air speeds up and turns with each gust; a little noise makes them flutter.
  They use URP's Particles/Simple Lit with alpha clipping, so the night and the lamps light them.
- **Swaying ground cover:** the scenery's `Ground Cover` patches within 40 m are swapped for a copy
  of their mesh that is bent every frame on the CPU (the asset itself is never touched; out of
  reach the original comes back). How far a vertex moves comes from its palette coordinate:
  grass and fern shades run from 0.12 at a blade's foot to 0.95 at its tip (weight
  `along^1.5`), a flower's petals sit on its stem's tip (weight 1), and everything else (bushes,
  boulders) stays put. Tips lean downwind by up to 0.22 m in a full gust, dip a little as they
  bend, and flutter a few centimetres out of step with their neighbours.

---

## 24. The lighthouse's final game: spirits and lightning

**Files:** `Assets/LighthouseMouseTrap.cs`, `Assets/MouseTrapLightning.cs` (replaced
`MouseTrapMissile.cs`), `Assets/MouseTrapWalls.cs`, `Assets/Resources/MouseTrap/VillainFigure.shader`,
`Assets/Resources/DoorBeacon/DoorBeacon.shader` (reused for the beacon),
`Assets/Resources/ClueMap/ClueGridLight.shader` (reused for the walls of light)

- **The door:** the game starts at a wooden door (`Assets/Models/LighthouseDoor.fbx`,
  "Lighthouse island/Mouse trap/Lighthouse door", 5.5 m tall, box collider, a warm "Door lamp" point
  light in front of it, range 9, intensity 6). It now stands on the front (west) wall of the stair
  house beside the tower, where it was moved by hand. `MouseTrapSetup.PlaceDoor` (also run by
  Tools > Orca > Set Up Mouse Trap) keeps a door that is already in the scene where it is, and only
  puts a new one on the tower (190 degrees round it, its back 0.2 m into the wall) when there is
  none. Either way `PlaceEntrance` moves the "Mouse trap entrance" (where "[E] Enter the
  lighthouse" shows, within 4 m) straight out from the door's face (`EntranceOut` 0.3 m to
  `EntranceReach` 3 m), into the middle of the first stretch of level ground (normal.y at least
  0.8) with room for the player. In front of the moved door that is the grass about 1.5 m out.
- **Charging:** Space/E locks the aimed hex in. The four ghost heads bottom-left (Orca, Panther,
  Iguana, Antelope; `LighthouseMouseTrap.Spirits`, art from `DialoguePortraits`)
  hover in a faint halo and charge over `ChargeTime` (0.9 s), each
  starting 20% of the charge after the one before: they lift 4 art pixels, tremble, and brighten
  up to 2x as their three-ring pixel halo grows, while white motes rise off them. `Graphics.DrawTexture`'s neutral colour is 0.5, so 1.0 doubles the art's
  brightness without a second texture. The lit hex and the aim beam glow brighter with the charge.
- **The bolt** (`MouseTrapLightning.Strike`): an upright quad standing on the hex's top, turned to
  the camera about the vertical, 0.65x the camera's distance tall so it runs off the top of the
  picture. Its 40x160 point-filtered texture is drawn in code for every strike: a jagged trunk
  (thicker low down) and 2-3 thinner forks, each pixel banded white, cyan, blue or violet by its
  distance to the nearest stroke, the top sixth fading out in steps. Three shapes flicker for
  0.24 s, then it fades over 0.3 s.
- **The burst:** a cold point light flashing with the bolt, and Unity ParticleSystems sized to
  the hex that all fade within about 1.5 s: stretched pixel sparks thrown out and falling, white arcs crackling over
  the hex for 0.3 s, chunky embers shrinking away and a soft dust puff. The view shakes and a wall
  of light shoots up round the hex at that moment; the spirits flash and settle.
- **Walls of light** (`MouseTrapWalls`): a struck hex no longer sinks. A ring of light walls stands
  on its six edges (the potion hunt's `Orca/Clue Grid Light`, additive, bright at the foot and
  fading upwards, in the spirits' pale blue) with its floor lit faintly inside. It shoots up over
  `RiseTime` (0.4 s) a little past `WallHeight` (5 m, under half the villain's height) and settles: low,
  so it hides neither him nor the board. TRY AGAIN takes them all down (`Clear`).
- **The houses' hexes** glow yellow from the start: floor and bright rim (`Orca/Mouse Trap Glow`,
  added light), the rim again drawn through the house itself (that shader's new `_ZTest`, set to
  Always), and a 4 m yellow light wall round the outside of each house's hexes, so the board's walls
  read before the first strike.
- **No free walls, random but winnable starts:** the head start (the spirits' card, hex tokens,
  "N FREE WALLS" and the ring round his feet) is gone; he runs from the first strike. Each go
  (and each TRY AGAIN) he starts on a random hex of `LighthouseMouseTrap.Spawns`, the hexes from
  which `MouseTrapBoard.StrikesToTrap` finds strikes sure to shut him in however he breaks ties
  along the shortest way (blunders only lose him time). The search keeps its own numbered copy of
  the board (array BFS to the shore, transposition table keyed by Zobrist hashes of the sunk hexes),
  tries the `SpawnBreadth` (10) strikes within `SpawnReach` (3) that push the shore furthest from
  him, then leave him the fewest ways on, and gives up after `SpawnBudget` (8000) positions, so a
  `true` is a proof and a `false` only "not found". On the old 10 m board it found only three
  starts with walls alone; the starts on the 7.5 m board, proven with the panther's bolts, are in
  section 25.
- **Seeing him:** he stands `VillainHeight` (3.5, a quarter up from 2.8) x `MouseSize` tall and leans back `VillainLean`
  (30°) about his feet, so the 62° eagle's view sees him nearly face-on instead of squashed. A flat
  copy of his sprite 1.2x his size just behind him (`Orca/Villain Figure` with `_Solid`) outlines
  his dark suit in red. (The top-right spyglass close-up, `MouseTrapSpyglass`, was removed; zooming
  in on the aim does its job.)
- **The villain's beacon:** a red column of light (the door beacon's shader, pushed away from the
  camera past his leant-back head so his sprite draws in front of it) and a pulsing red point
  light, at his feet through every hop and his escape.
- **A clean screen:** no sponsor box and no "TRAP THE STRANGER..." goal line; the controls line
  up top, the spirits bottom-left. The clue letter no longer comes up as a minimap (`MouseTrapLetter.cs` and
  `ClueMinigame`'s `BeginBoard`/`SetBoard`/`EndBoard` are gone), so `EaglePose` fits the
  island in the whole picture, in the middle.

---

## 25. The final game in two stages: the spirits' powers and the sea

**Files:** `Assets/LighthouseMouseTrap.cs` (the two stages, powers, HUD), `Assets/MouseTrapBoard.cs`
(the rules), `Assets/MouseTrapSea.cs` (stage two's board), `Assets/MouseTrapMarks.cs` (the powers'
marks), `Assets/MouseTrapField.cs` (`IHexField`, what both stages' ground offers),
`Assets/MouseTrapWalls.cs` (`Lower`, `SetAlpha`), `Assets/MouseTrapLightning.cs` (tinted strikes)

- **Flow:** stage one is the island as before, with smaller hexes (`hexRadius` 7.5 m, down from 10:
  426 hexes, the middle 7 steps from the shore). It always ends in
  stage two: shut in, he breaks free and dives for his boat from the water hex nearest him (depth 1,
  by the coast); reaching the shore, he is already afloat and starts `EscapeLead` (2) hexes further
  out. Only the sea can be lost; TRY AGAIN restarts the sea from the same start with the spirits
  renewed (`ResetRound` per stage). Without a sea (no ocean in the scene) the old single-stage
  ending is kept.
- **Between the stages** (`Phase.StageBreak`, 3.6 s): the island's seams (`seam` material's
  `_Color` alpha) and walls/house glows (`MouseTrapWalls.SetAlpha`) fade over 1 s, then the island
  is raised whole (`Island.Raise`) and its walls put away. `CurrentStage` flips at the start, so
  `Field`, `Board`, `Walls`, `Marks` and `EaglePose` all switch at once and `AimCamera`'s easing
  does the zoom out (pitch 62° on the island, 70° on the sea). The fog is thinned again for the
  farther view (`ThinFog`). The sea's outlines ripple out from the coast (`MouseTrapSea.Reveal`,
  1-3 s) and he dives (or glides) to his start; his boat appears under him as he lands.
- **The sea's board** (`MouseTrapSea`): its own `HexGrid` round the same origin, hexes
  `SeaHexScale` (2x) the island's, so after the zoom they read about as big on screen. A sea hex is
  land when any of 19 sample points is above the sea (the island's ground, or a downward raycast
  hitting the islet, docks, rocks). Cells = the land hexes over the island plus every hex within
  `SeaRings` (7) of them, filled breadth-first so every exit sits exactly 7 deep; land
  inside the band is wall; exits are water cells with a neighbour off the board. Because land
  hexes stay in `Cells` as walls, `MouseTrapBoard.IsShore` makes only the rim an exit. Outlines are one
  mesh of flat ribbons (1.2 m, rim 2.6 m in red) at `WaterTop` (sea level + wave amplitude + 0.2),
  additive on a copy of the seam material: lifted over the waves rather than drawn in the water
  shader, which at the eagle's distance reads the same. Vertex alpha per edge carries the reveal.
- **The rules** (`MouseTrapBoard`, all deterministic for a seed; the old path draws the same
  numbers): `Turn`; `StrikeLife` (sea walls fade after 6 of his turns, `Faded` lists them; on the
  turn that shuts him in nothing fades: `EndTurn` checks the outcome first, so the walls that
  trapped him stay on the board instead of sinking as he is caught);
  `Strike(hex, lasting)` for the bolt and the reef; sticky hexes (`Splash`, `Spill` growing a ring a
  turn, `Spread`) where every step in costs him a turn (`StepKind.Stuck`); `Guard` (guarded shore
  is no exit; he waits there, `StepKind.Waited`, and is trapped only when no shore at all is
  reachable); `Push` (away from the exits); `GustEvery` (every 3rd: two steps that turn, `GustNext`
  warns); `Foresee`/`PredictStep`/`SuggestStrike`; the search's `waits` (free strikes).
- **Powers** (keys 1-4 in `Spirits` order, Q cycles, again to go back to the light; uses per
  stage `PowerUses` = Orca 1, Panther 2, Iguana 2, Antelope 1, pips under each head):

  | Spirit | Island | Sea |
  |---|---|---|
  | Orca | Shore patrol: a shore hex and the shore beside it, 3 turns | Breach at/next to him: knocked 2 hexes back, no turn |
  | Panther | Blue bolt sinks the hex (`Island.Sink`), no turn | Reef: a rock that never fades |
  | Iguana | Potion: hex + 6 neighbours sticky | Slick: spreads 3 turns |
  | Antelope | Foresight: `SuggestStrike` glows, arrow follows the aim (`PredictStep`), no blunder, no turn | His three-sided die (`TwentyOneDieArt`): 1 nothing, 2-3 free walls |

  The rules apply on `TryStrike`; the world shows it on `Impact` after the spirit's own charge;
  `Resolve` gives him his turn unless the power costs none. `MouseTrapMarks` draws puddles/slicks,
  patrol floors and circling fins, reefs, foresight, the aim's preview (red where a power can't go),
  the potion's flight and the breach.
- **Debug:** the debug menu (\`) has a FINAL GAME section whose "Win the final game" button, live only
  while the game runs, calls `LighthouseMouseTrap.DebugComplete`: straight to the winning line, the
  credits and home, from either stage. The window closes itself so the ending plays.
- **Starts:** `Spawns` are nine hexes 5-6 steps in from which `StrikesToTrap` (8 strikes, reach 3,
  breadth 10, budget 8000) finds a sure trap when the first `SpawnFreeStrikes` (2) are the panther's
  bolts (`waits` = 2). The search ran over all 135 hexes at least 4 deep (a few minutes in the
  editor); the world tests prove the nine again and play one out, bolts first.
- **Tuning** (a throwaway bot in the editor: each turn `SuggestStrike` with 5 strikes, reach 3,
  breadth 6, budget 300; die on turn one, reefs next, slick when he is 3 from the rim, breach at 1;
  12 seeded games per row, sea of 670 hexes, 528 water, 90 exits):

  | Sea walls last | Gusts | From the coast (shut in on the island) | 3 out (got away) |
  |---|---|---|---|
  | 4 turns | every 3rd | 9/12 | 6/12 |
  | **6 turns** | **every 3rd** | **12/12** | **10/12** |
  | 8 turns | every 3rd | 12/12 | 11/12 |
  | forever | every 3rd | 12/12 | 11/12 |
  | 6 turns, no spirits | every 3rd | 6/12 | 2/12 |

  So 6 and every 3rd: winnable, the spirits roughly double the catches, and trapping him on the
  island is worth it. A person picks strikes less well than the search, so it plays harder than the
  bot's numbers.

- **Countdowns and Orca's warning:** on the sea every wall of light carries a number, projected over
  it in OnGUI on a dark tag: `MouseTrapBoard.TurnsLeft`, the turns it still holds (`SeaWallTurns`, 6,
  when raised; `Countdown(hex)` is -1 for reefs and on the island, where nothing fades). Blue, gold
  at 2, pulsing red at 1. The first time the sea's stage begins (once a game, not on TRY AGAIN) a card
  under the stage name shows Orca's head and "OLLIE WEAKENED US! OUR POWERS ONLY LAST FOR 6
  TURNS." with a line on the numbers, for `WarningTime` (7 s); it doesn't hold up play.

---

## 26. End credits

**Files:** `Assets/EndCredits.cs`, `Assets/TitleBanner.cs` (the title screen's banner, shared with
`TitleScreen`)

- **The roll:** after the winning line, on black, the title screen's banner rises from the bottom
  of the screen: the orca leaping from behind the parchment scroll with "The Magic of Moore Isle",
  drawn by the same `TitleBanner.DrawOrca`/`DrawScroll` the title screen uses (art pixels of 4 screen
  pixels at 720p; the scroll blown up to the biggest whole multiple, up to 3, that fills no more than
  half the width). Under it, 40 art pixels down and 16 apart, Programmers (Ted Sha, Eshan Agarwal),
  3D Artist (Xander Kucsak), Artists (Alex Wilkins, Maxwell Hite), Special Guest Artist (Reece
  Parrish) and Music & SFX (Brayden Asher, Nathan Tamassia, Wyatt Leeth), each role in blue and its
  names in cream, one a line: the first where the pen stands after the role and a space, the rest
  under it (8 art pixels a line, `CreditHeight`), each credit centred on its role plus its longest
  name and at most 200 art pixels wide (`CreditWidth`), so it clears the stickers; then 48 art pixels down a gold
  THANK YOU FOR PLAYING at twice the size. It all rises 16 art pixels a second from behind a black
  strip along the foot of the screen that holds the skip hint, a whole screen pixel at a time (it
  used to step a whole art pixel, only 16 times a second), so it glides at the game's frame rate.
- **The end:** the roll stops with the thank-you in the middle of the screen and holds it 2 s; then a
  black overlay fades in over 1.6 s, holds black 0.6 s, and the caller's done runs: the final game
  goes home, the scene reloads and the title screen fades in from black. Any key or click (after the
  first 0.4 s) jumps straight to the fade.
- **Coming home** (it used to pop straight back in): the credits' music fades out with the fade to black
  (`GameMusic` wants silence once `EndCredits.IsFadingOut`) and the ambience goes with it
  (`EndCredits.Darkness`). Going home, the final game keeps the screen black (its `Phase.Home` draws
  black at depth -950, covering the frame between the credits coming down and the reload) and calls
  `TitleScreen.ComeHome`: until the next title starts fading in (`OnTheWayHome`) no music plays and the
  ambience is silent. That title holds black 0.6 s (`HomecomingHold`, the fresh scene settling), then
  fades in over 2.5 s (`HomecomingFade`, eased), the title music rising over the same 2.5 s and the
  ambience with the picture (`TitleScreen.Darkness`). The real culprit was the reload's long first
  frame: its unscaled delta time (seconds of loading) finished the title's fade and the music's in one
  step. The title's fade and the music's levels now step at most 1/30 s a frame.
- **Drawn on top:** `GUI.depth` -950, set before the repaint-only early return. Unity sorts the GUI
  scripts by the depth each sets on every event, so a depth set only on repaint was ignored and the
  final game's own black fade (-60, set the same way) covered the credits: a black screen until it
  went home. `LighthouseMouseTrap` now sets its depth first too.
- **Stickers:** Orca, the magician and Iguana down the left edge, Panther, Antelope and Ollie down
  the right, from their dialogue portraits. Each is made once when the credits start: the portrait's
  drawn part is read back through a render texture (so its texture needn't be readable), point-sampled
  to fit 96 texels, and laid on white paper cut 4 texels round every solid texel (a disc stamp), its
  outermost paper texels a shade darker for a die-cut edge. They stand 24% of the screen's height
  at 11.5% in from each side and 20/50/80% down, each at its own slant (-11° to 12°) under a soft
  black copy of itself, and are slapped on one after another from 0.6 s, 0.35 s apart, landing from
  1.6x their size with a little overshoot (ease-out-back). Once on, each rocks: every 0.75 s
  (`StickerRock`) it tips 6° the other way about its own slant, snapping over 0.12 s, neighbours in
  opposite step (`StickerAngle`).

---

## 27. Controls: mouse + keys

**Files:** `Assets/ControlSettings.cs`, `Assets/CameraFollow.cs`, `Assets/ShellMinigame.cs`,
`Assets/WorldHatStage.cs`, `Assets/DolphinWordPuzzle.cs`, `Assets/LighthouseMouseTrap.cs`

- **One scheme:** the game plays with the mouse and keys; the old KEYBOARD ONLY mode (no mouse at
  all, the camera turned with J/L at a TURN SPEED) is gone, with its setting, its J/L turning and every
  hint written for it. Every mouse handler (pause menu, title, dialogue choices, inventory, 21 table,
  credits, final game, hats, statue) reads `ControlSettings.Mouse`. KEYBINDS and the landing CONTROLS
  panel list the one set of bindings. Keys still do what they did alongside the mouse (A/D on the
  hats, the statue's arrow cursor, Z/X zoom in the final game).
- **The cursor and the camera:** a manager running last (`DefaultExecutionOrder(1000)`) locks and hides the cursor
  while the player roams free (`ControlSettings.Roaming`: no title, pause, conversation, minigame or
  inspection) and the window has focus, and frees it whenever something wants the pointer or Alt is
  held (for the backpack). From the frame after it locks (`IsLooking`), `CameraFollow.Look` turns the
  view 0.12° per pixel of mouse movement times MOUSE SENSITIVITY: left/right orbits the player,
  up/down tilts the view between 8° up (`MinPitch`) and 35° down (`MaxPitch`); steeper than that the
  upright sprites looked flat. The camera orbits at the same distance down to 3° above the head
  (`CameraFloor`); looking further up it stays there and the view tilts up instead, so it never goes
  into the ground. The debug menu keeps its own cursor.
- **The final game with the mouse:** pointing at a hex aims the light there (the ray from the
  camera meets the board's middle height, then again the found hex's top), a click strikes it, and
  a click on a spirit's head (`SpiritRect`, as DrawSpirits lays them out) calls on it. The wheel,
  or Z / X (and + / -) with the keys, zooms: `ZoomedPose` slides the eagle's pose towards the aimed
  hex, same angle, down to 35% of its distance (`ZoomNear`), easing there; the sea's stage starts
  zoomed out.
- **Hats with the mouse:** in the window the pointer picks the hat still down under it (only when
  it moves, so a parked cursor never fights A/D), a click lifts it, and a click on NEXT ROUND /
  RETRY ROUND presses it (`RectTransformUtility` on the overlay canvas). Outdoors a click on a hat's
  projected bounds chooses it from anywhere.
- **The statue with the keyboard:** a pulsing gold cursor sits on a tile; the arrows move it (up and
  down to the nearest tile in the other row), Enter or Space picks the tile up (it floats above the
  cursor) and puts it down where the cursor is (they swap; Esc puts it back). Typing a letter moves
  a bank tile with it (or a loose one from the answer) onto the cursor's slot and steps to the next
  slot to fill; Backspace sends back the slot's letter (or the one before), Delete the slot's own.
  WASD would type letters there, so only the arrows move. A short gold note says why a key did
  nothing ("NO Z LEFT", "THAT LETTER IS LOCKED IN"). Mouse dragging works alongside.

---

## 28. Menus and settings

**Files:** `Assets/SettingsPanel.cs` (with `FrameRateSetting`), `Assets/TitleScreen.cs`, `Assets/PauseMenu.cs`

- **Title:** SETTINGS, PLAY and EXIT in a row under the scroll, PLAY in the middle (picked at the
  start), 12 button pixels apart (room for the "> <" arrows). The row is drawn at 0.6 of the title's
  pixel size (`ButtonScale`, whole screen pixels), so it stays a modest strip rather than filling the
  bottom of the screen. A/D (arrows) step along the row as it stands, Enter presses, the mouse clicks. SETTINGS swaps the orca,
  scroll and buttons for the settings page; Esc or BACK comes back with SETTINGS picked.
- **Pause:** PAUSED over RESUME, SETTINGS, KEYBINDS and HOME (W/S, Enter, or clicks). SETTINGS
  and KEYBINDS swap in their page; Esc or BACK goes back to the buttons, Esc there resumes.
- **The settings page** (`SettingsPanel`, one class both menus own): a dark wooden board under a
  parchment banner with its page's name, 136 x 135 art pixels at the biggest whole-number scale that
  fits (3x at 720p), in three pages, top to bottom:
  - *SETTINGS*: the GRAPHICS button, the SOUND button, MOUSE SENSITIVITY (25%-300%), BACK.
  - *GRAPHICS*: MAX FPS (`FrameRateSetting`, the old pause-menu key and stops), VSYNC (OFF / ON,
    `Settings.VSync`; on, `QualitySettings.vSyncCount` 1 and no frame cap, MAX FPS reading VSYNC
    while its stop waits saved), BRIGHTNESS (`BrightnessSetting`), BACK. The tallest page; every
    board is its height, BACK in the same place on each.
  - *SOUND*: SFX (`SfxSetting`, everything `GameSfx` plays), AMBIENCE (`AmbienceSetting`, the
    island's surf, wind, rain and thunder) and MUSIC (`MusicSetting`), each 0-100% in tenths,
    default 80%, BACK. All three are `VolumeSetting`s, one PlayerPrefs key each. Changing SFX plays
    a short sound at the new volume.
  The page buttons are full-width boxes with an arrow at the far end. The mouse drags sliders and
  clicks buttons (a button goes on release); the keys work too but no hint line says so any more:
  W/S pick a row (gold title, ">"), A/D change it (D also opens a page button), Enter flips a pair,
  opens a page or presses BACK. BACK, or Esc
  (`SettingsPanel.Escape`, which both menus ask first), on GRAPHICS or SOUND comes back to the main
  page with the button that led there picked; on the main page they close the settings. Changing page,
  the board slides 60% of its width to the side as the next one comes in from the other, crossfading
  over 0.25 s (whole boards move, so nothing needs clipping). Everything applies and saves at once.

---

## 29. The final game's music

**Files:** `Assets/MouseTrapMusic.cs` (`MouseTrapScore`, the cue sheet and the mixer; `MouseTrapMusic`,
the player), `Assets/Editor/MusicImport.cs`, `Assets/Resources/Music/pt1MouseGame.wav` and
`pt2MouseGame.wav` (48 kHz stereo), hooks in `Assets/LighthouseMouseTrap.cs`

- **The cue sheet** (both clips 160 BPM, a beat every 0.375 s; found by beat tracking, bar-by-bar
  similarity and spectrograms of the files):

  | Clip | Time | What |
  |---|---|---|
  | pt1 | 0:00-0:29.04 | build-up, once, fading in over 3 s (first beat and bar line 0.114 s) |
  | pt1 | 0:29.04-end (1:17.04) | loop: 48 s = 32 bars, so the beat and the 8-bar phrases run on; the end's riser leads back into the pickup and the hit at 0:30.11 |
  | pt2 | about 0:08-0:11.514 | the turn from stage one: entered a whole number of beats before the drop (first beat 0.264 s) |
  | pt2 | 0:11.514 | the drop (a bar line) |
  | pt2 | 0:11.514-1:23.514 | loop: 72 s = 48 bars, drop to the final chord |
  | pt2 | 1:22.014-1:23.514 | its last bar, the way into the ending |
  | pt2 | 1:23.514-end | the final chord and its ring-out (the chord's attack is at 1:23.5, so the ending starts there, not at 1:24) |

- **Game hooks:** pt1 fades in as the island splits (`Setup`). As a strike lands (`Impact`, not on
  the click, so aiming at the winning hex gives nothing away) the game asks the board how his turn
  will end (`MouseTrapBoard.NextTurn`, no dice) for powers that give him a turn now. Ending stage one
  calls `ToSea(dropIn)`, dropIn = strike delay (0.8 s) + his leap if he got away (1.1 s), or
  TRAPPED! and the orb's cutscene if he is shut in (`OrbBreakTime`, 3.6 s), + `StageTurnHold` (2 s). Catching him for good (in the fog) calls `ToEnding(0)`, with the lightning;
  the sea's trap leads into the fog and leaves the music alone. `MouseTurn` and `BeginEnding` ask again
  as a fallback (each works once).
  Shut in, TRAPPED! shows for `CaughtBeat` (1.2 s), then the orb's cutscene (section 32), never cut
  short. Stage one's hold then lasts `StageTurnHold`, or with music until the drop is heard
  (`SecondsToDrop` at or below 0; at most 6 s more), so `BeginStageBreak`, where the view starts
  pulling out over the sea and the map expands, lands on the drop: about 0.8 s after the cutscene
  when he is shut in, about 2 s after his leap when he got away (give or take half a beat).
- **The turn into pt2:** on the next pt1 beat at least 0.25 s off, pt2 comes in N beats before its
  drop, N the whole number of beats that best fills the rest of dropIn (8 for a trap, so it enters at
  0:08.5, its big hit), so pt2's beats fall on pt1's and the drop lands on a beat. The two crossfade
  at equal power over the 0.25 s before that beat.
- **The ending:** on the next bar line (late enough for the chord to be at least `lead` off) pt2
  crossfades at equal power, over the 0.25 s before it, into its last bar (1:22.014): the bar the
  file itself leads into the chord with, so the chord comes as written, a bar later. When the loop
  reaches the chord no later by itself (or is already in that bar) it just stops looping.
- **Sample-exact playback:** Unity can't loop a clip between two points, and scheduled sources drift
  from the game when it pauses, so the clips are copied out once (`GetData`, 16-bit, about 32 MB, and
  Unity's own copy unloaded) and `MouseTrapScore.Render` mixes them in `OnAudioFilterRead` on an
  AudioSource that plays a silent carrier clip. Up to three voices (linear interpolation for the
  output rate). Each fade has a curve: straight for a loop (a copy of the voice one loop earlier
  starts 20 ms before the end; two copies of the same music sum to one), equal power between
  different music (loudness holds), smoothstep out of silence (the 3 s fade-in). A fade cut short by
  another starts from the gain it had (`Fade` converts it to the new curve), so nothing jumps.
- **Clock:** the audio thread publishes samples played, the drop's sample and a Stopwatch stamp
  once a block; `SecondsToDrop` adds the DSP buffer latency (`GetDSPBufferSize`) and the time since
  the block (at most one block), and is NaN when it can't say. It plays on through the pause menu
  (a drop that comes while paused has simply passed when play resumes, and nothing waits for it).
  No blocks for 0.5 s (no audio device) means NaN, so the game falls back to its own timing.
- **Import** (`MusicImport`, files under `Assets/Resources/Music/`): Decompress On Load (else
  `GetData` can't read it), Vorbis 0.8 (decodes in step with the WAVs, checked to the sample), preserve
  sample rate (the times are in the clips' samples), no preload, load in background:
  `MouseTrapMusic` starts loading when the game begins and copies the clips out during the black fade.
- **Tests:** `MouseTrapMusicTests` plays the score on 1 kHz stand-in clips (fade-in, loops, the turn's
  beat and entry, drop time, ending by way of the last bar, flow-through, pause, click-free fades)
  and checks the imported clips; `MouseTrapWorldTests` checks the cues, dropIn and the hold with a
  stand-in `IMouseTrapMusic`. The game only makes its own music in play mode, so edit-mode tests run
  silent on its own timing.

---

## 30. The final game's third stage: the fog

**Files:** `Assets/LighthouseMouseTrap.cs` (`BeginDarkBreak`, `TickDarkBreak`, `StartHunt`, `Spot`, `TurnBeam`,
`RefreshLight`, the shard, the lighthouse's beams), `Assets/MouseTrapDark.cs` (the rules),
`Assets/MouseTrapFog.cs` (the fog and the lit floors), `Assets/MouseTrapBoard.cs` (`Glare`, `HoldsCourse`,
`SneakTo`), `Assets/MouseTrapMarks.cs` (`ShowGlimmers`, `AddFlare`), `Assets/MouseTrapLightning.cs` (`DrawOver`)

- **The story:** the statue's riddle is "A SAILOR'S NIGHT GUIDE": the lighthouse. Shut in on the sea,
  Ollie isn't done: the broken orb's mana spills out as a fog over the sea, he vanishes from his cage
  into it, and the orb's shard still glows (section 32). The lighthouse does what a lighthouse does in fog: its own turning beam comes back on and
  sweeps the sea, and wherever light falls the fog lifts. Find him, then corner him in the beam.
- **Flow:** TRAPPED! holds `TrappedHold` (1.4 s), then `Phase.DarkBreak` (5.6 s): Ollie's card ("I'M NOT
  DONE JUST YET!") while the board is rebuilt `DarkRings` (3) rings deeper; the shard rises over his head (deep-blue tint,
  the sea's walls dimming to 30%; if he got away from the island the orb trembles and bursts here first,
  by 0.4 s); he vanishes from the cage in a blue flash; the fog rolls out; the
  scene's `LighthouseBeam` is woken (its own clock stopped, the game turning it) and swings onto his
  empty cage. No card from Orca in this stage; the hunt's objective line says what to do.
- **The beam:** a wedge `BeamWidth` (20 degrees) wide from the lantern over the whole board; after each of his
  turns it turns one notch clockwise seen from above (18 notches round). The drawn beam swings there at
  60 degrees a second.
- **The hunt** ("FIND OLLIE: WATCH FOR THE SHARD'S GLOW", in icy blue): he is hidden on a hex the shard
  picked (`MouseTrapDark.Hide`: 4 to 8 hexes from the cage, at least `LurkDepth` (6) steps from the exits,
  3 from the light, and out of the beam's next `HideTurns` (4) notches). The light fires **flares**
  instead of walls: anywhere on the board but a wall, each lighting its hex and neighbours for good,
  raising no wall (a glowing ball hangs over it). Each of his turns he slinks one hex
  (`MouseTrapDark.Lurk`, `MouseTrapBoard.SneakTo`): to the dark neighbour furthest from the light (the
  beam's next notch counting as light), never nearer the rim than `LurkDepth`; he never escapes while
  hiding. After each of his turns (and at the start) the shard **glimmers**: a blue floor on an open hex
  within `GlimmerReach` (3) of him, by the dice; the last 3 stay up, the newest brightest. The orca's
  breach can't be aimed (nothing to aim at); reef and slick only in the light; the antelope's die gives
  free flares. Light falling on his hex (a flare on or beside him, the beam turning onto him) finds him.
- **The chase:** "THERE HE IS!" and Ollie's card ("CURSE THAT LIGHT! YOU'LL NEVER TAKE ME!"). He is
  seen from now on, the shard lighting `OrbLight` (2) hexes round him, and he makes a beeline for the rim:
  one hex a turn by the shortest way, no blunders, holding his course (`HoldsCourse`), shunning the beam
  (`Glare`). The light raises walls of light again, only on lit hexes (beam, flares, walls, the shard's
  light), each lighting its neighbours. Every way out through the beam: caught in the light where he
  stands ("CAUGHT IN THE LIGHT!", the beam swings onto him). No way at all: shut in. The rim: he gets
  away; TRY AGAIN restarts the hunt from where he hid, the beam on his cage again.
- **Tuning** (a throwaway sim on the real board, 40 random cages): the hunt with a bot firing a flare
  at the newest glimmer took 2.5 turns on average (most 1-3, a tail to 9); a greedy chase bot (walls on
  lit hexes within 4 of him) caught him 29 of 40 times in about 6 turns. In the real game with a naive
  bot that only blocks his next hex, 6 seeds: hunts of 1-12 turns, chases of 6-16 turns, all escaped,
  so it takes real cornering, and the spirits help. Before, the stage could end in 2 turns.
- **The fog** (`MouseTrapFog`): one veil mesh, a fan per hex, `Lift` (7 m) over the lit height, deep
  blue (0.04, 0.09, 0.22) at 0.8 alpha so the grid and the rim show faintly; each hex fades over 0.2 s; lit hexes get a soft
  rim-bright floor light. It draws at `Transparent + 50`; what must read over it is moved to `OverFog`.
- **Fixed alongside:** the music changes when the strike that ends a stage *lands* (`Impact`), not on
  the click, so aiming at the winning hex gives nothing away; shut in while stuck in the potion he is
  caught on that turn; the potion's puddles are opaque toxic-green goo with a dark rim and bubbles, so
  they never read as walls of light.

---

## 31. The game's music

**Files:** `Assets/GameMusic.cs`, `Assets/MusicSetting.cs`, `Assets/Editor/MusicImport.cs`,
`Assets/Resources/GameMusic/` (MainMenu, Overworld, PotionHunt, HatGame, TwentyOne, Credits), `Assets/SettingsPanel.cs`
(the MUSIC row), `Assets/MouseTrapMusic.cs` (its volume)

- **What plays when** (`GameMusic.Choose`, most important first): the end credits, Credits, until they
  fade to black; the final game, the credits' fade to black and the way home after them, nothing (the
  final game has its own score, section 29; home after the credits, see section 26); the title screen and the opening's boat ride,
  MainMenu; the magician's hat trick (`MagicianEncounter.TrickUnderway`: from leaving his room for the
  trick until it closes, windowed or out front), HatGame; the game of 21 (`TwentyOneGame.IsOpen`),
  TwentyOne; the potion hunt while it is being played (`ClueMinigame.HuntPlaying`), PotionHunt;
  anything else, Overworld.
- **Playing:** each track loops whole (they are 27-70 s loops, 48 kHz stereo, from the composer's
  WAVs). Two AudioSources: on a change the old track fades out over 1.2 s while the new one fades in
  over 1.5 s from its start; going back before the old one has faded brings it back up where it is;
  the overworld resumes where it left off. One object for the whole game (`DontDestroyOnLoad`, made when
  play starts), so HOME and the ending's reload don't cut it. It plays on while the game is paused,
  so a change on the settings' SOUND page is heard at once.
- **Levels:** `Gains` even the tracks out by their RMS (credits -13.8 dB, hats and potions -16, overworld
  -16.7, 21 -17, menu -25.6): the loud ones down to about -20 dB, the quiet title music at full. All of
  it times the player's MUSIC volume.
- **MUSIC volume** (`MusicSetting`): a slider on the settings' SOUND page (title screen and pause
  menu), 0-100% in tenths, default 80%, saved in PlayerPrefs (`Settings.MusicVolume`). The final game's
  score (`MouseTrapMusic`) follows it too, scaling its rendered samples on the audio thread.
- **Import** (`MusicImport`): `Resources/GameMusic` streams from disk as Vorbis (quality 0.7), loaded in
  the background, so the loops never sit decompressed in memory; the final game's two clips keep their
  decompress-on-load settings, since its score reads them sample by sample.

---

## 32. Ollie: the third draft of the story

**Files:** `Assets/StoryScript.cs`, `Assets/OpeningPhoneCall.cs` (with `TitleScreen.cs` and
`OpeningVoyage.Held`), `Assets/StatueOllie.cs`, `Assets/OllieFigure.cs`, `Assets/RiddleCard.cs`,
`Assets/OllieVanish.cs`, `Assets/StoryDirector.cs`, `Assets/OrbMagic.cs`, `Assets/LighthouseMouseTrap.cs`
(`Phase.OrbBreak`, `SetVillainArt`, the shard), `Assets/Dialogue.cs` (`Speaker.Ollie`,
`Speaker.OllieWithOrb`, portraits), `Assets/Sprites/al_cachudOrb.png`, `Assets/Resources/Story/`
(`Phone.png`, `Orb.png`)

- **The story:** Ollie phones the player at the start and sends them to find out whether the guardians
  were really killed, reminding them that "a lighthouse is a sailor's night guide". He turns up by the
  Orca statue mid-game, and at the lighthouse he is the one holding Panther's orb: he is after the
  islands' profits and called the player in as a distraction. Al Cachud is gone as a character and
  Ollie wears his art: `Speaker.Ollie` (`al_cachud.png`) and `Speaker.OllieWithOrb` (`al_cachudOrb.png`,
  same pivot, 512 px at PPU 192 so the same size), both named OLLIE. The enum's numbers are unchanged,
  so serialized speakers still read.
- **The phone call** (`OpeningPhoneCall`): when the title is dismissed the screen fades (0.6 s) into a
  dark room (`Resources/Story/dark_room.png`, fitted inside the screen on black), and the phone
  (`Phone.png`, two frames stacked: one ring arc, two) rings on the lit spot of its floor, 0.32 of the
  room's height in whole art pixels, in bursts (flipping every 0.12 s for
  1.2 s of every 2 s, buzzing a pixel sideways) over "[E] OR [CLICK] ANSWER" (Enter answers too). Answering plays `PhoneCall` (six short lines, so none crowds the box)
  with Ollie's own portrait (`al_cachud`), while the phone rises over 0.35 s from the floor to the
  middle of the room, clear of the dialogue box, its arcs flipping 6 times a second as his words come
  (`TalkFrame`) and still between lines. The boat waits where it set
  off (`OpeningVoyage.Held`) until the call ends; Esc hangs up at any point and the boat sets off.
  The room hides the camera's flight down to the boat; when the call ends the boat sets off at once,
  and the room holds 0.3 s, then fades off over 1.2 s onto the boat already under way.
- **The final game's labels:** the plain wall of light is only labelled on the island
  ("LIGHTHOUSE: WALL OF LIGHT / OR CALL ON A SPIRIT WITH [1-4]"); on the sea and in the fog it goes
  unlabelled (the old "ON THE WATER IT FADES..." and "ONLY WHERE THE LIGHT FALLS..." hints are gone).
- **Ollie at the statue** (`StatueOllie`, `OllieFigure`): from the player's first talk with a second
  guardian (Antelope out of his door, Iguana's door opened, Panther visited, or that guardian's clue
  word in the bag; checked every 0.5 s) he stands 2.6 m out from the statue, to the side away from
  Orca's waiting spot: a 2.5 m billboard (`OllieFigure.Height`, also at the lighthouse) that darkens in shadow like the player. "[E] TALK" within 2 m
  plays `OllieAtStatue` (the fog line) as often as wanted; during the potion hunt he waves the player
  off (`BusyNotice`). Opening the statue while he is there, or solving it, sends him away for good.
  He is a child of the story director, so a reload or HOME clears him.
- **The riddle card** (`RiddleCard`): once the anagram is solved, a parchment card in a dark-wood
  frame over the dimmed game shows the riddle (`RiddlePoem`, "In the dark I shine...") and, smaller and
  fainter, `RiddleHint` ("think back to the start of the game"). E, Enter, Space, Esc or a click closes
  it after 0.4 s; then "A sailor's night guide....." and the choice, as before.
- **At the lighthouse** (`StoryDirector.Confront`, `OllieVanish`): Ollie waits holding the orb; the
  camera swings round to him and `LighthouseConfrontation` can't be skipped. After his last line
  (`OllieVanishLine`) the box closes: he turns to the plain sprite, the orb (`Orb.png`'s four frames
  cycling, 0.7 m, `OrbMagic.Glow` and a blue light) floats up from his hands over his head in 0.5 s,
  shakes harder and harder and bursts at 2.4 s (`OrbMagic.Burst` and a flash of light), and he and the
  orb are gone at once; the cutscene ends at 3.2 s. Then Orca shouts the player's name and the player
  answers "I'm on it." (`LighthouseAfterVanish`); Orca fades out to gather the guardians and stops
  following for good, so the player climbs the lighthouse alone, through its door.
- **The orb breaking** (`LighthouseMouseTrap`, `Phase.OrbBreak`): stage one shows Ollie holding the orb.
  Shut in on the island, TRAPPED! shows for `CaughtBeat` (1.2 s), then a 3.6 s cutscene
  (`OrbBreakTime`; no input, letterbox bars): the view eases in to 34 m from his hand, the orb in it
  (`OrbMagic` frames over the one in his sprite, at `HandAt`) trembles from 0.26 s, playing faster,
  and cracks at 40%, 65% and 85% of the way; at 2.6 s it bursts (`OrbMagic.Burst`, 2.6 m, a pale-blue
  screen flash over 0.5 s and a light spike) and his sprite and red outline swap to the plain one
  (`SetVillainArt`, sized from the sprite's bounds). A shard is left by his hand: a 12x15 pixel sliver
  in four blues with a soft halo, `OrbMagic.Glow` and a light; it floats there on the sea and rises
  over his head in the fog. Then the stage break, on pt2's drop (section 29). If he gets away from
  the island there is no cutscene: he keeps the orb on the sea and it bursts at the start of the fog.
  It plays once a game (`OrbBreaks`): TRY AGAIN keeps the orb broken; a new game starts with it whole.
- **The fog in blue** (section 30): the broken orb's mana is the fog. Fog (0.04, 0.09, 0.22, 0.8),
  lit floors (0.72, 0.88, 1) x 0.9, glimmers (0.3, 0.6, 1), the shard (0.45, 0.75, 1), the objective
  line (0.72, 0.9, 1), the fog break's tint (0.04, 0.12, 0.4).
- **`OrbMagic`:** the orb's art and magic, shared by both cutscenes: `Frame`/`FrameAt`/`FrameUV` for
  `Orb.png`'s 2x2 sheet (6 frames a second), `Glow(parent, radius)` (a loop of sparks drifting up),
  `Burst(scene, at, radius)` (a one-shot blast that destroys itself): white pixel sparks tinted in
  `Blues` on `Sprites/Default`.
- **The guardians:** Antelope's two tasks (section 18), Iguana's grimoire before her potions (section
  17), Panther asks for his wand and points to the forest behind his house (his gravestone is still
  read on the way). What they say after their minigames is unchanged.
- **Art imports:** new art is point filtered, without mipmaps or compression; what code loads at
  runtime lives under `Resources` (`Story/Phone`, `Story/Orb`, `Dice/dice1-3`).

---

## 33. Sound effects and the island's ambience

**Files:** `Assets/GameSfx.cs`, `Assets/IslandAmbience.cs`, `Assets/Resources/Sfx/` (the WAVs as
delivered by Brayden Asher, Nathan Tamassia and Wyatt Leeth, imported normalized and decompressed on
load), and the callers below

- **One player for every effect** (`GameSfx`): made on the first sound asked for (never outside play
  mode, so EditMode tests stay silent), `DontDestroyOnLoad`, a pool of 12 flat (2D) AudioSources. Every
  cue has its takes and a gain (`Clips`, `Gains`) that levels the normalized clips under the music; all
  of it times the player's SFX volume (`SfxSetting`, the settings' SOUND page), applied every frame.
- **Through the pause menu** every sound plays on (the menu no longer sets `AudioListener.pause`):
  music (`GameMusic`, `MouseTrapMusic`), the ambience and sounds already playing, each following its
  slider as it moves. The game's time stands still, so the ambience's levels and thunder delays hold,
  and held loops (voices, the rolling die) fade out because nothing asks for them.
- **One-shots** (`Play`): a random take, never the same one twice running, some with a little pitch
  jitter.
  - *Footsteps* (`PlayerController`): every other walk frame puts a foot down (3 a second, also on
    the title's scripted walks). A ray down from the player's middle finds what is underfoot within half
    their height plus 0.4 m: grass on `GroundMat` (the island) and `Lighthouse-aiStandardSurface3` (the
    lighthouse's hills) or anything named grass, cobbles on everything else (paths, sidewalks, the
    plaza, docks, rocks); nothing in the air, flying or in the sea. Each collider's answer is cached.
  - *The dig* (`DigSite.Succeed`): every good skill check digs, cutting short the last dig's sound, so
    only the final one is heard out to its thud.
  - *The potion hunt* (`ClueMinigame`): the light-switch click as the walls rise when a hunt starts and
    (softer) every time a border is crossed and a step spent; the potion pickup on each potion; the
    select sound as the alchemist's house lights up on the map once the fifth is found.
  - *21* (`TwentyOneGame`): the die picked up at the start of every turn (and the hidden Dice picked up
    on the island, `PickupItem`), one of three throws when it is thrown.
  - *The hat trick* (`ShellMinigame.ScheduleSwap`): one of three shuffle swishes on every move.
  - *The final game's powers* (`LighthouseMouseTrap`; hand-crafted, see below): the lightning charging
    from the lock-in (`TryStrike`, the light's bolt and the panther's) and cracking down as it lands
    (`Impact`; the panther's 60% as loud), the panther's crumbling rocks on every stage (the hex
    sinking, the reef rising; three takes), the iguana's potion tumbling through the air (`Impact`)
    and smashing as it lands (`Resolve`, StrikeDelay later), the orca's gust of wind (patrol and
    breach; two takes).
- **Hand-crafted effects** (`Tools/Sfx/craft_boss_sfx.py`, `Resources/Sfx/MouseTrap*.wav`): synthesised
  from scratch with numpy/scipy (oscillators, noise, moving state-variable filters, struck modes,
  a little synthetic reverb), seeded so a run writes the same files, mono 24-bit 48 kHz like the
  delivered WAVs. The charge lasts exactly the spirits' charge (0.9 s + a 35 ms tail) and the throw
  the potion's 0.8 s flight, so the strike and the break land in step (`GameSfxTests` checks both
  lengths). Their gains were set by loudest-300 ms loudness against the delivered effects (dig,
  dice throw, potion pickup at about -25 dB after gain), the strike a little louder. Run the script
  (`--plot DIR` draws each clip's waveform and spectrogram) to change one.
- **Held loops** (`Hold`): sound while the owner asks every frame, fade in and out over 0.08 s, and
  stop a frame after it stops asking (a paused game stops asking, so they fade out on pause), so no
  way out of a scene can leave one running. The die rolling while its face cycles (two different takes for the player and for Antelope),
  and the dialogue voices (`Talk`, from `DialogueRunner` while a line is still typing out, so a line
  skipped with Enter makes no sound): each speaker has one of the two babble takes and a pitch (Orca
  1.12, Ollie 0.86, Iguana 1.05, the magician 0.93, Panther 0.9, Antelope 1.08, the player 1), starting
  somewhere along the take; narration is silent.
- **The boat's waves** (`Sail`, every frame the boat is under way: the opening's crossing from when it
  sets off until it is in at the dock, the ferry from boarding until it lands): the fade-in, loop and
  fade-out takes are one recording of the same length, so the fade-in and the loop start together and
  the loop takes over in the fade-in's last 0.3 s, in step. When the boat stops the fade-out take
  starts where the loop is and the loop fades under it over 0.15 s; within 1.2 s of the loop's end (too
  late for the take's own fade) the loop just fades over 1.2 s, as does a boat stopped while still
  fading in.
- **The ambience** (`IslandAmbience`, at the player's AMBIENCE volume, `AmbienceSetting`): surf, rain
  and thunder are still synthesized at startup (there is no recording for them). The breeze is now the two recorded wind takes, each with its own rise and
  fall: they alternate on two sources, the next starting 1.8 s (`WindOverlap`) before the newest one
  ends, so a rise always covers a fall; the level follows the wind (louder and a little higher, 0.92 +
  0.2 x strength, in IslandWind's gusts), and both pause where they are while it is silent.

---

## 34. The boat's sail and foam, the lantern, the jump

**Files:** `Assets/BoatSail.cs`, `Assets/BoatWake.cs` (both put on the starting boat by `OpeningVoyage`
and `LighthouseFerry`), `Assets/PlayerLantern.cs`, `Assets/InventoryHUD.cs`, `Assets/PlayerController.cs`,
`Assets/ClueMinigame.cs`, `Assets/BusyNotice.cs`, `Assets/TwentyOneView.cs`, `Assets/Scenes/SampleScene.unity`

- **The sail rolls up** (`BoatSail`): the boat's square sail (`pPlane1`) is hung once from a pivot along
  its top edge, lined up with its parent, and rolling it squashes it up towards that edge to 8% of its
  height (smoothstepped). The opening rolls it up over the crossing's last 2 s, so it is up before
  SPACE jumps the player ashore (the jump used to go through it); moored it stays rolled. The ferry
  lets it down over 1.2 s as it sets off and rolls it up over the last 1.2 s, so both hops miss it.
- **Sea foam** (`BoatWake`): watches the boat's own flat speed, so anything that moves it foams and
  bobbing at the dock doesn't (under 0.8 m/s, or jumps over 60 m/s). Up to 60 flecks a second off the
  bow (thrown to the sides) and 110 along both sides of the front half, on the sea's surface: its level
  plus the waves as drawn (`OceanWaves.Level + SurfaceHeightAt`; `HeightAt` alone is the waves'
  height above the sea, which put the foam about 1.8 m up in the air), followed every frame so a fleck
  rides the waves instead of floating over a trough or sinking under a crest, each fleck's billboard a
  quarter of its size above it so it sits on the water, scaled by speed up to 9 m/s; white 4 x 4 pixel flecks (URP unlit particles,
  world space, unscaled by the boat), slowed by drag, growing and fading out over about a second.
- **The lantern's glow from behind:** with the player's back to the camera the body hides the
  lantern, so its round glow goes while `PlayerLantern.FacingAway`: `IslandAtmosphere`'s lantern halo
  is hidden, and the light itself is carried 0.9 m out in front of the player (`BehindReach`) instead
  of 0.15 m behind the back sprite, where the lit-sprite shader (two-sided, inverse-square) painted a
  bright round spot on it. Its light still falls on the ground round the player, and both come back
  as soon as they turn round (front or side sprites).
- **The lantern's slot glows** (`InventoryHUD.DrawLanternGlow`): while the lantern is held, three
  rings of warm light (fainter outwards, corner pixels left out) breathe round its slot's frame.
- **The jump:** gravity pulls twice as hard as the scene's (`PlayerController.GravityBoost`): the
  jump peaks about 1.65 m up in about 0.8 s instead of hanging 1.6 s at 3.3 m. During the potion hunt
  `HuntJump` (set with its speed boost) puts the scene's gravity back, so the high jump still clears
  the fences (and still never tops the hunt's light walls).
- **The dock's beacon is gone:** `IslandAtmosphere` used to hang a warm "harbor beacon" point light
  and a halo 3.4 m over the end of the main dock, with no lamp under it: a glowing ball in mid-air.
- **Smaller fixes:** footsteps every other walk frame; the busy notice ("you look busy") draws in
  front of the inventory (`GUI.depth` -50, set on every event); 21 no longer says "THE DIE IS
  ROLLING..." while the die is thrown; Antelope stands 50% bigger in the world (scale 0.6 to 0.9 in
  the scene, feet where they were: his sprite's pivot is at its foot).

---

## Shared rules for crisp pixel art

These apply to the font, inventory, prompt and burn:

1. **Point filtering, no mipmaps** on anything that should look pixelated.
2. **Whole-number scale only.** One art pixel = an exact `n x n` block of screen pixels;
   non-integer scales make some columns wider than others.
3. **Snap origins to screen pixels** (round the position after scaling).
4. **sRGB textures** (`GraphicsFormat.R8G8B8A8_SRGB`) so hand-picked colours look as typed
   in a Linear-colour-space project.
5. **Draw in art-pixel units** (`GUI.matrix` scale, or cap-height font sizes) so layout
   numbers match the art.
6. **Shade with the palette, not effects:** light top-left edges, dark bottom-right edges,
   transparent corners, a 1-pixel hard drop shadow.
7. **Generate textures at runtime from data** (`HideAndDontSave`, `Apply(false, true)`):
   art lives in code, diffs show exactly what changed, nothing to import.
