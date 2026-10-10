# Avatar HUD - what moved onto the avatar, and what was refuted on the way

> **Status:** built and shipped; recorded 2026-09-11, extended 2026-09-28 with lost cells becoming
> ghosts instead of gaps and the dash's colour tint. One reading (which avatar is me) is built with
> no caller yet.

Three readings left the screen edge and went onto the avatar itself: **where the hitbox actually is**,
**how much health is left**, and **how long the damage grace lasts**. A fourth, **which one of these
avatars is me**, is built but has no caller yet (`Docs/Plans/MULTIPLAYER_PLAN.md`). The eyelids were deleted
in the same pass, because they had the same root cause as everything else here.

`Assets/Code/Services/Shared/Avatars/CLAUDE.md` is the standing description. This file is why.

## The measurement the whole thing rests on

| Fact | Value | Where |
|---|---|---|
| Hitbox radius | `avatarScale * 0.3` | `AvatarRules.CollisionScale` |
| Drawn body | `size 1x1`, `scale 1` | `AvatarSettings.asset`, `backgroundTransform` |
| So the ring sits at | **60% of the body's half-width** | 0.3 / 0.5 |
| Health range | 0…16, 0 = immortality | `life-slider` `high-value` |
| Damage debounce | `AvatarRules.DamageTimeout` = 1 s | `GameCycleService` |
| Avatar layer band | `(0, 1)`, root `0.5`, child offsets inside `+0.5 / -0.4` | `AvatarInitData` |
| Cursor owns | `0.0…0.1` | `InframeCursorService.CursorBandTop` |

**The picture used to lie.** A circle of radius 0.3 against a 1x1 square is a little over a quarter of
its area, so a player reading the silhouette as the hitbox overestimated it by more than three times -
and the only place that truth was visible was the editor's own `ColliderOverlayService`. (`CollisionScale`
was 0.4 when this was first measured, 2026-09-11; `Docs/Issues/MOVEMENT_HISTORY.md` §18 brought it to
0.3 six days later and this table is corrected to match, 2026-09-28.)

## What was ruled out, and why

- **JSAB's fill-the-body health.** Not drawable. There is no clipping, stencil or mask anywhere in
  the content path - two materials, per-shape baked geometry - so a partial fill of a body has
  nothing to cut it with.
- **A circular progress bar for the grace window.** Same reason. The catalogue's only partial rims
  are fixed `Half`/`Quarter`/`Eighth` sectors (`ShapeParameters`), i.e. 8 steps, which divides
  neither a second nor 3, 5 or 16 lives.
- **Segments that disappear as lives are spent.** This was the obvious shape and it is the wrong
  one: it leaves ONE dot at 1 HP, destroying the hitbox reading exactly where it matters most.
  Dimming keeps the circle whole for the entire run.
- **An outline around the body**, whether for readability or as the damage flash. Author's call:
  solid colour only, readability is the skin's job and skins are the player's freedom.
- **Health as body size or body alpha.** Both make the avatar harder to see precisely when the
  player is in trouble, and both fight the squish spring and the presence ramp, which own scale.
- **Keeping the eyelids and reshaping them.** A cover shape of any form still has to stay inside the
  body's silhouette, which no skin can promise. See below.

## What was built

- **`HitboxRingMath`** - the ring is the hitbox first, the health second. Count is fixed for a run
  (`k = ceil(20 / lifeCount)`, `N = lifeCount * k`, always in [20, 40] and divisible by the life
  count); health is which dots are lit. Immortality draws a fixed 24.
- **`RingSweepMath`** - one sweep, two directions: the shield ring contracts onto the body over
  `DamageTimeout`, the ping ring expands away and fades. Contraction replaces the arc that cannot be
  drawn, and survives being small on a phone better than a thin arc would.
- **`EyeOpennessMath`** - the eye closes by squashing itself.
- **`AvatarRingStyle`** - ring colours in code until the skin format exists: a live dot is white, a
  spent one near-black. Both opaque - see the two corrections below.
- **`Interface.HitboxRingOpacity`** - one slider, 0 = off, default 0.6. The ring is ON by default and
  levels are balanced for a player who can see it; the slider is legibility and taste, not difficulty.

Layer offsets: hitbox `-0.05` (**under the body**, over the shadow - it is the skeleton the shell
hides), shield `+0.3`, ping `+0.35`. All inside the band.

## The eyelid bug, stated once

Each eye carried two `Square.Fill` children painted in the **body's** colour. The eye was never
closed; it was *covered by a rectangle that matched what was behind it*. That only works where the
body is behind it - and the lid's corners are square while the body is whatever shape a skin likes,
so any overhang paints the body's colour onto the level as two square notches stuck to the avatar. A
triangular body, an eye near the rim, or a rotated avatar each produce it. No lid size avoids it.

Squashing the eye (`visible = 1 - top - bottom`, `posY = (bottom - top) * 0.5 * eyeHeight`) has
nothing to overhang, works for an eye of any form, and costs four fewer inframe objects per avatar.
The still-edge property is what makes it read as a lid rather than as a shrinking eye, and it is what
the tests pin. A tilted lid was not lost: every eyelid transform carried `rotation: 0` and
`AvatarEmote` has no angle field at all.

## Cost

Up to 40 segments + 2 rings, minus the 4 eyelids, against ~25 inframe objects before. The segment
pool is a `FixedList512Bytes<ObjectId>` inside `AvatarData` at `MaxSegments = 40` (forty ids are 160
bytes and there is no `FixedList256Bytes`), taken once in `TakeIds` - the count a run needs is decided after the avatar exists and a checkpoint respawn can
decide again, so taking them lazily would mean adding inframe objects mid-run.

## Left undone, deliberately

- **The skin format.** `BH.SDK.Models.AvatarSkin` is still an empty placeholder and this was not the
  pass to fill it - post-1.0. The ring colours live in `AvatarRingStyle` until then, and the ping
  colour is the one that must become per-player.
- **Ping triggers.** `AvatarController.Ping()` exists and nothing calls it: there is no situation in
  a single-player screen that asks "which of these is me". No keybinding, no automatic trigger.
- **The eye text.** It is a child of the eye CONTAINER, not of the eye, because it is about to carry
  emoji pupils under a proper emote system; the lids used to hide it and alpha does now
  (`AvatarData.SetEyeTextAlpha`, gated on the eye's own vertical scale). The emote system is the
  author's post-release work.

## Two corrections, both from the first look at it running

- **Ten dots is a bead necklace, twenty is a dashed circle.** The first band was [10, 20] and the
  gaps were longer than the dots, so the eye joined nothing up. Doubling the band halves the dot for
  free, since the size is `DutyCycle * rim / N` - one number, not two.
- **Health encoded as ALPHA is invisible.** A spent dot was white at 0.25 alpha, which over a pale
  body is a white dot: the ring read as full at every health. It is a colour difference now (white
  against near-black), and the player's opacity slider multiplies both so it stays a volume control.

## The bug the enum renumbering caused, recorded so it is not repeated

`AvatarShowMask` had `Eyelids` removed **from the middle**, which shifted every flag above it. The
asset stores the mask as a plain int (`showMask: 111`), and 111 had meant "everything except Hands".
Under the new numbering the same 111 reads as Background+Eyes+EyeTexts+**Hands**+Shadows+HitboxRing:
the hands the author had deliberately switched off came back, the corner texts went away, and the
shield and ping rings were never on at all. Nothing failed, nothing logged, and it was visible only
by looking at the avatar.

**A serialized flags enum has no free positions.** Removing one from the middle silently rewrites
every stored value that used the ones above it; the fix was to rewrite the asset's mask (now 503),
and the lesson is that the deletion and the asset edit are one change, not two.

## The body became a grid, and the ring went under it

The author's answer to "a fill amount for the body, which is not drawable": the shell comes APART
instead. The body is 25 cells (5x5), **wholeness** is how many are left, and the hitbox ring moved UNDER
the body to be the skeleton the shell was hiding. At full health the hitbox is therefore invisible -
asked explicitly and confirmed as the intent.

- **The ranking, and why the obvious version failed.** Cells were first meant to answer "am I still
  here" on their own: score = 0.45 x distance + 0.3 x wound + 0.25 x noise, kept if the score was
  below wholeness. No state, no sort. Three weighted terms summed are a BELL, so almost every score
  landed between 0.3 and 0.7 - wholeness 0.25 left **0** cells and 0.75 left **63**. Ranking the 64
  once per seed spreads them by construction and makes the count exact.
- **The shape choice was deleted rather than supported.** `AvatarSkinState.BackgroundShapeId` could
  name any of the catalogue's 497 shapes, and only a square can be cut into a grid. Nothing can cut
  the others: geometry is baked, and "shape x 64 cells" is not a catalogue anyone can generate. The
  author's call - the field was meant for regular polygons, and skins get rewritten after 1.0.
- **The shadow is a second grid**, torn by the same ranks. It was one shape first, to keep the
  effect at half the objects - and a whole silhouette under a holed body reads as another avatar
  lying underneath, so the author took both grids.
- **5x5 with a real fade, not 8x8 with a cutoff.** The grid started at 64 cells that switched off
  the instant their rank came up, which at any real animation speed is a row of squares popping. It
  went to 6x6 and then to 5x5: fewer, larger cells that fade over `FadeWidth` (0.26 of the wholeness
  range, eight or nine of the 25 part-way at once) read as erosion instead. The vanish points are
  squeezed by that same width so wholeness 1 and 0 stay exact.
- **The corner distance is derived from `Side`, not written down.** It was the 8x8's 0.61871844, and
  a constant there is silently wrong at any other size: the far cells stop reaching 1 and the rim
  bias weakens. `(0.5 - 0.5 / Side) * sqrt(2)` reproduces the old number at 8 and is right at 5.
- **`GraphicsSettings.Avatar.Render`** is the off switch, on everywhere by default: off, the grid
  becomes one square and wholeness fades it instead. A new graphics group, `AvatarGraphicsSettings`,
  whose only member is the inherited `Render` - which is exactly what `BaseGraphicsSettings` is for.
- **Two speeds, not one.** Breaking is 5 wholeness per second and rebuilding 3, because a shell
  putting itself back together is the half worth watching and only ever happens on a respawn.

## Four corrections after watching it run

- **The damage flash is gone.** The body used to lerp towards the skin's damage colour on a hit.
  With the shell shattering, the knockback flying and the particle burst all landing on the same
  frame, the colour change was one signal too many - the author's call. `colorDamageEffect` keeps its
  only remaining job, which is the particles.
- **The tear seed is rerolled per death** rather than taken from the level. The pattern affects
  nothing but pixels, so addressing it to the level seed only bought a body that broke identically on
  every attempt.
- **A constant rate, not a lerp.** `MoveTowards` instead of `BHMath.Lerp01`: the exponential approach
  slowed down too much at the end, leaving the last few cells drifting back after the rest had
  landed. The rebuild also doubled, to a third of a second; breaking stayed at a fifth, which is
  where the author put it back after a pass at twice that read as an instant snap.
- **The pattern favours erosion over tearing.** 0.45/0.3/0.25 became 0.68/0.18/0.14 and the wounds
  went from 0.55-0.95 of the body deep to 0.18-0.38 - four of them instead of three. Deep tears ate
  the middle while the rim was still whole, which reads as a hole rather than as a body wearing away.

## Lost cells stopped vanishing, and a colour exception for the dash, 2026-09-28

**A lost cell became a ghost instead of a gap.** Up to here, a cell below its rank simply switched
off (§"The body became a grid"), which meant health was read from how many of the 25 squares were
still THERE. The cell now stays drawn as a "ghost": pulled 60% towards the ring's dim near-black
colour and rendered at 45% of the body's alpha, rather than removed. The square count is therefore
constant - all 25 are always drawn - and health reads as how many are LIT out of 25 rather than how
many remain. The ghost is deliberately semi-transparent rather than opaque near-black: the hitbox ring
sits under the body (see "The body became a grid", above - full health draws no ring because nothing
is missing to see it through), and an opaque lost cell would have hidden the ring exactly where the
grid has the most holes to show it through. The shadow grid is unaffected and still tears cleanly (no
ghosts there) - the ghost is specific to the body, because only the body sits over the ring.

**The shatter weights were trimmed again to keep the boundary clean.** The distance/wound/noise mix
that erosion needed (0.68/0.18/0.14, previous entry) moved to 0.8/0.12/0.08. A ghosted cell no longer
disappears, so a noisy or wound-heavy score scattered lit and ghost cells across the grid instead of
leaving a clean front - weighting distance harder is what keeps the lit/ghost boundary a single ring
advancing from the rim inward rather than a speckle.

**The dash tints the body, and this is a deliberate exception to "the body does not change colour"**
(the damage flash was removed earlier in this file, "Four corrections after watching it run" - a hit
keeps only its particle burst). A dash is the player's OWN move rather than something done to them, so
it earned back the one thing a hit did not get: while dashing, the body tints fully towards a new skin
colour, `colorDashBody` (default `(0.471, 0.675, 0.977)` - the body's existing blue deepened in OKLab,
hue 243 -> 258, lightness 0.790 -> 0.740, chroma 0.096 -> 0.125), then fades back over 0.15 s after the
dash ends. Body only, not the shadow - the shadow carries no skin colour to deepen.

**Fixed durations, one cell at zero, and a dash trail sized to the dash (2026-09-28, second pass).**
Playtesting in the sandbox: health changes were over before anyone saw them, and zero health looked
odd. Wholeness no longer moves at a speed (5/s breaking, 3/s rebuilding - a one-life hit on a
three-life run finished in 0.06 s); the rate is set per change so every loss takes `BreakTime` 0.25 s
and every gain `RepairTime` 0.6 s. `MinWholeness` dropped from 0.15 (three or four cells at a third
each - the soft front never lights one fully that low) to one cell's worth, 1/25, and `CellAlpha`
holds the last cell in the tear order fully lit while anything is left, so zero reads as one clear
cell. The dash trail's launch velocity and the dash tint are scaled by
`AvatarController.GetDashEffectStrength` - `lerp(dashEffectMinStrength, 1, DashFraction)` with a
floor of 0.3, so the shortest dash still visibly happened while a full one looks as it always did.

## Facts the avatar's code points at

Present-tense facts and verified negatives behind `Services.Shared/Avatars`; none is a setting.

**Colours (`AvatarSkinState`, `AvatarRingStyle`)**
- The defaults are the values of `AvatarSettings.asset`, not the older initializer values: the asset
  overrides the whole struct, and three had drifted (damage effect `(1, 0.3, 0)` against `(1, 0, 0)`,
  both trails alpha 0.75 against 0.6). The asset won, as for the movement constants.
- The damage colour is derived in OKLab: hue 29.2 deg (the sRGB red primary), lightness 0.662 (exactly
  `colorMoveEffect`'s, so move trail, dash trail and hit burst read as one material lit differently),
  chroma 0.225 (the sRGB maximum at that lightness and hue). Against pure red: lightness +0.034, chroma
  -0.033. It sits 126 degrees of hue from every body colour (blues 213-263). `Style.uss`'s
  `--color-error` was rejected: it is deliberately muted (chroma 0.151) for severity captions.
- The dash trail was lifted on lightness only (0.508 to 0.580, chroma to the gamut maximum): its hue
  (263) is what separates it from the body (243) and move trail (246). The bound is the MOVE TRAIL,
  not the body: the pair emitted a fraction of a second apart is the one a player can confuse; the
  OKLab gap was 0.186 to the move trail and 0.328 to the body, 0.117 at 0.580, and 0.650 would have
  made it 0.056 (one colour with a wobble).
- The body during a dash (`colorDashBody`): OKLab hue 243 to 258 (towards the trail's 263, not onto it),
  lightness 0.790 to 0.740, chroma 0.096 to 0.125 - a deeper, bluer version of the same paint. It is
  the one exception to "the body does not change colour": a hit is loud enough (shatter, knockback,
  burst) that the old damage flash was dropped, while a dash is the player's own, frequent move. A
  skin written before the field reads zero, and `GetDashBody` answers the default then.
- The ring colours are code, not skin: the skin format is a post-1.0 placeholder, and an asset field
  left at zero is a transparent black ring nobody can explain. White because the ring carries no
  meaning a hue could express and the body can be any hue; a spent segment is near-black, not
  transparent (a quarter-alpha white dot over a pale body is still a white dot). The ping colour must
  become per-player when skins land.

**Rings and eyes**
- `HitboxRingMath`: the drawn body is 1x1 against a collision radius of 0.4 (`CollisionScale`), so
  the ring says what the hitbox is. All coordinates are in the avatar's LOCAL space: `SetRun` scales
  the ROOT by `avatarScale`, so a child multiplying by it again would grow quadratically with the
  level's player-size track. Segments are DOTS (a dot reads the same at 10 and at 20 and needs no
  rotation); ten dots read as a bead necklace, so `MinSegments` exists. The count is a multiple of
  `lifeCount` (16 lives: 32, 5: 20, 3: 21; always in `[MinSegments, MaxSegments]` for 1..16): there
  is no half-lit dot. The pool is always `MaxSegments` long and taken up front, since the life count
  is decided after the avatar exists and a respawn can decide again, and adding inframe objects
  mid-run is what `AvatarData`'s build/mutate split avoids. `Active` is the only way a segment hides;
  a spent one is drawn dim. A segment count of 0 (a screen never called `SetLives`) draws nothing
  rather than assert an immortality the screen never claimed.
- `RingSweepMath`: both sweeps are T16 shapes (thin enough to be a line at the radius they reach);
  a radius survives being small on a phone and costs one shape.
- `EyeOpennessMath`: the lid is gone because every overhang of a square lid past a non-square body
  paints the body's colour onto the level as two notches; no lid size avoids it. The still edge falls
  out algebraically: bottom is `(openBottom - 0.5) * height`, top is `(0.5 - openTop) * height`, neither
  mentioning the other amount (what the tests pin). Lost: the straight lid edge (the eye goes
  elliptical, as in JSAB). A tilted lid is not lost - every eyelid transform in the asset had rotation
  0 and `AvatarEmote` has no angle field. The eye's authored size (0.25 x 0.35) is the scale the
  offset is measured in and is read from the init data, so retuning the eye cannot drift. The eye's
  text (the pupil, emoji later) is a child of the eye CONTAINER so it does not squash, and its alpha
  follows the eye's vertical scale.

**Body (`ShatterGridMath`, `AvatarData`)**
- `BodyCellIds`/`ShadowCellIds` are `FixedList512Bytes<ObjectId>`: `AvatarData` is COPIED in and out of
  `InframeAvatarService`'s dictionary every frame, so a managed array would be one allocation every
  copy shares (works until someone gives a copy its own). 40 ids are 160 bytes; 512 is the next size
  Unity.Collections defines.
- The body and its shadow are each a container (it holds the squish and rotation) plus 25 cells. The
  body keeps lost cells as ghosts (50 objects per avatar with the shadow); the shadow tears off the
  SAME ranks, because a shadow keeping its silhouette reads as a second avatar underneath. With the
  graphics switch off both collapse to one square and wholeness becomes transparency.
- Ranks are built in `AvatarData`, not the controller: the only type that knows when they are needed
  and survives between frames. The build is O(n log n) over 64 bytes, once per seed (once a level).
- The `*Weight` balance went 0.45 / 0.3 / 0.25, then 0.68 / 0.18 / 0.14 (the tears cut so far in the
  body lost its middle while the rim stood), then 0.8 / 0.12 / 0.08: with ghost cells the lit/ghost
  front IS the health reading, so the rim decides and the tears only roughen it.
- A tear is a segment from the rim inwards, reaching towards but not to the middle; the distance to
  the segment spreads its pull. The three random channels (noise, tear angle, tear depth) live in the
  subsystem's own band of `HashRandom`'s channel space, as `RandomTracks` carves one per feature.
- The far-corner distance is derived from `Side`, `(0.5 - 0.5 / Side) * sqrt(2)`: a constant was right
  for the 8x8 the grid started as and silently wrong for every other size.
- The cell ramp: with a hard cutoff one cell changes per 1/36 of wholeness, a row of popping squares.
  The vanish points are squeezed by `(1 - FadeWidth)` so wholeness 1 is every cell solid and 0 every
  cell gone. The last cell in the tear order holds fully lit while anything is left, and goes only at
  exactly zero (a smear of four at a third each does not read as "the last of it").
- `MinWholeness`/the effect-off alpha floor: an invisible avatar is a lost run. A skin's own minimum
  takes over when the format can carry one. The old 0.15 left three or four cells that read as health
  still in hand.
- The shell lags the health on purpose, in two speeds (a hit lands, the way back is watched). It
  moves at a constant rate fixed when the target moves, so every change takes `BreakTime`/`RepairTime`;
  a lerp covers most of the distance at once and then crawls. At a speed, a hit on a three-life run
  moved a third of the body in 0.06 s and a one-life heal crawled no slower than a full respawn.
  Easing it in the controller keeps the animation ONE value, so nothing tears unevenly in time.
- The tear seed is drawn (rerolled in `Reset`, as the blink timer is): the pattern changes nothing about
  position or collision, so a level seed would buy a body that breaks identically every attempt.
- `AvatarSkinState` lost `BackgroundShapeId` (the body is a grid of cells, which only a square can be
  cut into); the particles' sprite is a separate field because a VFX Graph particle wants an image and
  the body wants a mesh (no padding to overdraw).

**Layers and effects**
- Everything renders inside the `(0, 1)` layer band: layer 0 content draws behind the avatar, layer 1
  in front, and the DEFAULT layer of a new object is the one behind. `BaseLayer` is the band's midpoint
  and belongs to the root only; children are parent-relative (`RectTransform2D.Apply`), so each offset
  must stay inside `+0.5/-0.4`. The bottom tenth belongs to the control cursor
  (`InframeCursorService.CursorBandTop`), which must draw behind EVERY avatar part (a pointer the
  player's own body hides cannot be aimed with). The damage effect is parented to `ObjectId.Null`, so
  its layer is absolute and carries `BaseLayer` itself. Every number is written for ONE avatar owning
  the band; multiplayer slots it per avatar (`ValueRules.MaxAvatars`/`MinAvatarSlotWidth`).
- The hitbox ring sits between the shadow (-0.1) and the body (+0.0001); the sweeps stay above.
- Effect curves are derived (fade envelope fixed, colour from the skin, scale curve from the avatar's
  scale), so they are built in `AvatarData`, not authored. A curve is baked into GPU memory on
  assignment, so it is rewritten only when the scale changes (re-pushing per frame exhausted the
  device). The three per-frame states use `SetStatePerFrame`: bumping the state version would make
  `EffectsProvider` replay the graph from zero every frame.
- `core.render` is a per-frame flag owned by `AvatarRunData`; `EffectState` serializes it, so the
  asset's saved value would fire a full dash burst on spawn - `SetRun` is its only writer and every
  other path strips it. `core.particleShapeId` is `[NonSerialized]` (a Guid cannot ride in a job
  struct) and always loads as `ShapeId.Null`, which now means "draw no particles", so the authored
  default is restored on spawn; a real shape belongs on `AvatarInitData`.
- The dash effect velocities are 1.8x the values they started at (x1.5, then x1.2): a dash covers five
  times a walk's ground and the trail left at barely more than the walk's, so particles fell out of the
  avatar instead of being left behind. Slowing the whole emission instead (speed x0.6, lifetime x1.7,
  which keeps speed times lifetime) was tried and looked worse.
