# Avatar HUD — what moved onto the avatar, and what was refuted on the way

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
its area, so a player reading the silhouette as the hitbox overestimated it by more than three times —
and the only place that truth was visible was the editor's own `ColliderOverlayService`. (`CollisionScale`
was 0.4 when this was first measured, 2026-09-11; `Docs/Issues/MOVEMENT_HISTORY.md` §18 brought it to
0.3 six days later and this table is corrected to match, 2026-09-28.)

## What was ruled out, and why

- **JSAB's fill-the-body health.** Not drawable. There is no clipping, stencil or mask anywhere in
  the content path — two materials, per-shape baked geometry — so a partial fill of a body has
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

- **`HitboxRingMath`** — the ring is the hitbox first, the health second. Count is fixed for a run
  (`k = ceil(20 / lifeCount)`, `N = lifeCount * k`, always in [20, 40] and divisible by the life
  count); health is which dots are lit. Immortality draws a fixed 24.
- **`RingSweepMath`** — one sweep, two directions: the shield ring contracts onto the body over
  `DamageTimeout`, the ping ring expands away and fades. Contraction replaces the arc that cannot be
  drawn, and survives being small on a phone better than a thin arc would.
- **`EyeOpennessMath`** — the eye closes by squashing itself.
- **`AvatarRingStyle`** — ring colours in code until the skin format exists: a live dot is white, a
  spent one near-black. Both opaque — see the two corrections below.
- **`Interface.HitboxRingOpacity`** — one slider, 0 = off, default 0.6. The ring is ON by default and
  levels are balanced for a player who can see it; the slider is legibility and taste, not difficulty.

Layer offsets: hitbox `-0.05` (**under the body**, over the shadow — it is the skeleton the shell
hides), shield `+0.3`, ping `+0.35`. All inside the band.

## The eyelid bug, stated once

Each eye carried two `Square.Fill` children painted in the **body's** colour. The eye was never
closed; it was *covered by a rectangle that matched what was behind it*. That only works where the
body is behind it — and the lid's corners are square while the body is whatever shape a skin likes,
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
bytes and there is no `FixedList256Bytes`), taken once in `TakeIds` — the count a run needs is decided after the avatar exists and a checkpoint respawn can
decide again, so taking them lazily would mean adding inframe objects mid-run.

## Left undone, deliberately

- **The skin format.** `BH.SDK.Models.AvatarSkin` is still an empty placeholder and this was not the
  pass to fill it — post-1.0. The ring colours live in `AvatarRingStyle` until then, and the ping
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
  free, since the size is `DutyCycle * rim / N` — one number, not two.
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
