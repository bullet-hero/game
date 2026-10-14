# The avatar's body and rings

Split out of `Assets/Code/Services/Shared/Avatars/CLAUDE.md`, which keeps the summary and links here.

The player-avatar rendering subsystem, `Services.Shared/Avatars`. It moved here from `Services.Game`
so both `Services.Game` and `Services.GameEditor` (the in-editor preview) can share it. This file is
the standing description; `Docs/Issues/AVATAR_HUD_HISTORY.md` is why it looks like this (what was
tried, measured and refuted), and its last section holds the finer facts the code points at. The
movement itself is `AVATAR_MOVEMENT.md`.

## The types

- **`AvatarData`** - a struct holding ~25 `ObjectId`/`EffectId` fields for the avatar's body, eyes,
  hands and texts. `TakeIds`/`ReturnIds`/`Add`/`Remove`/`SetInitData`/`SetSkin`/`SetRun` build and
  mutate it against `LevelStateBuilder`/`LevelState` - the only type here that touches `ObjectId`s or
  `LevelState` directly.
- **`AvatarSettings`** - a `ScriptableObject`: `InitData`, `FallbackSkin`, `ControllerSettings`,
  `FallbackEmote`, `DefaultRunData`. A single `RootScope`-level instance shared across screens, not
  registered per scope.
- **`AvatarController`** - pure C# per-frame animation math: blink, squish, eyes, hands, emote
  blending. **The movement itself is the SDK's `AvatarMovement`**, one value this class holds and
  reassigns, and the balance behind it is `AvatarRules` constants rather than fields on the settings
  asset.
- **`AvatarEmote`/`AvatarInitData`/`AvatarRunData`/`AvatarShowMask`/`AvatarSkinState`** - the plain
  data models `AvatarController`/`AvatarData` operate on: one-time layout, per-frame pose, visibility
  flags, cosmetics.
- **Four headless maths** - `ShatterGridMath`, `HitboxRingMath`, `RingSweepMath`, `EyeOpennessMath` -
  plus `AvatarRingStyle`, all testable without a `LevelPlayer` (`Services.Shared.Tests`).
- The generic per-frame lifecycle glue (`PlayerService` subscriptions, keybinding wiring) lives in
  `Services.Root`'s `BaseAvatarService`; the live-avatar dictionary lives in `Services.Root`'s
  `InframeAvatarService`.

**`AvatarInput` is the whole vocabulary the avatar is steered in**, and it has two shapes, not three:
either there is a cursor to chase (every `Absolute` and `Relative` mode, on every device) or there is
a bare direction (every `Direction` mode). The avatar never learns which device is driving it, which
is what keeps four devices x three modes from arriving at `AvatarController` as twelve cases. The
chase is deliberate and not a snap - the avatar drives towards `Target` at its own move speed and
lags behind a fast mouse. It is also **the only thing a bot may produce** (`Docs/Bots/README.md`).
The devices and modes are `CONTROLS.md`.

## The body is a grid, and the ring under it is its skeleton

`ShatterGridMath` - the body is 25 cells (`Square.Fill`, 5x5) under a `BackgroundId` that is a
CONTAINER rather than a shape, and **wholeness** is how many of them are left. A fill amount over one
shape is what this wanted to be and is not drawable, so the shell is built out of pieces instead.

- **A lost cell is a GHOST, not a hole**: it stays on the body, pulled towards
  `AvatarRingStyle.HitboxDim` (`GhostDarken` 0.6) at `GhostAlpha` 0.45 of the body's alpha, so the
  whole square is always drawn and health reads as "lit out of 25". Vanishing cells left the health to
  be read off an irregular outline with nothing to compare it to, and playtesting said it read poorly.
  The ghost is half transparent rather than opaque so the hitbox ring under it still shows through.
  The SHADOW still tears (no ghosts - a ghost of a shadow is a dark square under a dark square).
  `CellAlpha` is the lit amount either way; `GhostedCellColor` turns it into a colour for the body.
- **A cell FADES rather than blinking out.** `CellAlpha(rank, wholeness)` is a ramp `FadeWidth` (0.26
  of the range) wide, so eight or nine cells of 25 are part-way at any moment and the shell has a soft
  edge travelling inwards. The vanish points are squeezed by that same width, which is what keeps both
  ends exact: wholeness 1 is every cell solid, 0 is every cell gone. A cell at alpha 0 is turned off
  rather than drawn transparent - 50 invisible squares still cost draws.
- **A cell's size follows its alpha** (`ShatterGridMath.CellSizeFor`). An opaque cell is `CellSize`, a
  fiftieth over `1/Side`, so an exact shared edge cannot show a seam under MSAA; a translucent one is
  `ExactCellSize`, because there the overlap strip is blended twice and draws a darker grid. The
  shadow (`colorShadow` is translucent by default), a ghost and a cell mid-fade all tile exactly.
- **The rank is built once per seed, not per frame.** Comparing a per-cell score against wholeness
  directly needs no state - and three weighted terms summed are a BELL, so wholeness 0.25 left 0 cells
  and 0.75 left 63 (measured, at the 8x8 the grid started as). Ranking spreads them by construction:
  rank 0 goes first, rank 24 last. `AvatarData` caches the ranks beside the skin colours and rebuilds
  them when the seed changes.
- **Rim first, along a few short tears.** Three weights that sum to one (`ShatterGridMath`'s `*Weight`
  constants) - distance from the centre (`DistanceWeight`, by far the largest), a wound
  (`WoundWeight`) and noise. A balance of 0.45/0.3/0.25 read wrong: the tears cut so far in that the
  body lost its middle while the rim was still there, which is a hole rather than erosion. The tears
  are short (`WoundDepthMin`/`Max`, 0.18-0.38 of the body) and break the outline up instead of reaching
  for the centre. With ghost cells the lit/ghost front IS the reading, so the rim decides and the tears
  only roughen it.
- **The seed is REROLLED on every death**, not taken from the level. This is the one place the
  project's "addressed, not drawn" rule does not apply: the pattern changes nothing about position or
  collision, so a level seed would only buy a body that breaks identically on every attempt. Drawn in
  `Reset`, like the blink timer beside it. Three channels off it: cell noise, wound angle, wound depth.
- **Wholeness is derived from health and ANIMATED, not equal to it.** `AvatarController` moves it
  towards `lerp(MinWholeness, 1, livesLeft / lives)` at a CONSTANT rate (`MoveTowards`, not a lerp): a
  lerp covers most of the distance at once and then crawls, so the last cells drifted back long after
  the rest had landed. The rate is set per change so every change takes a FIXED TIME - `BreakTime`
  0.25 s, `RepairTime` 0.6 s - because at a speed (5/s and 3/s) a one-life hit was over in 0.06 s.
  `MinWholeness` is one cell's worth (1/25): an invisible avatar is a lost run, not a difficulty
  setting, and the last cell in the tear order holds fully lit while anything is left (`CellAlpha`),
  so zero health reads as one clear cell rather than a smear.
- **The graphics switch is `GraphicsSettings.Avatar.Render`.** Off, the grid collapses to ONE square at
  full size and wholeness becomes transparency instead - same reading, one object rather than 25. On
  everywhere by default.
- **The shadow tears with the body**, off the SAME ranks: a shadow keeping its silhouette under a body
  full of holes reads as a second, whole avatar lying underneath. That is 50 cells per avatar rather
  than 25, which is what the graphics switch is for - off, both grids collapse to one square each.
  `ResourceSettings.InframeCapacity` (512) is a reserve rather than a cap, so an avatar at ~120 objects
  reallocates nothing; it is worth knowing before putting eight of them on one screen.
- **A skin does not pick the body's shape.** `AvatarSkinState` has no `BackgroundShapeId`: only a
  square can be cut into a grid, and the field was meant for regular polygons rather than for the
  whole catalogue. Skins are being rewritten after 1.0 and will decide this properly.

## The three rings, and why the eyelids are gone

Four pure types carry everything the avatar says about itself, all of them testable without a
`LevelPlayer` (`Services.Shared.Tests`):

- **`HitboxRingMath`** - the dashed ring of `Circle.Fill` dots drawn at exactly
  `AvatarRules.CollisionScale`, **under the body**: it is the skeleton the shell hides, and a body
  coming apart is what lets it through. So at full health the hitbox is not visible at all, which is
  the intended trade. It is the HITBOX first and the health second: the body is drawn far wider than
  its collision circle (`AvatarRules.CollisionScale` of the body), so the silhouette overstates the
  hitbox by more than half its area and nothing else on screen says so. **The segment count is fixed
  for a run and health is which segments are LIT** - `k = ceil(20 / lifeCount)`, `N = lifeCount * k`,
  always in [20, 40] and always divisible by the life count, so one life is a whole number of dots.
  Spending a life darkens dots rather than removing them: a ring that loses segments leaves ONE dot at
  1 HP, i.e. it destroys the hitbox reading exactly where it matters most. Immortality draws a fixed
  24, all lit. The dot SIZE falls out of the count (`DutyCycle * rim / N`), so the band is the only
  number that sets how fine the dashes are.
- **`RingSweepMath`** - one sweep run in both directions. The **shield ring** contracts onto the body
  over `AvatarRules.DamageTimeout` and says how much of the damage grace is left; the **ping ring**
  expands away and says "this one is me" (a multiplayer stub - `AvatarController.Ping()` exists and
  nothing calls it yet). A circular progress bar would have been the obvious shield and is not
  drawable: **there is no clipping anywhere in the content path**, and the catalogue's only partial
  rims are fixed Half/Quarter/Eighth sectors, which divide neither a second nor any life count.
- **`EyeOpennessMath`** - an eye closes by SQUASHING; there are no eyelid objects. The four deleted
  lids were `Square.Fill` children painted in the BODY's colour, i.e. the eye was never closed, it was
  covered by a rectangle matching what was behind it. That only works where the body is behind it: the
  lid's corners are square, the body is whatever shape a skin likes, and any overhang paints the
  body's colour onto the level as two notches stuck to the avatar. `visible = 1 - top - bottom` with
  `posY = (bottom - top) * 0.5 * eyeHeight` leaves the still edge still - the upper amount does not
  move the bottom edge and vice versa - and has nothing to overhang. The cost is a straight lid edge
  (the eye goes elliptical); a tilted lid is not lost because there never was one.
- **`AvatarRingStyle`** - the ring colours, in CODE rather than in the skin, because the skin format
  (`BH.SDK.Models.AvatarSkin`) is an empty placeholder and post-1.0 work. White at three alphas: the
  ring carries no meaning a hue could express and a custom body can be any hue. **A spent segment is
  near-black, not transparent** - alpha was the first thing to fail in front of the author: a white dot
  at a quarter alpha over a pale body is still a white dot, so the ring read as full at every health.
  The opacity slider multiplies both colours, so it stays a volume control rather than the thing that
  encodes health. When skins land these become `AvatarSkinState` fields and the ping colour becomes
  per-player.

**Who feeds them.** All four screens do, every frame - `AvatarController.SetLives` (the count the run
was GIVEN and the count LEFT, two different questions) plus `HitboxOpacity` from
`UserSettings.Interface.HitboxRingOpacity`. A controller nobody calls `SetLives` on draws no ring at
all; the menu arena and the editor preview both call it with `(0, 0)`, i.e. immortal, so their ring is
permanently full.

**The layer offsets are `AvatarInitData`'s** (`HitboxRingLayerOffset` **-0.05**, between the shadow
and the body; `ShieldRingLayerOffset` 0.3 and `PingRingLayerOffset` 0.35, above the whole avatar) and
all three stay inside the band's `+0.5/-0.4` window. The two sweeps stay on top because they are
events rather than anatomy, and one of them answers "where am I" - a question a body must not
swallow.
