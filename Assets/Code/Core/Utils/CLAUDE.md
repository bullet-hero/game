# CLAUDE.md — Assets/Code/Core/Utils

Read `Assets/Code/Core/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Utils/

static math/helper classes: `EffectGameStatic`/`AudioGameStatic` (shader-property/
  mixer-parameter index tables, see "Files that punch above their size"), `EffectDefaults` (the
  effect property default VALUES, split out of `EffectGameStatic` because Burst runs a type's
  static constructor at compile time — see below), `CameraMath`,
  `ComponentUtils`, `CompositeShapeUtils`, `Easings`, `LayerMath` (see below), `RandomTracks`
  (see "Determinism"), `ShapeMeshUtils`/`ShapeShaderResolver` (see "Shapes: geometry and the two
  render paths"), `PathUtils`, `ResourceUtils`, `SerializationModeUtils`, `UIMath`,
  `WebRequestUtils`, plus the four that own image loading — `ImageHeaderReader` (what a PNG's or
  JPEG's header states, read without decoding), `TextureLoadPlanner` (author's `TextureAuthoring`
  x player's `TexturesGraphicsSettings` x device -> one `TextureLoadPlan`), `TextureDecoder`
  (executes it: decode, repack, resize, mips, compress, wrap, drop the CPU copy) and
  `TextureLoadReport` (what one image actually became, DERIVED from the file's header plus the live
  texture, never stored — see the root CLAUDE.md's "Loading a level's images").
  - **`TextureDecoder` is the only place in this project that writes a wrap mode**, which is why the
    editor's `SetTextureWrap` reimports rather than poking `Texture2D.wrapModeU` on the registry's
    live texture: a second writer could disagree with the first, and a reload would silently revert
    it. It writes the two axes SEPARATELY (`wrapModeU`/`wrapModeV`, authored per axis since a strip
    that tiles along one axis is ordinary content) — never `wrapMode`, which sets all three at once
    and would flatten the pair into whatever U said.
  - **`TextureLoadPlan` carries `Filter` AND `Resample`**, and they are two questions rather than
    one member: how the finished texture is DRAWN is the player's `Filtering` overruled by the
    author's `Sampling` (sharp against soft is a look and costs the same either way), while how it is
    filtered while being RESIZED answers to `Kind == PixelArt` and to nothing else. `Repack` reads
    `Resample`; reading `Filter` there would let a player who chose Point globally — or an author who
    asked for hard pixels — turn every downscale into a nearest-neighbour one.
  - **`CursorResolver`** turns one frame of device input into a WORLD-space cursor target, as pure
    math with no engine state — which is what lets the whole device x mode matrix be tested with
    nothing attached. Two spaces meet here and mixing them up is the mistake to avoid: a sample is
    NORMALIZED to the camera rect (so a mouse, a stick and a tilt arrive comparable and a level plays
    the same on any screen), a target is in WORLD units rotated and scaled by the camera. Nothing in
    between is ever stored in pixels. Clamping the result into the camera is deliberately NOT done
    here — the project already has one place for that.
  - **`FrameDurationMath`** answers "how long is this level, really". `FrameDuration` is a COUNT, so
    the last legal frame is `FrameDuration - 1`, and a `FrameSpan`'s `EndFrame` is already the
    boundary after its last frame — which is why fitting content takes the largest `EndFrame`
    as-is while level-global keyframes still need the `+1` (a keyframe IS a frame, not a boundary).
    Per-object keyframes are deliberately not scanned: their `Frame` is LOCAL to the owning object,
    so the object's own span already bounds them.
  - **`ObjectSplitMath`** — where an object sits relative to a cut frame (`SplitSide`), for the
    editor's blade.
  - **`ActiveMath`** — the `Active` counterpart of `LayerMath`: the flag is INHERITED down the
    hierarchy exactly as layers are summed, so an object whose own checkbox is ticked can still be
    wholly absent from the level. Two questions kept apart on purpose — `IsActiveInHierarchy` is
    what the level does with the flag, `IsAncestryActive` is the ancestors alone, which is the one
    the editor's brief line reports (an object switched off by hand is already shown by the Active
    toggle beside it). Bounded by the object count against cyclic author data, like every walk here.
  - **`AntiAliasingModeUtils`** — the enum-to-URP mapping behind `UserSettings.Graphics
    .AntiAliasing`; see root CLAUDE.md's anti-aliasing entry for why the offered set is MSAA and
    FXAA and nothing else.

  - **`OrientationMath`** — the whole orientation ladder, and it answers TWO questions that must not
    be conflated: `ResolveLock` is what a phone is TOLD (level beats player setting, editor beats
    both, reached on mobile alone), `ResolvePortrait` is what every platform MEASURES from its own
    aspect, with a hysteresis band around 1:1 because a class flip relayouts the whole panel.
    `ResolveDisplayed` is the third: on a desktop the settings row is an instrument reporting the
    window's shape, not a control. Every member takes `PlatformKind` as an argument and reads no
    `Application`/`Screen` — the contract `InputPlatformRules` keeps, which is why this lives here
    rather than beside it (orientation is not input, and that file's header says so about itself).
  - **`DisplayModeUtils`** — the one place the SDK's `WindowMode` becomes `UnityEngine
    .FullScreenMode`. Written as a switch rather than a cast even though the values line up, because
    a cast is a silent dependency on an enum this project does not own.

  - **`LayerMath.GetGlobalLayer(objectId|obj, IObjectScope)`** is the edit-time counterpart of what
    `RectTransform2D.Apply` already does at runtime (`layer += parent.layer`): `Layer` is local to an
    object's immediate parent *everywhere*, so anything that needs a real draw order must sum the
    parent chain rather than read `obj.Layer`. Both overloads tolerate an unresolvable id (`Null`/
    `Camera`/`LocalPlayer`/`PrefabRoot`/missing → contributes 0), and the `RectObject` overload works
    for an object not yet inserted into the scope (timeline rebuild loops, creation previews). It
    guards against parent cycles by object count and `BHLogger.LogWarning`s instead of hanging —
    a cycle is a graph invariant (`GraphRule.ParentCycle`), and the game's own load path skips
    validation entirely (`LevelLoaderService` defaults `LoadLevel` to `LevelValidation.Skip`).
    A third, **native** overload `(objectId, in NativeHashMap Id2ParentId, in NativeHashMap Layers)`
    is the per-frame twin used by `BuildInstancesJob` to key randomness (see "Determinism") — same
    result, bounded by `LevelRules.MaxObjectDepth` instead of by the object count, and silent rather
    than logging, since it runs inside a job.
  - **`LayerMath.FindFirstFreeLayer` / `FindFreeLayerOffset`** answer "where does a new object go in
    draw order". The first moved here from `CreateObjectOperation` (still its thinnest caller) once a
    paste needed the same answer without being an operation; the second is its multi-object form and
    is deliberately **not** a loop over it — moving N objects one at a time lets each settle into the
    nearest hole, which collapses the spacing the author gave them, so one shared offset moves the
    whole set exactly like the paste's single frame offset does for time.
  - **`ObjectSubtreeUtils`** is the copy/paste counterpart of `PrefabMaterializer` — `Collect` deep-
    copies a selection plus everything under it (an object whose parent stayed behind becomes a root,
    a placement's materialized children are skipped since the copy re-materializes them),
    `Materialize` writes it into a scope with fresh ids, remapped parents and root-only frame/layer
    offsets. It is kept separate from `PrefabMaterializer` because that service owns a placement's own
    identity (`ObjectIds`/`Modifications`/resync/cycle checks) and an authored selection has none —
    but the two share the Copy → mint → remap → shift shape, so read `MaterializePlacement`/
    `RemapParents` alongside it if either changes. Free of `LevelState` and every Unity type on
    purpose (`Tests/ObjectSubtreeUtilsTests`); writing the result into `LevelState` and
    re-materializing any copied placement are `GameEditor`'s `OpLevelPasteObjects`' job.
  - **`HierarchyMath`** is `LayerMath`'s depth counterpart and the single owner of the parent-depth
    budget: `GetDepth` (chain length **including the object itself** — so an object parented under X
    has exactly `GetDepth(X)` ancestors), `GetSubtreeHeight`, `GetTemplateDepth`, and the two
    `WouldExceedDepth` overloads used by `GameEditor`'s `OpLevelObjectParent` (reparent) and
    `PrefabMaterializer` (materialize/resync). The cap is `LevelRules.MaxObjectDepth` = 15, one below
    the player's `LevelPlayerSettings.MaxChildInherit` (16, the `stackalloc` in
    `BuildInstancesParentingJob`) — the spare level is what the editor's own selection/gizmo overlays
    occupy, and `GamePlayer.Tests/ParentDepthBudgetTests` pins the two constants together. Every walk
    is bounded, since author data can be cyclic.
