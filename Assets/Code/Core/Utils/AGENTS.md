# AGENTS.md - `Assets/Code/Core/Utils`

Read `Assets/Code/Core/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.

## Folder index, by question

- **Effect/audio tables** - `EffectGameStatic`/`AudioGameStatic` (shader-property/mixer-parameter
  index tables, `Docs/Architecture/RUNTIME_MODEL.md`, "Static state a job can reach"). `EffectDefaults` holds the
  effect default VALUES apart from them because Burst runs a type's static constructor at compile time.
- **Images** - `ImageHeaderReader` (what a PNG's or JPEG's header states, without decoding),
  `TextureLoadPlanner` (author's `TextureAuthoring` x player's `TexturesGraphicsSettings` x device ->
  one `TextureLoadPlan`), `TextureDecoder` (executes it: decode, repack, resize, mips, compress, wrap,
  drop the CPU copy), `TextureLoadReport` (what one image became, DERIVED from header + live texture,
  never stored), `LevelLogoFile` (which of two names a cover takes). Audio: `AudioLoadPlanner`.
- **Hierarchy** - `LayerMath`, `ActiveMath`, `HierarchyMath`, `ObjectSubtreeUtils`, `NameIdSuffix`,
  `PrefabPackUtils`. **Frames** - `FrameDurationMath`, `ObjectSplitMath` (`SplitSide`, the blade).
- **Shapes** - `ShapeMeshUtils`/`ShapeShaderResolver`, `CompositeShapeUtils` (`Assets/Code/Core/AGENTS.md`,
  "Shapes: geometry and the two render paths"). **Randomness** - `RandomTracks` (`RANDOMNESS.md`).
- **Device and display** - `CursorResolver`, `OrientationMath`, `DisplayModeUtils`,
  `AntiAliasingModeUtils` (the enum-to-URP mapping behind `UserSettings.Graphics.AntiAliasing`; why
  only MSAA and FXAA are offered is the root `AGENTS.md`'s anti-aliasing entry).
- **Level card** - `ResourceCreditUtils`. The rest: `CameraMath`, `ComponentUtils`, `Easings`,
  `PathUtils`, `ResourceUtils`, `SerializationModeUtils`, `UIMath`, `WebRequestUtils`.

## Invariants and traps

- **`TextureDecoder` is the only writer of a wrap mode**, per axis (`wrapModeU`/`wrapModeV`), never
  `wrapMode`. `TextureLoadPlan.Filter` (how it is drawn) and `Resample` (how it is resized, answers
  `Kind == PixelArt` alone) are two questions; `Repack` reads `Resample`. -> `TEXTURE_LOADING.md`
- **A cover's name comes from its bytes** (`LevelLogoFile`, `ImageHeaderReader.ReadFormat`); `Place`
  returns the name to write into `LevelMeta.LevelLogo` and deletes the other. -> `RESOURCES.md`
- **`ResourceCreditUtils` reads `metadata.json` alone** (never `level.json`); the single-audio fallback
  is load-bearing, two featured records are not an error. -> `RESOURCES.md`
- **`AudioLoadPlanner`**: an editor session always decodes whole, a game keeps audio compressed on
  mobile alone. Never diagnose it by `AudioClip.loadType`. -> `RESOURCES.md`
- **`CursorResolver`**: a sample is NORMALIZED to the camera rect, a target is WORLD units; nothing in
  between is stored in pixels, and it does not clamp. -> `CONTROLS_HISTORY.md`
- **`FrameDurationMath`** derives everything from one `GetLastContentFrame` scan
  (`FrameRules.NoFrame` when empty) - never add a ±1 of your own. -> `FRAMES_AND_SPANS.md`
- **`Layer` is parent-relative**: `LayerMath.GetGlobalLayer` sums the chain; its native overload is
  `BuildInstancesJob`'s twin, bounded by `LevelRules.MaxObjectDepth` and silent. `ActiveMath` is the
  same for `Active` (`IsActiveInHierarchy` vs `IsAncestryActive`). -> `OBJECT_HIERARCHY.md`
- **Free-layer search** (`FindFirstFreeLayer`/`FindFreeLayerOffset`): only occupied RESOLVED spans
  count, one shared offset with each root blocked by its own frames (never a loop), the template's
  `Prefab.Root` lane added by hand, an ignore set for folded lanes, a split passes nothing.
- **`HierarchyMath` is a forwarding facade** over `BH.SDK.Utils.ObjectDepthUtils` - nothing here may
  grow a body. `LevelRules.MaxObjectDepth` sits one below `LevelPlayerSettings.MaxChildInherit`,
  pinned by `ParentDepthBudgetTests`.
- **`ObjectSubtreeUtils`**: frame offset on every copy, layer offset on roots only;
  `CollectKeepingParents` is the duplicate's entry; reserved parents are checked against the
  destination (`ResolveRootParent`); `Materialize` renumbers via `NameIdSuffix`; a delete uses
  `CollectIds` so no orphan is left. Shares its shape with `PrefabMaterializer` - change both.
- **`NameIdSuffix`** rewrites only an all-digit suffix after the LAST underscore, never adds one.
- **`PrefabPackUtils` mirrors `PrefabMaterializer` rule by rule**, promotes a lone plain `RectObject`
  to `Prefab.Root`, keeps materialized copies. -> `Docs/Editor/PREFAB_MODE.md`
- **`OrientationMath`**: `ResolveLock` (told) / `ResolvePortrait` (measured) / `ResolveDisplayed`
  never conflated; takes `PlatformKind`, reads no `Application`/`Screen`. -> `SCREEN_ORIENTATION.md`
- **`DisplayModeUtils`** maps `WindowMode` with a switch, never a cast. -> `WINDOW_AND_DISPLAY.md`
- Every walk over the parent chain is bounded: author data can be cyclic.

## Docs

- `Docs/Architecture/OBJECT_HIERARCHY.md` - layers, activity, depth, free-layer search, subtree copies.
- `Docs/Architecture/TEXTURE_LOADING.md` - how an image is planned and decoded.
- `Docs/Architecture/RESOURCES.md` - `AudioLoadPlanner`, the cover's name, the card's credit line.
- `Docs/Architecture/FRAMES_AND_SPANS.md` - a level's length and a cut.
- `Docs/Editor/PREFAB_MODE.md` - `PrefabPackUtils` beside `PrefabMaterializer`.
- `Docs/Architecture/SCREEN_ORIENTATION.md`, `WINDOW_AND_DISPLAY.md` - orientation and window mode.
- `Docs/Issues/CONTROLS_HISTORY.md` - `CursorResolver` and the device x mode matrix.
