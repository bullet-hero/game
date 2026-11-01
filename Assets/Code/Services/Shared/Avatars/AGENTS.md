# AGENTS.md - `Assets/Code/Services/Shared/Avatars`

Read `Assets/Code/Services/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.

The player-avatar rendering subsystem, shared by `Services.Game` and the editor's preview avatar. The
full description is `Docs/Architecture/AVATAR_RENDERING.md`; why it looks like this is
`Docs/Issues/AVATAR_HUD_HISTORY.md`; the movement is `Docs/Architecture/AVATAR_MOVEMENT.md`.

## Mental model

- **`AvatarData` is the only type here that touches `ObjectId`s/`LevelState`** (build/mutate against
  `LevelStateBuilder`); `AvatarController` is pure per-frame animation math around the SDK's
  `AvatarMovement` value, whose balance is `AvatarRules` constants, never fields on `AvatarSettings`.
- **`AvatarSettings` is one `RootScope`-level instance**, not registered per scope. Lifecycle glue is
  `Services.Root`'s `BaseAvatarService`; the live-avatar dictionary is `InframeAvatarService`.
- **`AvatarInput` has two shapes - a cursor to chase or a bare direction** - and is the only thing a
  bot may produce. The avatar never learns which device drives it (`Docs/Architecture/CONTROLS.md`).

## Invariants

- **The body is the worn skin's grid (`ShatterGridMath`, classic 5x5) under a `BackgroundId`
  CONTAINER**; wholeness is how many FILLED cells are lit, an empty cell is never drawn. A lost cell
  is a GHOST (`GhostDarken`/`GhostAlpha`), never removed; the shadow tears off the SAME ranks with no
  ghosts.
- **Ranks are built once per seed in `AvatarData`**, never a per-frame score against wholeness (a
  sum of weights is a bell). The seed is REROLLED per death in `Reset` - the one deliberate exception
  to "addressed, not drawn".
- **Wholeness moves at a constant rate fixed per change** (`MoveTowards`, `BreakTime`/`RepairTime`),
  floored at one filled cell (`AvatarController.FilledCellCount`); the last cell holds lit while
  anything is left (`CellAlpha`).
- **`GraphicsSettings.Avatar.Render` off collapses each grid to one square**; on, an avatar takes
  `AvatarSkinRules.MaxCellCount` cells per grid - mind `ResourceSettings.InframeCapacity` before
  putting several on one screen.
- **The hitbox ring is drawn at `AvatarRules.CollisionScale` UNDER the body**; its segment count is
  fixed per run and divisible by the life count - spending a life darkens dots, never removes them.
- **There is no clipping in the content path** - hence `RingSweepMath` sweeps, not a circular
  progress bar; and an eye closes by squashing (`EyeOpennessMath`), never by a body-coloured lid.
- **Ring colours are code (`AvatarRingStyle`)**, not skin; a spent segment is near-black, not
  transparent. They stay code: the hitbox ring must not be skinnable.
- **Every screen calls `AvatarController.SetLives` every frame** - no call means no ring; the menu
  arena and editor preview pass `(0, 0)` (immortal).
- **Layer offsets are `AvatarInitData`'s and stay inside `+0.5/-0.4`**; the hitbox ring sits between
  shadow and body, the two sweeps above the whole avatar.
- **A skin is one file, resolved by `AvatarSkinResolver`; only the worn one is read at launch** -
  `Docs/Architecture/AVATAR_RENDERING.md`, "Skins".

## Docs

- `Docs/Architecture/AVATAR_RENDERING.md` - every type here, the grid body, the three rings, the eye,
  who feeds them, the layer offsets.
- `Docs/Issues/AVATAR_HUD_HISTORY.md` - what was tried and refuted; colours, layers and effects facts.
- `Docs/Architecture/AVATAR_MOVEMENT.md` - `AvatarMovement`, `AvatarRules`, damage stages.
