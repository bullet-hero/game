# The avatar's body and rings

Split out of `Assets/Code/Services/Shared/Avatars/AGENTS.md`, which keeps the summary and links here.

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
- **`AvatarSettings`** - a `ScriptableObject`: `InitData`, `ControllerSettings`,
  `FallbackEmote`, `DefaultRunData`. A single `RootScope`-level instance shared across screens, not
  registered per scope.
- **`AvatarController`** - pure C# per-frame animation math: blink, squish, eyes, hands, emote
  blending. **The movement itself is the SDK's `AvatarMovement`**, one value this class holds and
  reassigns, and the balance behind it is `AvatarRules` constants rather than fields on the settings
  asset.
- **`AvatarEmote`/`AvatarInitData`/`AvatarRunData`/`AvatarShowMask`/`AvatarSkinState`** - the plain
  data models `AvatarController`/`AvatarData` operate on: one-time layout, per-frame pose, visibility
  flags, cosmetics.
- **The skin** - `AvatarSkinResolver`, `AvatarSkinBuiltins`, `AvatarSkinDerivation`,
  `AvatarColorPalette` here, `AvatarSkinService` in `Services.Root` - see "Skins" below.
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

`ShatterGridMath` - the body is the worn skin's grid (`AvatarSkinRules.MinGridSide` to `MaxGridSide`
per side, cells may be empty; the classic skin is 25 `Square.Fill` cells, 5x5) under a `BackgroundId`
that is a CONTAINER rather than a shape, and **wholeness** is how many FILLED cells are left. A fill amount over one
shape is what this wanted to be and is not drawable, so the shell is built out of pieces instead.

- **A lost cell is a GHOST, not a hole**: it stays on the body, pulled towards
  `AvatarRingStyle.HitboxDim` (`GhostDarken` 0.6) at `GhostAlpha` 0.45 of the body's alpha, so the
  whole body is always drawn and health reads as "lit out of the filled cells". An empty cell is a
hole that was never there: it has no rank and is never drawn. Vanishing cells left the health to
  be read off an irregular outline with nothing to compare it to, and playtesting said it read poorly.
  The ghost is half transparent rather than opaque so the hitbox ring under it still shows through.
  The SHADOW still tears (no ghosts - a ghost of a shadow is a dark square under a dark square).
  `CellAlpha` is the lit amount either way; `GhostedCellColor` turns it into a colour for the body.
- **A cell FADES rather than blinking out.** `CellAlpha(rank, wholeness)` is a ramp `FadeWidth` (0.26
  of the range) wide, so eight or nine cells of 25 are part-way at any moment and the shell has a soft
  edge travelling inwards. The vanish points are squeezed by that same width, which is what keeps both
  ends exact: wholeness 1 is every cell solid, 0 is every cell gone. A cell at alpha 0 is turned off
  rather than drawn transparent - 50 invisible squares still cost draws.
- **Cells are square.** The grid's longer side spans the body (`ShatterGridMath.ExactCellSize` is
  `1/max(columns, rows)`), so a 5x8 grid is a tall body rather than a square one with stretched cells.
- **A cell's size follows its alpha** (`ShatterGridMath.CellSizeFor`). An opaque cell is `CellSize`,
  `OpaqueOverlap` times the exact size, so an exact shared edge cannot show a seam under MSAA; a translucent one is
  `ExactCellSize`, because there the overlap strip is blended twice and draws a darker grid. The
  shadow (`colorShadow` is translucent by default), a ghost and a cell mid-fade all tile exactly.
- **The rank is built once per seed, not per frame.** Comparing a per-cell score against wholeness
  directly needs no state - and three weighted terms summed are a BELL, so wholeness 0.25 left 0 cells
  and 0.75 left 63 (measured, at the 8x8 the grid started as). Ranking spreads them by construction:
  rank 0 goes first, the last filled cell last. `AvatarData` caches the ranks beside the skin and
  rebuilds them when the seed or the skin changes. The corner distance and a wound's reach are derived
  from the grid, so the classic 5x5 tears exactly as it did before skins (`ShatterGridMathTests` pins it).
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
  towards `lerp(ShatterGridMath.MinWholeness(filled), 1, livesLeft / lives)` at a CONSTANT rate (`MoveTowards`, not a lerp): a
  lerp covers most of the distance at once and then crawls, so the last cells drifted back long after
  the rest had landed. The rate is set per change so every change takes a FIXED TIME - `BreakTime`
  0.25 s, `RepairTime` 0.6 s - because at a speed (5/s and 3/s) a one-life hit was over in 0.06 s.
  The floor is one filled cell's worth (`AvatarController.FilledCellCount`, set from the worn skin
  every frame): an invisible avatar is a lost run, not a difficulty
  setting, and the last cell in the tear order holds fully lit while anything is left (`CellAlpha`),
  so zero health reads as one clear cell rather than a smear.
- **The graphics switch is `GraphicsSettings.Avatar.Render`.** Off, the grid collapses to ONE square at
  full size and wholeness becomes transparency instead - same reading, one object rather than a grid. On
  everywhere by default.
- **The shadow tears with the body**, off the SAME ranks: a shadow keeping its silhouette under a body
  full of holes reads as a second, whole avatar lying underneath. `AvatarData.TakeIds` takes
  `AvatarSkinRules.MaxCellCount` ids per grid whatever the skin uses, so a skin change never
  reallocates; unused cells are inactive. That is the cost the graphics switch exists for - off, both
  grids collapse to one square each. `ResourceSettings.InframeCapacity` is a reserve rather than a cap;
  every screen creates exactly one avatar, so it is worth knowing before putting several on one screen.
- **A skin picks each CELL's shape, never the body's.** The grid stays: a cell draws one part - a
  catalogue shape or the skin's own, turned, mirrored and scaled inside its cell - in one of three
  colour slots, tinted towards the dash colour while dashing. `size` scales the body and shadow
  containers only; the collider is derived from `RunData.avatarScale` and never moves.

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
- **`AvatarRingStyle`** - the ring colours, in CODE rather than in the skin: the hitbox ring IS the
  hitbox, and a skin must not be able to hide it. White at three alphas: the
  ring carries no meaning a hue could express and a custom body can be any hue. **A spent segment is
  near-black, not transparent** - alpha was the first thing to fail in front of the author: a white dot
  at a quarter alpha over a pale body is still a white dot, so the ring read as full at every health.
  The opacity slider multiplies both colours, so it stays a volume control rather than the thing that
  encodes health. A per-player ping colour is multiplayer's question, not a skin's.

**Who feeds them.** Every screen with an avatar does, every frame - `AvatarController.SetLives` (the count the run
was GIVEN and the count LEFT, two different questions) plus `HitboxOpacity` from
`UserSettings.Interface.HitboxRingOpacity`. A controller nobody calls `SetLives` on draws no ring at
all; the menu arena, the Avatar Hub and the editor preview call it with `(0, 0)`, i.e. immortal, so
their ring is permanently full.

**The layer offsets are `AvatarInitData`'s** (`HitboxRingLayerOffset` **-0.05**, between the shadow
and the body; `ShieldRingLayerOffset` 0.3 and `PingRingLayerOffset` 0.35, above the whole avatar) and
all three stay inside the band's `+0.5/-0.4` window. The two sweeps stay on top because they are
events rather than anatomy, and one of them answers "where am I" - a question a body must not
swallow.

## Skins

A skin is ONE JSON file under `skins/` (an `AvatarSkin`, SDK domain at `ModelGenerations.V3_ImproveAppearance`;
the format key by key is the public `1_game/16_skins` page). It carries its own `AvatarSkinId` and is
written as `<id>.json`; `skins/selection.json` (`AvatarSkinSelection`) names the worn one by that id, or
`AvatarSkinId.Classic`. The choice lives beside the skins, not in `UserSettings`, so it travels with the
folder and no existing model changed.

- **Three sources.** Built-ins (`AvatarSkinBuiltins.Classic`, no file - a fresh `AvatarSkin` IS the
  classic avatar, colours owned by `AvatarSkinDefaults`), the player's files, and the shipped presets
  (`StreamingAssets/AvatarKit/presets.blob`, one `AvatarSkinPack` in the blob format - a build file
  packed from the `AvatarSkinPresets` table, never edited by hand). A preset carries geometry and its eyes:
  picking one replaces the grid, `Cells`, `Parts`, `Meshes` and the `Eyes` bit of the worn file and keeps
  its colours, stretched to the preset's colour count by repeating the last. The Classic card is a preset
  too - its cube goes into the skin; the built-in mascot itself is worn from "My skins".
- **The format is numbers, not text.** The grid is `Columns` x `Rows` plus a 64-bit `Mask`
  (`AvatarSkinMask`: bit `row * 8 + column`, row 0 at the bottom, a stride of `AvatarSkinRules.MaxGridSide`
  whatever the width, so a cell keeps its bit when the grid is resized). `Cells` holds one part index
  per filled cell in ascending bit order, or nothing for "part 0 everywhere". A part names a
  `ShapeId` - a catalogue shape or one of the skin's own `Meshes` - and an index into `Colors`; colours
  and meshes are stored once and shared by every part that uses them.
- **Everything but the grid is optional.** `Elements` (`AvatarSkinElements`) says which of the eyes,
  hands, shadow, the three effects and the dash tint the skin draws. A fresh skin and the classic one are
  `AvatarSkinElements.Classic`: everything but the hands, which are opt-in (the avatar settings' own
  `showMask` lets them through; the skin decides). A part switched off keeps its
  colour. `AvatarData` stores the complement, so an avatar that never received a skin draws every part,
  and a screen's `AvatarShowMask` can only take more away.
- **Identity is the id inside the file, not the file name.** `AvatarSkinService` looks at `<id>.json`
  first and scans the folder only when that misses, so a file dropped in under any name is still
  found and saved back where it is. A scan reports a file whose id is missing, built-in or already
  taken by an earlier file. Built-in ids are version-0 guids (`AvatarSkinId.IsBuiltin`), which
  `Guid.NewGuid` never produces; the presets carry such ids too, so none of them can be a file.
- **What is read when.** `AvatarSkinService.LoadActive` runs once in `RootEntryPoint`, after
  `PlayerService.InitGame` (a custom shape needs a registry to become a mesh in) and before the first
  screen boots: the selection and the ONE file it names. The folder scan, the preset pack and every
  preview happen only when the Avatar Hub asks. Anything unreadable, invalid or newer wears the
  classic skin and leaves `selection.json` alone.
- **Resolution.** `AvatarSkinValidation` (SDK) says whether a skin is drawable; `AvatarSkinResolver`
  turns it into `AvatarSkinState` - the mask restrided to the grid's own width (`cellParts`, index 0
  bottom-left), parts as `ShapeId`s with an own mesh swapped for the id it was registered under, alphas,
  size and scales clamped (`AvatarSkinRules`). An invalid skin resolves to `AvatarSkinState.Default`;
  the editor's half-made skin is drawn through `ResolveUnchecked`, which only needs it to hold together.
- **A skin's up is its front.** The heading (`RunData.avatarAngle`) is 0 facing right, as the eyes and
  hands read it, so the body and its shadow turn by `avatarAngle - AvatarData.BodyFacing`: a triangle
  walking up points up. An avatar spawns at `BodyFacing`, upright.
- **A worn skin is drawn baked.** `RectTransform2D.Apply` multiplies a child's scale by its parent's
  axis by axis (no shear), so a turned cell under the body's dash squash stretched along the wrong axis.
  `AvatarSkinService.Wear` therefore draws `AvatarSkinBaking.BakeTransforms(model)`: every turned or
  mirrored part becomes a mesh of its own with the turn applied, and every cell is drawn unturned. The
  worn model, and the file, keep the parts as written.
- **Mesh lifecycle.** Only the worn skin's own meshes are registered, through `IAvatarSkinMeshes`
  (`RegistryManager.AddUserShape`), each under a FRESH `ShapeId` - a mesh's id is the skin's own name
  for it, and two files may reuse one, or a level's. Switching skins unregisters the previous ones first.
  `AvatarData.SetSkin` maps every part's id into the `LevelState` (`ShapeInstancesGroup.AddShape`) and
  repoints each cell (`SetInframeShape`); per frame it reads only `cellParts` and the small
  per-part `AvatarCellLook`, because the struct is copied every frame.
- **The first edit of a built-in creates a skin** with a fresh id (named `AvatarSkinService.FirstSkinName`)
  and selects it, so "a skin is one file" holds from then on; Duplicate and an import whose id is
  missing or taken also take a fresh one. Every write takes the busy slot, writes atomically and
  respects `FileLoaderService.GameSavesSuppressed` (the choice holds in memory).
- **Cloud and transfer.** `ProfileCategory.Skins` is a plain folder category: Steam Cloud syncs it file
  by file, newer side wins (a pull sets `CloudSyncReport.SkinsChanged`), a profile import carries it;
  both call `AvatarSkinService.Reload`. That enum variant is why `ProfileManifest` took generation 3
  (`ProfileManifestV2ToV3`) - an archive written since cannot be opened by an older build.
- **The Avatar Hub** (`Services.AvatarHub`, scope key `AvatarHub`) is its own screen: an empty arena
  whose live avatar IS the preview, framed closer than the default camera beside a panel that takes half
  the screen (`AvatarHubCameraService`). The avatar walks waypoints and dashes to every third
  (`AvatarWander`) until the bottom-left switch hands it to the player. The panel is one scroll -
  shapes, colours, body parts, editor - with a bar that jumps to each; "My skins" is a modal. It edits a
  working copy and saves it once, debounced, and only while it is drawable (`AvatarSkinEditing`, the
  reason shown under the grid otherwise); the live avatar follows through `AvatarSkinService.Changed`,
  which `InframeAvatarService` turns into `SetSkin` on every live avatar. Colours picked there derive
  the hands, trails and dash tint from colours 0 and 1 (`AvatarSkinDerivation`); the damage burst stays
  the default red. The editor paints parts into cells, resizes and turns the grid
  (`AvatarSkinEditing.Rotate`: the turn is baked into the skin's own meshes, a mirrored part's turned
  the other way; a catalogue shape takes it through its part's rotation), edits a part's shape, colour, turn, mirror and
  scale, and draws a skin's own mesh in the level editor's vertex canvas (`Services.Shared`'s
  `ShapeMesh/`). Only the arena - the space the panel leaves - carries `control-surface`, so a press
  anywhere else steers nothing. Icons draw the eyes and hands where the avatar puts them
  (`AvatarPreviewFace`, read off `AvatarSettings`), when the skin has them on.
- **New skins start from chance.** "Create skin" and the Random button take a random preset other than
  Classic in a random palette scheme (`AvatarSkinRandom`: one hue at a middle rung, the rim a rung deeper
  or a neighbouring hue, eyes dark on a pale body). Classic stays every player's default.
- **Telling avatars apart in a room** (`AvatarIdentity`, `Docs/Plans/MULTIPLAYER_PLAN.md` section 2):
  seats in join order, a seat colour each; a remote avatar whose body colour is too near the local one's
  or an earlier seat's takes the seat hue at its own lightness, its ring takes the seat colour and its body
  draws at `AvatarIdentity.RemoteAlpha`. `InframeAvatarService.SetIdentity` applies a look to one avatar
  (`AvatarData.SetIdentity` holds the ring and alpha); the local avatar is never altered.
- **Presets are a curated table** (`AvatarSkinPresets`, SDK, pure): Classic, then the silhouettes, then
  a few dozen generator seeds picked by eye. Edit the table, run `Tools/Avatar Kit/Pack Presets`;
  `AvatarSkinPackTests` fails when the table and the pack disagree.
  - **Silhouettes** (`AvatarSkinSilhouettes`) are the body shapes the eyes suit: a convex outline - a
    circle, a polygon, a dome - cut over a square grid. A cell fully inside is a catalogue square, one
    covered less than `MinCoverage` is left empty, and every other cell is a mesh of the skin's own, the
    outline clipped to it. A slice is stored once: every cell reaching it by a quarter turn and a mirror
    is a part, so a circle on 8x8 needs a handful of meshes. The edge band takes colour 1, the inside
    colour 0, and the eyes are on. Damage still dims them cell by cell.
  - **Patterned presets** come from `AvatarSkinGenerator` (seeded, pure): identicon-style bodies, a random
    left half mirrored to the right, optionally top to bottom, accepted only when one 4-connected piece
    touching all four sides and NOT a face (`AvatarSkinGenerator.LooksLikeAFace`) - two enclosed holes
    read as eyes, a crooked or wide one as a mouth, so only a single centred box hole, a ring, survives.
    Each cell's band - rim, inner, core, by Chebyshev distance to an empty cell or the border - becomes
    one part in colour 0, 1 or 2, shaped by the style (`AvatarSkinGenerator.Styles`). They are abstract
    bodies, so they ship with the eyes off.
- **The palette** is `AvatarColorPalette`, literals off one OKLCH recipe stated in its header.
