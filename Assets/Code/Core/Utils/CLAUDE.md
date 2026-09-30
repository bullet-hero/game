# CLAUDE.md - Assets/Code/Core/Utils

Read `Assets/Code/Core/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Utils/

static math/helper classes: `EffectGameStatic`/`AudioGameStatic` (shader-property/
  mixer-parameter index tables, see "Files that punch above their size"), `EffectDefaults` (the
  effect property default VALUES, split out of `EffectGameStatic` because Burst runs a type's
  static constructor at compile time - see below), `AudioLoadPlanner` (see below), `CameraMath`,
  `ComponentUtils`, `CompositeShapeUtils`, `Easings`, `LayerMath` (see below), `RandomTracks`
  (see "Determinism"), `ShapeMeshUtils`/`ShapeShaderResolver` (see "Shapes: geometry and the two
  render paths"), `PathUtils`, `ResourceUtils`, `SerializationModeUtils`, `UIMath`,
  `WebRequestUtils`, `ResourceCreditUtils` (which resource a level CARD credits - see below), plus
  the four that own image loading - `ImageHeaderReader` (what a PNG's or
  JPEG's header states, read without decoding), `TextureLoadPlanner` (author's `TextureAuthoring`
  x player's `TexturesGraphicsSettings` x device -> one `TextureLoadPlan`), `TextureDecoder`
  (executes it: decode, repack, resize, mips, compress, wrap, drop the CPU copy) and
  `TextureLoadReport` (what one image actually became, DERIVED from the file's header plus the live
  texture, never stored - see the root CLAUDE.md's "Loading a level's images"), plus
  `LevelLogoFile` (which of the two names a cover takes - see below).
  - **`TextureDecoder` is the only place in this project that writes a wrap mode**, which is why the
    editor's `SetTextureWrap` reimports rather than poking `Texture2D.wrapModeU` on the registry's
    live texture: a second writer could disagree with the first, and a reload would silently revert
    it. It writes the two axes SEPARATELY (`wrapModeU`/`wrapModeV`, authored per axis since a strip
    that tiles along one axis is ordinary content) - never `wrapMode`, which sets all three at once
    and would flatten the pair into whatever U said.
  - **`TextureLoadPlan` carries `Filter` AND `Resample`**, and they are two questions rather than
    one member: how the finished texture is DRAWN is the player's `Filtering` overruled by the
    author's `Sampling` (sharp against soft is a look and costs the same either way), while how it is
    filtered while being RESIZED answers to `Kind == PixelArt` and to nothing else. `Repack` reads
    `Resample`; reading `Filter` there would let a player who chose Point globally - or an author who
    asked for hard pixels - turn every downscale into a nearest-neighbour one.
  - **`LevelLogoFile`** answers which of the two names the format reserves a cover takes
    (`logo.png` / `logo.jpg`), **from the file's own bytes** rather than from what the source was
    called - a picked location, a `content://` document above all, is not obliged to carry a
    truthful extension, and the editor used to write every cover through as `logo.png`. A
    mislabelled file still PLAYS (the decoder sniffs bytes) but lies to every tool that opens the
    level folder afterwards, and the Afterbeat export reads `logo.jpg` as a fact about the file.
    Nothing probes for the second name - `LevelLoaderService` loads exactly the uri
    `LevelMeta.LevelLogo` holds - so `Place` answers with the name the caller must then write into
    the metadata, and deletes the other one: a level has exactly one cover, which the old single
    fixed name gave for free. The question it asks is `ImageHeaderReader.ReadFormat`, the SIGNATURE
    alone, deliberately weaker than `Read`: a JPEG whose frame header never arrives is still a JPEG
    as far as its NAME is concerned.
  - **`ResourceCreditUtils`** answers which resource a level's CARD names, from `metadata.json`
    alone. That constraint is its whole shape: which track is "the music" is a fact of `level.json`,
    and presenting a level may never open that file. So the record says it about itself
    (`ResourceMeta.ResourceFeatured`) and this picks the first audio record carrying the flag.
    **The single-audio fallback is not a convenience** - every `metadata.json` written before the
    flag reads it back as false, silently, so without it the feature would stay invisible until
    somebody reopened each level and ticked a box. Two featured records is authored data rather than
    an error: the card has one line, the first in list order wins, and there is deliberately no
    validation rule and no repair. An empty line is the ANSWER, not a placeholder - the card hides a
    fact it does not have instead of writing "unknown". **`linked: true` makes the line clickable**:
    the title carries `ResourceUrl`, each author their own `Url`, as bare `<link>` tags with no
    colour (the card keeps its look), and `Link`/`IsLinkable` refuse anything that is not an http(s)
    address or could close the tag early - the url is the author's own text. The level screen's
    authors line reuses `Link` for `LevelMeta.LevelAuthors`.
  - **`CursorResolver`** turns one frame of device input into a WORLD-space cursor target, as pure
    math with no engine state - which is what lets the whole device x mode matrix be tested with
    nothing attached. Two spaces meet here and mixing them up is the mistake to avoid: a sample is
    NORMALIZED to the camera rect (so a mouse, a stick and a tilt arrive comparable and a level plays
    the same on any screen), a target is in WORLD units rotated and scaled by the camera. Nothing in
    between is ever stored in pixels. Clamping the result into the camera is deliberately NOT done
    here - the project already has one place for that.
  - **`AudioLoadPlanner`** is `TextureLoadPlanner`'s audio twin and answers ONE question: is this
    session's audio decoded whole or kept compressed. An EDITOR session always decodes, on every
    platform including a phone, because it READS its audio rather than only playing it - a
    compressed clip answers no `AudioClip.GetData` (so the timeline draws no waveform) and seeks
    to the nearest packet (so the playhead does not land where it was asked to). A GAME keeps it
    compressed on mobile alone, where the measurements that bought it apply: 4 ms against 385 ms
    to build one 4.2 MB MP3 on a device, ~9 MB resident against ~90 MB for a four-minute track.
    The answer rides on `ResourceContext.Audio`, spliced in by `Services.Shared`'s `GameData
    .SetMeta` from a property the editor's `EditorEntryPoint` raises for its own lifetime and
    RESTORES on `Dispose`. **The mobile EDITOR paying full PCM was the one arm nobody had a number
    for, and it was confirmed on a phone** (2026-09-17): the editor opens and plays there with the
    clip decoded whole. So the split is measured on both sides now, not assumed on one.
    Do not diagnose any of this by `AudioClip.loadType`: for a clip Unity did not import it reports
    an importer default and is measurably wrong both ways round
    (`Docs/Issues/BUILTIN_LEVELS_HISTORY.md`).
  - **`FrameDurationMath`** answers "how long is this level, really". Everything it offers is
    derived from ONE scan for the last occupied frame (`GetLastContentFrame`, which answers
    `FrameRules.NoFrame` for a level holding nothing) - the length through `FrameRules.CountOf`, the
    exclusive end by adding one. That shape is deliberate: three functions each doing their own ±1
    is what made this the easiest place in the project to put an off-by-one.
    Per-object keyframes are deliberately not scanned: their `Frame` is LOCAL to the owning object,
    so the object's own span already bounds them.
  - **`ObjectSplitMath`** - where an object sits relative to a cut frame (`SplitSide`), for the
    editor's blade.
  - **`NameIdSuffix`** - the one place that knows the digits after a name's LAST underscore are the
    object's own id rather than part of what the author called it (`CreateObjectOperation` writes
    `"<Kind>_<id>"`, and an unnamed audio track LISTS as `"Track_<id>"`). `Rewrite(name, id)` is used
    by everything that mints a fresh id for a copy - `ObjectSubtreeUtils.Materialize` and
    `OpLevelPasteAudioTrack`. It never ADDS a suffix (a copy of `intro` stays `intro`) and only
    touches one that is entirely digits (`Wave_2b`, `Boss_v2_intro` and `Shape_-1` are all left
    alone); `Tests/NameIdSuffixTests` is mostly the list of what must not be rewritten.
  - **`ActiveMath`** - the `Active` counterpart of `LayerMath`: the flag is INHERITED down the
    hierarchy exactly as layers are summed, so an object whose own checkbox is ticked can still be
    wholly absent from the level. Two questions kept apart on purpose - `IsActiveInHierarchy` is
    what the level does with the flag, `IsAncestryActive` is the ancestors alone, which is the one
    the editor's brief line reports (an object switched off by hand is already shown by the Active
    toggle beside it). Bounded by the object count against cyclic author data, like every walk here.
  - **`AntiAliasingModeUtils`** - the enum-to-URP mapping behind `UserSettings.Graphics
    .AntiAliasing`; see root CLAUDE.md's anti-aliasing entry for why the offered set is MSAA and
    FXAA and nothing else.

  - **`OrientationMath`** - the whole orientation ladder, and it answers TWO questions that must not
    be conflated: `ResolveLock` is what a phone is TOLD (level beats player setting, editor beats
    both, reached on mobile alone), `ResolvePortrait` is what every platform MEASURES from its own
    aspect, with a hysteresis band around 1:1 because a class flip relayouts the whole panel.
    `ResolveDisplayed` is the third: on a desktop the settings row is an instrument reporting the
    window's shape, not a control. Every member takes `PlatformKind` as an argument and reads no
    `Application`/`Screen` - the contract `InputPlatformRules` keeps, which is why this lives here
    rather than beside it (orientation is not input, and that file's header says so about itself).
  - **`DisplayModeUtils`** - the one place the SDK's `WindowMode` becomes `UnityEngine
    .FullScreenMode`. Written as a switch rather than a cast even though the values line up, because
    a cast is a silent dependency on an enum this project does not own.

  - **`LayerMath.GetGlobalLayer(objectId|obj, IObjectScope)`** is the edit-time counterpart of what
    `RectTransform2D.Apply` already does at runtime (`layer += parent.layer`): `Layer` is local to an
    object's immediate parent *everywhere*, so anything that needs a real draw order must sum the
    parent chain rather than read `obj.Layer`. Both overloads tolerate an unresolvable id (`Null`/
    `Camera`/`LocalPlayer`/`PrefabRoot`/missing → contributes 0), and the `RectObject` overload works
    for an object not yet inserted into the scope (timeline rebuild loops, creation previews). It
    guards against parent cycles by object count and `BHLogger.LogWarning`s instead of hanging -
    a cycle is a graph invariant (`GraphRule.ParentCycle`), and the game's own load path skips
    validation entirely (`LevelLoaderService` defaults `LoadLevel` to `LevelValidation.Skip`).
    A third, **native** overload `(objectId, in NativeHashMap Id2ParentId, in NativeHashMap Layers)`
    is the per-frame twin used by `BuildInstancesJob` to key randomness (see "Determinism") - same
    result, bounded by `LevelRules.MaxObjectDepth` instead of by the object count, and silent rather
    than logging, since it runs inside a job.
  - **`ObjectSubtreeUtils.CollectIds`** is the same walk as `Collect` answering in ids instead of
    copies, and its caller is a DELETE. Deleting a parent and leaving its children behind writes an
    ORPHAN into the file: the runtime declines to draw it (`BuildInstancesJob` clears an orphan's
    Active), the hierarchy has no row to put it under, and the only thing that still reports it is
    the rules analyzer - naming an object the author cannot find. A placement's materialized children
    are walked THROUGH but not returned, since destroying the placement is what removes those.
  - **`LayerMath.FindFirstFreeLayer` / `FindFreeLayerOffset`** answer "where does a new object go in
    draw order". The first moved here from `CreateObjectOperation` (still its thinnest caller) once a
    paste needed the same answer without being an operation; the second is its multi-object form and
    is deliberately **not** a loop over it - moving N objects one at a time lets each settle into the
    nearest hole, which collapses the spacing the author gave them, so one shared offset moves the
    whole set exactly like the paste's single frame offset does for time.
    **A layer is only TAKEN where something is on it**: the searches used to walk every object in
    the scope, so a level whose highest layer was 11 put a new object on 12 even with the playhead
    parked where nothing plays - the number grew forever as the level was authored and an empty
    stretch of timeline could not be started from zero. The span compared is the RESOLVED one,
    matching what the timeline draws, so an object clipped away by its parent occupies no frame and
    therefore no layer.
    **The two ask in different shapes, and that is the difference between them.**
    `FindFirstFreeLayer` takes ONE window, because a create places one object.
    `FindFreeLayerOffset` takes one `(globalLayer, span)` PER ROOT: the offset is still shared -
    letting each root settle into the nearest hole collapses the spacing the author gave them - but
    a root is blocked only by what overlaps ITS OWN frames. It used to merge them into one window
    covering the whole selection, so two roots copied from opposite ends of a level made everything
    between them count as occupied. Global rather than local layers, because a DUPLICATE's roots do
    not share a parent: it keeps each of them under the one it was copied from, and two roots under
    different parents reach different effective layers from the same local one.
    **Both walk the level's own content and stop there.** One pass builds an effective-layer →
    occupied-spans map (plus the highest occupied layer) and both searches query it; everything above
    that layer is free by construction, so nothing walks to `ValueRules.MaxLayer` any more. The old
    offset loop did, a thousand iterations per root, and answered `0` - "overlap in place" - when it
    ran out. What survives of the ceiling is a CLAMP: a level with no draw order left puts the
    highest root on `MaxLayer` and overlaps, which is a content limit rather than a search failure.
    **A TEMPLATE'S ROOT OCCUPIES A LANE AND IS NOT IN `Objects`** - it is a field (`Prefab.Root`), so
    the sweep, which walks the dictionary by design, counted its lane free; the Prefab timeline draws
    the root on exactly that lane, so every object created inside a template was stacked onto the
    root's own row. It is added by hand, with the same overlap test as everything else.
    **Both take an IGNORE SET, and its callers are the author's own gestures at the timeline** - a
    create and a paste, a duplicate through the same paste. A subtree the author has FOLDED away is
    not drawn, so a lane it occupies reads as empty, and climbing over it dropped a new object thirty
    lanes below a folded prefab in what looks like blank space; the paste climbed over the whole
    invisible block the same way. Overlapping hidden content is legal authored data and is the trade
    the fold already makes. The set is collected view-side (`Services.GameEditor`'s
    `TimelineCollapseRules.CollectHidden`) and travels as ids - `Core` cannot see a
    `HierarchyExpansion`. **A SPLIT still answers about the whole scope** and passes nothing, because
    it runs no search at all: the second half IS the object it was cut from and keeps its layer
    (`MaterializePreserving`). Null is also what a caller with no view of the timeline passes - a
    generator run, an import, a test.
  - **`ObjectSubtreeUtils`** is the copy/paste counterpart of `PrefabMaterializer` - `Collect` deep-
    copies a selection plus everything under it (an object whose parent stayed behind becomes a root,
    a placement's materialized children are skipped since the copy re-materializes them),
    `Materialize` writes it into a scope with fresh ids, remapped parents, a frame offset applied to
    EVERY copy and a layer offset applied to the roots alone - a layer is parent-relative and a span
    is not, and folding the two into one root-only branch is what used to drop a pasted subtree's
    children off the timeline.
    **`CollectKeepingParents` is the DUPLICATE's entry point, and the one thing it changes is what a
    root's parent reference means.** A paste has to survive landing anywhere - another scope, a
    template, an imported clipboard whose ids belong to a level that is not open - so `Collect` drops
    the reference and the copy lands at the top level. A duplicate is the same object beside itself:
    dropping it tears the copy out of the hierarchy the author is looking at, and the copy then reads
    a different transform, layer and lifetime than the thing it was copied from. `Materialize` is
    what decides whether a kept id is honoured (`ResolveRootParent`): an ordinary id has to still
    resolve in the HOST scope, and anything else falls back to the `parentId` the caller asked
    for. **A RESERVED parent is checked against the DESTINATION rather than waved through**,
    mirroring `RuleParentObjectIdValid`: `Camera`/`LocalPlayer` are level-runtime objects an
    object inside a template cannot reach, and `PrefabRoot` means "the template I am inside",
    which is meaningless at level scope. **A PASTE now keeps `Camera`/`LocalPlayer` too**, where
    it drops every ordinary parent that did not come along: they are fixed addresses rather than
    ids a scope minted, so "does this still resolve where the copy is going" has one answer
    everywhere - and a copy of a camera-parented object landing at the top level reads a
    different transform and a different effective layer than the thing it was copied from.
    `PrefabRoot` is deliberately not kept by `Collect`, only honoured by `Materialize` inside a
    template. That is also why the layer hunt takes global layers - see
    `FindFreeLayerOffset` above.
    **`Materialize` also rewrites the name's id suffix** (`NameIdSuffix`), for every caller: a copy
    carries a new id, and keeping the old number leaves two objects claiming to be the same one. That
    reaches the split as well as the clipboard, which is the intended reading - a split's second half
    IS a new object.
    It is kept separate from `PrefabMaterializer` because that service owns a placement's own
    identity (`ObjectIds`/`Modifications`/resync/cycle checks) and an authored selection has none -
    but the two share the Copy → mint → remap → shift shape, so read `MaterializePlacement`/
    `RemapParents` alongside it if either changes. Free of `LevelState` and every Unity type on
    purpose (`Tests/ObjectSubtreeUtilsTests`); writing the result into `LevelState` and
    re-materializing any copied placement are `GameEditor`'s `OpLevelPasteObjects`' job. Its
    `Collect` takes an `includeMaterialized` flag for the one caller that disagrees with a paste -
    see `PrefabPackUtils` below.
  - **`PrefabPackUtils`** is the inverse of `BH.SDK.Utils.PrefabFlattenUtils`: `Collect` + `Pack`
    turn a selection into the `Prefab` template a placement will materialize back. Every rule in it
    is the mirror of one in `PrefabMaterializer` - spans are made local to the template's own
    timeline and the offset is reported back (the materializer adds it again), roots parent to
    `ObjectId.PrefabRoot` (`RemapParents` resolves that to the placement), EVERY span moves (a span
    is absolute - only a keyframe's `Frame` is local), and authored layers stay as they are because
    the placement is created on the layer `Pack` reports back. **A template owns its ROOT**
    (`Prefab.Root`), so `Pack` fills that too: a selection whose single root is a plain `RectObject`
    makes that node the root - its name and its seven positional tracks move onto `Prefab.Root`, its
    layer and its span onto the placement, and its children parent to `ObjectId.PrefabRoot`. Anything
    else gets a fresh root beside it, and an ordinary root's ANCHORS are cleared while a promoted
    node's children keep theirs (the promotion changes which object a child hangs off from the node
    to itself, i.e. not at all). `Docs/Issues/PREFAB_ROOT_HISTORY.md` is the record. **It keeps a placement's materialized copies where a copy drops
    them** - a template stores its nested placements already materialized - and remaps their
    `ObjectIds` values while leaving the keys, which name the nested template's own inner ids, alone.
    Free of `Level`/`LevelState`/Unity like its neighbour (`Tests/PrefabPackUtilsTests`); writing the
    template into `Level.Resources` and creating the placement are `GameEditor`'s
    `OpLevelObjectPrefabPack`' job.
  - **`HierarchyMath` is a FORWARDING FACADE now** - every member calls
    `BH.SDK.Utils.ObjectDepthUtils`, which is where the math and its reasoning live. It moved
    because the load-time prefab expansion has to refuse the same chains the editor refuses, it is
    SDK code, and the SDK cannot reference `Core`; this stays as the name the edit-time callers read
    and as the place the IL2CPP options belong (the SDK assembly is `noEngineReferences` and cannot
    express them). **Nothing here may grow a body of its own** - a new rule goes into the SDK class.
    It remains `LayerMath`'s depth counterpart and the single owner of the parent-depth
    budget: `GetDepth` (chain length **including the object itself** - so an object parented under X
    has exactly `GetDepth(X)` ancestors), `GetSubtreeHeight`, `GetTemplateDepth`, and the two
    `WouldExceedDepth` overloads used by `GameEditor`'s `OpLevelObjectParent` (reparent),
    `PrefabMaterializer` (materialize/resync) and `PrefabVirtualizationUtils` (expand at load). The
    cap is `LevelRules.MaxObjectDepth` = 15, one below
    the player's `LevelPlayerSettings.MaxChildInherit` (16, the `stackalloc` in
    `BuildInstancesParentingJob`) - the spare level is what the editor's own selection/gizmo overlays
    occupy, and `GamePlayer.Tests/ParentDepthBudgetTests` pins the two constants together. Every walk
    is bounded, since author data can be cyclic.
