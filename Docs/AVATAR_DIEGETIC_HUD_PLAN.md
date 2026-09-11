# Avatar diegetic HUD — plan

Not built yet. This document is the design; nothing in `Assets/Code` implements it.

Moves three readings off the screen edge and onto the avatar itself: **where the hitbox actually is**,
**how much health is left**, and **how long the damage grace lasts** — plus a fourth that has no home
today at all, **which one of these avatars is me**, for the multiplayer in `Docs/MULTIPLAYER_PLAN.md`.

## What it replaces

`GameView`'s `health`/`health-fill` UI Toolkit bar (a percentage of a rail in the top bar). It reads
as a generic game HUD, sits where the eye is not during play, and says nothing about the hitbox.

## The measurements this design rests on

Everything below was read out of the code, not assumed.

| Fact | Value | Where |
|---|---|---|
| Hitbox radius | `avatarScale * 0.4` | `AvatarRules.CollisionScale`, `AvatarController.CollisionRadius` |
| Drawn body | `size 1x1`, `scale 1` — half-width `0.5 * avatarScale` | `AvatarSettings.asset`, `backgroundTransform` |
| So the hitbox ring sits at | **80% of the body's half-width** | 0.4 / 0.5 |
| Health range | 0…16, 0 = immortality | `life-slider` `high-value`, `LevelPlayerInfo.Immortality` |
| Damage debounce | `AvatarRules.DamageTimeout` = 1 s | `GameCycleService` |
| Avatar layer band | `(-1, 0)`, root at `-0.5`, child offsets must stay in `+0.5 / -0.4` | `AvatarInitData.BaseLayer` |
| Bottom tenth of the band | `-0.9…-1.0` belongs to the control cursor | `InframeCursorService.CursorBandTop` |
| Shape catalogue | `Fill`, rings `T2…T32`, sectors `Half/Quarter/Eighth`, `Invert` | `ShapeId.g.cs`, `ShapeParameters` |

**There is no clipping, no stencil and no mask anywhere in the content path** — level content draws
through exactly two materials with per-shape baked geometry. An arbitrary arc or a partial fill of a
body is therefore not drawable at all, and every element below is built from whole shapes.

## Layer budget

The avatar's band is nearly empty above the hands. Measured occupancy today, as absolute layers:

```
-0.9    move effect          (sits exactly on CursorBandTop)
-0.6    background shadow
-0.5    root, dash effect, damage effect, texts container
-0.4999 body
-0.4    eyes container
-0.3    eyelids, hands container
-0.29   hands
 0.0    (level content on layer 0 draws in front of the whole avatar)
```

New elements, as offsets from the root:

| Element | Offset | Absolute | Why there |
|---|---|---|---|
| Hitbox ring | `+0.05` | `-0.45` | over the body, under the eyes — the face stays readable |
| Shield ring | `+0.3` | `-0.2` | outside the body, over the hands, which it would otherwise cross |
| Ping ring | `+0.35` | `-0.15` | over everything the avatar owns; it is a deliberate interruption |

All three stay inside the `+0.5 / -0.4` window, so the avatar does not leak out of its band. A test
asserts the window for every offset the settings asset carries (see Tests).

## The elements

### 1. Hitbox ring — the hitbox, always, and the health

A dashed circle at exactly `CollisionScale`, drawn as **N solid segments** rather than a dashed
stroke, because the catalogue has no dashed form. Each segment is a small `Square.Fill` rotated
tangentially; the ring's radius and the segment size both scale with `avatarScale`.

**The segment count is constant for a run, and health is which segments are lit.** Spending a life
dims segments rather than removing them — the circle stays a circle at 1 HP, which is the moment the
hitbox matters most. A ring whose segments disappear one by one fails exactly there.

Count derivation, so that one life is always a whole number of segments:

```
k = ceil(10 / lifeCount)
N = lifeCount * k          // lands in [10, 20] for every lifeCount in 1..16
```

`lifeCount` 16 → 16 segments (one each), 5 → 10 (two each), 3 → 12 (four each), 1 → 10 (all ten).
Immortality (`lifeCount == 0`) → a fixed 12, all lit, never dimmed — the ring is then purely the
hitbox, which is the one thing it still has to say.

Two colours, both from the skin: lit and dim. Opacity is a client setting on top (below).

### 2. Shield ring — the damage grace

One ring (`Circle.T16`) at ~1.2x the body's half-width that **contracts** toward the body over
`DamageTimeout`, with a static dim ring left at the start radius so the contraction has something to
read against. A JSAB-style circular progress bar is not drawable (no arc); contraction carries the
same reading — how much is left — and survives being small on a phone, which a thin arc does not.

Shown only while the grace window runs. Hidden entirely under immortality.

### 3. Ping ring — which one is me

The same ring, run the other way: it **expands** outward from the body and fades. Player-triggered
(new keybinding) and also fired automatically on spawn and on checkpoint respawn, so a player who has
just lost the avatar in a crowd gets one without asking.

Its colour is the skin's own — that is what makes it identifying rather than decorative. In
single-player it costs nothing and stays available as a "where am I" for a busy screen.

### 4. Damage flash — the hit itself

The body lerps to the skin's damage colour for `damageEffectTime` and back. **Solid colour only — no
outline.** Custom skins are the player's freedom; the default skins are authored to read.

### 5. Blinking — delete the eyelids, close the eye itself

Not part of the HUD, but it lives in the same four files and has the same root cause as everything
above: a shape drawn over another shape cannot be clipped to it.

**What exists today.** Each eye is a `Circle.Fill`. Each carries two children — `Square.Fill` eyelids
painted in the **body's** colour (`colorBackground`), anchored `(0,0)…(1,1)` over the eye's box with
pivots at the top and bottom edge, and `scale.y` driven from 0 to 1. The eye is not closed; it is
*covered by a rectangle that matches the background*.

**Why it breaks.** The cover only works where the body is behind it. The lid's corners are square and
the eye is round, so any part of the lid that overhangs the body's silhouette draws the body's colour
onto the level instead — two square notches sticking out of the avatar. That is guaranteed the moment
skins exist: a triangular or circular body, an eye placed near the rim, or a rotated avatar all put
the corners outside the silhouette. It is not a tuning problem, and no lid size avoids it.

**The fix.** Delete the four eyelid objects and close the eye by squashing it, which needs no second
shape and therefore has nothing to overhang:

```
visible  = saturate(1 - openTop - openBottom)
scale.y  = visible
pos.y    = (openBottom - openTop) * 0.5 * eyeHeight
```

The upper lid keeps the bottom edge still, the lower lid keeps the top edge still, both together
close toward the middle — the same reading, exactly the current `AvatarEmote` fields
(`leftUpperEyelid`/`leftLowerEyelid`/…, 0 = open), no new authoring vocabulary.

**What it costs.** A straight lid edge becomes a squashed eye: the eye goes elliptical instead of
being sliced by a horizontal line. That is what JSAB and Afterbeat both do, and it is the only shape
that survives an eye of any form — which matters, because the eye's shape is a hard-coded
`Circle.Fill` today and becomes a skin field the moment skins land.

A tilted lid is not lost, because there is nothing to lose: every eyelid transform in
`AvatarSettings.asset` has `rotation: 0` and `AvatarEmote` carries no angle at all. A future tilt is
a rotation on the eye itself.

**What it gains.** Four fewer inframe objects per avatar — which pays for a fifth of what the rings
above cost, and multiplies by player count in multiplayer.

## What lands in the public skin

**The skin is the player-facing format; every other config in this project is internal.** So every
colour these elements use goes into the skin, and nothing about them goes into `AvatarSettings.asset`
beyond geometry.

`BH.SDK.Models.AvatarSkin` is an empty placeholder today, and `AvatarSkinState`
(`Services.Shared.Avatars`) is the working struct that actually carries colours. This plan needs the
placeholder filled in and the runtime struct fed from it:

| Field | Meaning | Default |
|---|---|---|
| `colorDamageEffect` | already exists — the hit burst and now the body flash | `(1, 0.269, 0.209, 0.8)` |
| `colorHitboxLit` | a live health segment | white, high alpha |
| `colorHitboxDim` | a spent one | same hue, low alpha |
| `colorShield` | the contracting grace ring | white |
| `colorPing` | the identifying pulse | per-player, no sensible shared default |

Doing that properly is SDK work, not client work: JSON key naming follows `Docs/NAMING.md`, the model
is generated (`.claude/rules/sdk-format.md`), and the format simply changes in place — no migration,
no `[ModelGeneration]` bump (Rule 11). It is the one part of this plan that touches the SDK at all,
and it is worth staging separately.

## Settings

One new client setting: **hitbox ring opacity**, with 0 meaning off. The ring is on by default and
levels are balanced for a player who can see their hitbox; the slider is an accessibility and taste
control, not a mode. It mirrors `GameEditor.Selection.ColliderOpacityView`, which already does this
for the editor's collider overlay.

The other three elements have no setting — they are feedback, not overlay.

## Ruled out

- **JSAB's fill-the-body health.** Needs clipping; nothing in the content path has any.
- **A circular progress bar for the grace window.** Same reason. Sectors give 8 steps, which divides
  neither 3 nor 5 nor 16.
- **An outline around the body** for readability or for the damage flash. Author's call: solid colour
  only, readability is the skin's job.
- **Health as body size or body alpha.** Both make the avatar harder to see exactly when the player
  is in trouble, and both fight the squish spring and the presence ramp, which already own scale.
- **Segments that disappear as health is spent.** Destroys the hitbox reading at 1 HP.
- **Keeping the eyelids and shrinking them / matching their shape to the eye.** A cover shape of any
  form still has to stay inside the body's silhouette, which no skin can promise.

## Cost

Up to 20 segments + 2 rings = **22 new inframe objects per avatar**, minus the 4 eyelids this plan
deletes, against ~25 today. For multiplayer that multiplies by player count, so the segment pool is
fixed-size (`MaxSegments = 20`) and allocated with the rest of `AvatarData`, never grown per frame.

## Work order

1. **Math first, headless.** `HitboxRingMath` (segment count, per-segment angle/position/lit state)
   and `RingSweepMath` (contract/expand curve, radius and alpha over a normalized t) as pure static
   types with tests, no `ObjectId` in sight.
2. **`AvatarData` / `AvatarRunData` / `AvatarInitData`** gain the new ids, per-frame state and
   transforms. `AvatarShowMask` gains `HitboxRing`, `ShieldRing`, `PingRing` so a screen can suppress
   any of them (the menu's background avatars want none).
3. **`AvatarController`** drives them: it already holds `SinceDamage` and `InInvulnerability`, which
   is everything the shield ring needs, and it is where the flash lerp belongs.
4. **Health reaches the avatar.** `GameCycleService.LifeCount` is read by `GameAvatarService` and
   pushed into `RunData`; `GameView`'s health bar is deleted along with its UXML/USS.
5. **Ping** — keybinding, `AvatarController.Ping()`, spawn/respawn triggers.
6. **Skin format** — fill in `AvatarSkin`, wire `AvatarSkinState` from it, move the colours out of
   `AvatarSettings.asset`. SDK rules apply; `roslyn-rebuild` after generator-visible changes.
7. **Setting** — hitbox opacity in settings + its UI row.
8. **Eyelids** — delete the four ids from `AvatarData`/`AvatarInitData` and their asset transforms,
   fold the four `AvatarEmote` fields into the eye transform in `AvatarController`. Independent of
   1-7 and can land first or last.

Steps 1-5 are client-only and independently shippable; 6 is the SDK step; 7 is trivial once 1-5 land;
8 is a standalone fix that only shares files with them.

## Tests

- `HitboxRingMath`: count derivation over `lifeCount` 0…16 (every result in [10, 20], every count
  divisible by `lifeCount`), lit/dim split at every health value, immortality case.
- `RingSweepMath`: monotonic radius, endpoints exact, no overshoot past the body.
- Layer band: every offset this plan adds stays inside `+0.5 / -0.4` — extend whatever asserts the
  band today, or add the assertion if none exists.
- `EyeOpennessMath`: the visible/offset pair at both lids closed, each alone, both half, and open;
  the still-edge property (upper lid does not move the bottom edge, lower lid does not move the top).
- Existing `AvatarRulesTests` are untouched; none of the frozen constants move.

## Open questions for the author

1. **Hitbox ring over or under the eyes?** The ring sits at 80% of the body's half-width, so it
   mostly misses the face — but a wide-set eye layout will cross it. Plan says over the body, under
   the eyes.
2. **Segment shape** — tangential `Square.Fill` dashes (reads as a dashed circle) or `Circle.Fill`
   dots (reads as a bead ring, scales better when N is 20)?
3. **Does the shield ring need its static dim companion**, or is the contraction alone enough? The
   companion is what makes "how much is left" readable; it is also one more permanent circle.
4. **Ping on spawn/respawn automatically**, or strictly player-triggered?
5. **Does the old `GameView` health bar get deleted outright**, or stay behind a setting for players
   who want the exact number? The ring gives the count, not the numeral.
6. **The eye text when the eye closes.** It is a child of the eye *container*, not of the eye, so
   squashing the eye leaves it floating at full size over a shut eye — the lids used to cover it.
   Reparent it under the eye so it squashes too, or fade it out with `visible`?
