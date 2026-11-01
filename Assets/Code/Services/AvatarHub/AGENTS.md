# AGENTS.md - `Assets/Code/Services/AvatarHub`

Read root `AGENTS.md` first. This file is folder-local: `Services.AvatarHub` (asmdef), the Avatar Hub -
the screen where the worn skin is chosen and edited on the live avatar. How skins work end to end:
`Docs/Architecture/AVATAR_RENDERING.md`, "Skins"; player-facing: `DocsPublic/<lang>/docs/1_game/16_skins.md`;
the plan it was built from: `Docs/Plans/AVATAR_HUB_PLAN_COMPLETED.md`.

## What it is made of

- **Everything with logic lives below it**: the skin service (`Services.Root`'s `AvatarSkinService`),
  the pure edits (`Services.Shared`'s `Avatars/AvatarSkinEditing`), the walk (`Avatars/AvatarWander`),
  the vertex canvas (`Services.Shared`'s `ShapeMesh/`). This assembly is wiring, one camera rule and the
  views; the tests are where those live.
- **`AvatarHubArenaService`** - the sandbox's empty level with no hazards, claimed and released the same
  way (`Assets/Code/Services/Sandbox/AGENTS.md`).
- **`AvatarHubAvatarService`** - immortal; `BotPlays` drives it through `BaseAvatarService`'s
  `TryGetScriptedInput`, off hands it to the player's device. It clamps to `HalfArea` itself, so the
  level camera that `ClampToCameraView` reads is never consulted. `Damage` overrides the shown
  wholeness after the controller's own easing.
- **`AvatarHubCameraService`** - moves only the Unity camera: `ZoomScale` of the default view, the
  world origin centred in the space the panel leaves, which `AvatarHubView.Layout` measures.
- **Views** - `AvatarHubView` (the panel, every list built in C#), `AvatarSkinsModalView`,
  `AvatarMeshEditorView`, and two elements: `AvatarSkinPreviewElement` (a skin drawn as UI geometry) and
  `AvatarSkinGridElement` (the editor's canvas over it).

## Invariants and traps

- **Only a drawable skin is saved.** An edit that breaks the body (too few cells, two pieces) is shown
  with its reason and kept on screen; the debounced save checks again before writing.
- **The editor's grid draws `Unchecked`** - a half-made skin would otherwise resolve to the classic
  state and be drawn with the wrong part geometry.
- **The Classic card is a preset like the others** - its cube goes into the worn skin. The built-in
  mascot itself is worn from "My skins".
- **Random is off while the built-in is worn** - the built-in is read-only, so a roll would write a new
  file; "Create skin" is the way to a new random one.
- **Only the arena steers.** `control-surface` sits on the `arena` element, fitted to the free space by
  `AvatarHubView.Layout`; the screen's root is pickable, so a press anywhere else is blocked.
- **Leaving flushes the pending save** (Back, the cancel binding, `HideImpl`); "My skins" flushes it
  before anything there changes which skin is worn.
