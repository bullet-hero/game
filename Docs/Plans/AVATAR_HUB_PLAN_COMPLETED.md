# Avatar Hub: a scene for choosing and editing the avatar skin

Step 0 of execution copies this file to `Docs/Plans/AVATAR_HUB_PLAN.md`. On completion that file is renamed to
`_COMPLETED` (git mv) with an execution record.

## Context

The skin feature (`Docs/Plans/AVATAR_SKINS_PLAN_COMPLETED.md`) shipped a menu window `AvatarKitView`. It has a
small UI preview, three tabs and roughly 300 generated presets. The author tested it and asked for these changes:

1. Show the preview on the scene. The menu goes away and the live avatar takes its place, framed large, but
   smaller than the current UI preview.
   - 1.1 A bottom-left toggle: a bot drives the avatar, or the player does.
2. The split into shapes / colours / parts is not obvious. Drop the tabs (one panel, no pages) and move
   "My skins" into a modal.
3. Many shapes do not suit eyes.
4. Own meshes were meant for basic shapes: circle, triangle, polygons, with eyes. These come first.
5. 300 candidate JSON files (600 with metas) are too many. Delete them. Make 30-40 crafted presets instead.
6. A real skin editor, in its own scope (a new screen).

The author answered four questions:
- **Basic shapes.** A silhouette sliced over the grid. Interior cells are squares, edge cells are the skin's
  own meshes (the slices). Damage still dims cell by cell.
- **Assembly.** A new `Services.AvatarHub`. The author lets me create the asmdef and the AssemblyBuilder asset.
- **Bot.** Wanders and dashes in an empty arena. A slider shows damage.
- **Editor.** Grid, parts, colours, and a vertex editor for own meshes. Move the existing vertex editor
  (`ShapeMeshCanvas`) into `Services.Shared` where possible.

**Permissions.** Approving this plan grants the following for its execution:
- creating `Services.AvatarHub.asmdef` and its AssemblyBuilder asset;
- creating the scope prefab and root UXML;
- editing `ScopeManagerSettings.asset` through the Editor;
- the `Tools/Avatar Kit/Pack Presets` menu item;
- Play mode via MCP;
- deleting the candidate folder.

Never commit. Generation 3 is unreleased (`values.yaml` `version.mg: 2`), so skin limits change in place.

## Design

### Silhouette presets (SDK)

- New `Assets/Plugins/BH.SDK/Services/Skins/AvatarSkinSilhouettes.cs`. `Build(outline, columns, rows)` takes a
  convex outline polygon in body space [-0.5, 0.5]², clips it against every cell (Sutherland-Hodgman: subject
  convex, clip square convex) and returns an `AvatarSkin`. Per cell:
  - a cell fully inside gets a catalogue `Square`;
  - a cell under `MinCoverage` (about 0.15 of the cell) is left out of the mask;
  - any other cell gets a mesh: the clipped polygon in cell space, fan-triangulated (it is convex).
- **Dedupe.** Meshes are deduplicated by geometry, rounded. The right half reuses the left half's mesh with
  `Mirror`, so a symmetric outline costs half the meshes.
- **Colours.** Two bands: edge cells take colour 1, interior cells colour 0.
- **Outlines.** Circle, triangle, diamond, pentagon, hexagon, octagon, a dome (half circle on a box), a rounded
  square, a shield. Each comes in 6x6 and 8x8 where that reads differently.
- **Eyes.** Silhouettes carry `Elements = All`.
- **Limits.** `AvatarSkinRules.MaxMeshes` 8 → 32. `MaxParts` 32 → 64 (= `MaxCellCount`, its natural bound; a
  triangle needs about 16 meshes x 2 mirrors). Update `values.yaml` `skin.meshes-max` / `skin.parts-max`.

### Curated presets instead of candidates

- New `Assets/Plugins/BH.SDK/Services/Skins/AvatarSkinPresets.cs`. One recipe table builds the pack:
  - Classic;
  - then the silhouettes (eyes on, about 14);
  - then about 20 patterned skins from `AvatarSkinGenerator`, picked by (style, seed) from a contact sheet I
    render from the current candidates before deleting them. These carry `Elements = All & ~Eyes`.
  - Total 30-40. Ids from `PresetId(index)` (builtin range), names in the recipe.
- `AvatarKitMenu`:
  - "Generate Candidates" is removed;
  - "Pack Presets" builds `AvatarSkinPresets.Build()` straight into `StreamingAssets/AvatarKit/presets.blob`.
- Delete `Assets/Art/AvatarKit/` (the candidates, the folder, their metas).
- Preset picking copies the grid, cells, parts and meshes, plus the preset's `Eyes` bit. Colours stay the
  player's. The player can turn eyes back on.

### Vertex editor moves to Services.Shared

- `git mv` (metas move with them, GUIDs kept) to `Assets/Code/Services/Shared/ShapeMesh/`:
  - `GameEditor/Models/ShapeMeshGraph.cs`;
  - `ViewsUnmanaged/Resources/ShapeMeshCanvas.cs`;
  - `ShapePreviewCanvas.cs`.
  - Namespace `BH.Services.Shared.ShapeMesh`.
- `EditorSettings.ShapeEditorGroup` becomes a standalone `[Serializable] ShapeMeshStyle` in Shared, with the
  same field names. `EditorSettings` keeps `[SerializeField] ShapeMeshStyle _shapeEditor`, so the asset
  data survives. The canvases take `ShapeMeshStyle` instead of `EditorSettings`.
- `ShapeMeshGraphTests` moves to `Services.Shared/Tests`. Update the usings in `ShapeEditorView`,
  `InspectorShapeView`, `CurveEditCanvas`, `EasePreviewCanvas` and the other users (grep).

### Skin editing logic (Services.Shared, tested)

New `Assets/Code/Services/Shared/Avatars/AvatarSkinEditing.cs`: pure operations on an `AvatarSkin` that keep
`Mask`/`Cells` aligned (cells are in rank order).
- `Paint(col, row, part)` and `Erase(col, row)`.
- `Resize(columns, rows)`, which keeps the cells that still fit.
- `AddPart`, `RemovePart` (remaps cells), `AddColor`, `RemoveColor` (remaps parts).
- `AddMesh(vertices, indices)` → ShapeId, `ReplaceMesh`, `RemoveUnusedMeshes`.
- `Validate`, which wraps `AvatarSkinValidation` into a first error key for the UI.

The editor saves only valid skins. An invalid state shows its error and keeps the last valid save.

### The Avatar Hub screen (new assembly `Services.AvatarHub`, scope key `AvatarHub`)

- **Assembly.** `Assets/Code/Services/AvatarHub/Services.AvatarHub.asmdef`, rootNamespace `BH`, references as
  `Services.Sandbox`. AssemblyBuilder asset `Assets/Code/Architecture/Services/Services.AvatarHub.asset`, shaped
  like `Services.Sandbox.asset` (parent `Services.Root`). Follow the `add-test-assembly` skill's checklist where
  it applies, and `COMPOSITION.md` 270-274.
- **Scope.** `AvatarHubScope : RootChildLifetimeScope`, modelled on `SandboxScope`. Prefab
  `Assets/Settings/AvatarHub/AvatarHubScope.prefab`, root `Assets/UI Toolkit/UXML/AvatarHubRoot.uxml`, keeping
  `control-surface safe-area-bleed`. Key `AvatarHub` in `ScopeManagerSettings.asset`, set via the Editor.
- **Arena.** `AvatarHubArenaService`: `SandboxArenaService` trimmed to the empty level: `BuildEmptyLevel`,
  claim meta, `InitLevel`, `Dispose`. No hazards.
- **Avatar.** `AvatarHubAvatarService : BaseAvatarService`, modelled on `SandboxAvatarService`.
  - `BotPlays` (default on). With the bot on, a local `AvatarHubWanderDriver` steers a smooth deterministic
    wander, and dashes every couple of seconds inside the free area. With it off, the player's input.
  - `BaseAvatarService.GetInput` is not virtual. Add a protected virtual hook (`TryGetScriptedInput`) beside
    the bot branch rather than copying the drive.
  - Immortal. The damage slider sets the shown wholeness the way the old preview did (`SetLives` mapping).
  - Clamp to the free area, not the whole camera.
- **Camera.** `AvatarHubCameraService`: a closer zoom constant (tuned in Play mode, about 40% of
  `ValueRules.DefaultZoom`), written to both the level camera and the Unity camera. Offset so the avatar area
  is centred in the space the panel leaves (`CameraMath.CalculateViewportCenterPosition`).
- **Views** (UXML under `Assets/UI Toolkit/UXML/AvatarHub/`, USS with the `avatar-hub-*` prefix):
  - **`AvatarHubView`.**
    - Top bar: Back (`Load("Menu")` + cancel binding), the skin name (editable for own skins), "My skins".
    - Bottom left: the bot toggle.
    - A right side panel, one scroll, no tabs, with section headers in order: Shapes (preset cards, silhouettes
      first), Colours (targets + palette), Body parts (the 7 element toggles), Editor, Damage slider.
    - On a portrait phone the panel docks to the bottom half (the `PanelSwipeHandle` pattern from `SandboxView`).
    - Debounced save through `AvatarSkinService.SaveActive`, as in `AvatarKitView` today.
  - **Editor section.**
    - Grid size steppers (3-8), body size slider.
    - `AvatarSkinGridElement`: draws the skin like the preview, plus cell lines. Tap paints the selected part,
      the erase tool clears.
    - Part chips with + / -. The selected part's shape picker: a curated catalogue list (Square, Circle,
      Triangle, RightTriangle, Pentagon, Hexagon, Octagon, `Circle_T4`, `Square_T4`), the skin's own meshes,
      and "+ mesh". Then colour index, rotation 0/90/180/270, mirror, scale.
    - Colour list 1-8 with + / -.
  - **`AvatarMeshEditorView`.** A modal around the moved `ShapeMeshCanvas`: Points/Edges/Delete modes, OK and
    Cancel. OK writes the mesh via `AvatarSkinEditing.AddMesh` / `ReplaceMesh`. The graph ↔ vertices/indices
    conversion is reused from `ShapeEditorView`'s save path.
  - **`AvatarSkinsModalView`.** "My skins" from today's page (rows, wear, export, delete, import, duplicate,
    open folder) in the `LevelAuthorsView` modal pattern (`ManagedMode.View`, backdrop close, cancel).
  - **`AvatarSkinPreviewElement`** moves from Menu to AvatarHub (cards and rows).
- **Menu and other users.**
  - Delete `AvatarKitView`, its `MenuScope` registration, its template in `MenuRoot.uxml`,
    `AvatarKitScreen.uxml` and its USS.
  - `StartMenuView.OpenAvatar` → `_scopeManager.Load("AvatarHub")`.
  - Add `AvatarHub` to `QuickSetupView`'s allowed screens and to `DiscordPresenceComposer` (shown as the menu).
  - `StatisticsService` already counts it as menu time.

### Strings, docs

- **Strings.**
  - New keys `menu_avatar_*` for the sections, bot toggle, editor labels, tools, mesh editor and modal, in all
    10 yamls. Then `Import Strings` (the localization-sync skill).
  - Unused tab keys are removed from the YAML. `Remove Keys Missing From YAML` only after asking.
- **Docs.**
  - `Docs/Architecture/AVATAR_RENDERING.md` "Skins": the screen, silhouettes, presets from a recipe table,
    eyes default.
  - `Docs/Architecture/COMPOSITION.md`: five screens.
  - New `Assets/Code/Services/AvatarHub/CLAUDE.md`, plus a row in the root `CLAUDE.md` layer map.
  - SDK `FILE_LAYOUT.md`.
  - Public `16_skins.md` in en, then ru/de/es/fr/pt/ja/ko/zh/zh-Hant (zh-Hant via
    `Helpers/Localization/zh_hant.py`).
  - `values.yaml` limits.

## Order (each step compiles and verifies before the next)

1. SDK limits, `AvatarSkinSilhouettes`, and tests:
   - every silhouette validates;
   - is mirror-symmetric;
   - has no hole;
   - stays within the mesh and part limits;
   - the coverage of the slices sums to the outline's area within a tolerance.
2. A contact sheet of candidates (Python render in the scratchpad). Pick the seeds, write `AvatarSkinPresets`,
   update `AvatarKitMenu`, Pack, delete `Assets/Art/AvatarKit`. Update `AvatarSkinPackTests`: count = recipes,
   classic first, silhouettes before patterned.
3. Move the vertex editor to Shared and introduce `ShapeMeshStyle`. Check that the `EditorSettings.asset` values
   are unchanged (diff the YAML).
4. `AvatarSkinEditing` and its tests.
5. The `Services.AvatarHub` assembly, scope, prefab, key, arena, avatar, wander, camera. A Play mode check: the
   avatar wanders and the toggle hands control over.
6. Views: hub panel, editor section, mesh editor modal, skins modal. Remove the menu window.
7. Strings, docs.
8. Verification.

## Verification

- Compile errors: 0 (Bee log if `total: 0`).
- Tests, Pinpoint assemblies: SDK, Shared, Root, Menu, GameEditor, minus 5_extreme. Also the SDK headless
  `dotnet test`.
- Play mode via MCP (back up the author's `skins/` first, restore it byte for byte afterwards):
  - Menu → Avatar opens the hub. The menu is gone and the avatar wanders and dashes.
  - The bot toggle off: the keyboard steers it.
  - Pick a silhouette: a smooth circle with eyes. Pick a patterned preset: eyes off.
  - Colours, element toggles and the damage slider show on the live avatar.
  - Editor: paint and erase cells, add a part, change its shape and rotation, open the mesh editor and save a
    mesh. The skin saves and reloads.
  - "My skins" opens as a modal. Wear and duplicate work.
  - Back returns to the menu, and the menu arena wears the new skin.
- The level editor's shape editor still opens and edits a mesh (the vertex editor move).
- Manual steps for the author at the end: the same path on PC and on an Android build (blob read, portrait panel).

## Execution record (2026-10-15)

Executed in one session, with the author watching the Editor and reviewing in Play mode midway.

**As planned, with these facts:**
- `AvatarSkinSilhouettes.MinCoverage` is 0.04, not 0.15: at 0.15 an odd grid lost the tips of a diamond
  or a drop and the outline read as stepped. Slices are few - a circle on 8x8 takes 4 meshes.
- The pack is Classic + 12 silhouettes + 24 seeds picked from contact sheets of the 303 old candidates:
  37 presets, `presets.blob` 28,807 B (the 304-preset pack was 126,348 B). `Assets/Art/AvatarKit/` is gone.
- `AvatarSkinRules.MaxParts` is `MaxCellCount`, `MaxMeshes` 32. `FixedList1024Bytes` does not exist, so
  `AvatarCellLook` packs its turn and scale into `half`s: 64 looks fit `AvatarData`'s 512-byte list.
- `AvatarSkinMask.CountConnected` moved out of `AvatarSkinValidation`, so the editor can name the
  "two pieces" error in the player's language. `BaseAvatarService.TryGetScriptedInput` is the hook the
  hub's walk uses; `LaunchSource.AvatarHub` marks its level.
- The vertex editor moved with its metas; `EditorSettings.asset` reads back the same `_shapeEditor` values.

**Changed after the author's review in Play mode:**
- The panel got a jump bar (shapes, colours, body parts, editor): the editor sat below 37 cards.
- The walk is waypoints, not a moving cursor (`AvatarWander`): a cursor slower than the avatar is caught
  and left again every frame, which restarts the stop squish - the avatar jittered.
- A worn skin is drawn baked (`AvatarSkinBaking`): `RectTransform2D.Apply` multiplies a child's scale by
  its parent's axis by axis, so turned slices under the dash squash stretched along the wrong axis.
- Cells are square (`ShatterGridMath.ExactCellSize` is `1/max(columns, rows)`): a 5x6 grid looked like an
  8x8 one with stretched cells.
- The panel takes half the screen, `AvatarHubCameraService.ZoomScale` is 0.3 (the avatar 1.5x larger).
- The Classic card wears the built-in whole: it is the game's mascot and the default of every player.
- The editor's grid resolves `Unchecked`: a half-made skin resolved to the classic state and was drawn
  with the wrong parts' geometry.
- Telling avatars apart in multiplayer is designed, not built: `Docs/Plans/MULTIPLAYER_PLAN.md`, section 2.

**Console errors seen during the review** ("PlayerLoop internal function has been called recursively")
come from unity-mcp's `ScreenshotUtility.CaptureCompositedAfterFrame`: none appear in Play mode without a
capture. The same capture path returns frames flipped vertically at times.

**Not done:** the three dead keys `menu_avatar_target-slot-1..3` stay in the table and the YAML.
`Remove Keys Missing From YAML` was refused by the session's permission classifier, so they were put back
in the YAML to keep `StringsYamlParityTests` green; deleting them is that menu item after removing the
lines.

**Verification:** compile errors 0; SDK headless `dotnet test` 2197/2197; Pinpoint assemblies (SDK, Shared,
Root, Menu, GameEditor, without `5_extreme`) 4941/4941; Broad (every EditMode assembly, without `5_extreme`)
8835/8835. Play mode: the hub opens from the menu, the avatar walks and hands over to the player,
silhouettes draw smooth with eyes, edits save and an invalid one is held with its reason, the mesh editor
and "My skins" open, Classic is worn whole. The author's `skins/` folder was backed up before and restored
byte for byte after.

## Second review (2026-10-15)

The author's second pass in Play mode, and what each point became:
- **Multiplayer differentiation** - the local half of `MULTIPLAYER_PLAN.md` section 2: `AvatarIdentity`
  (pure, tested), `InframeAvatarService.SetIdentity`, `AvatarData.SetIdentity`. No room exists to feed it.
- **The body faced right.** The heading is 0 facing right (the eyes and hands read it that way), so a
  triangle walking up pointed left. The body now turns by `avatarAngle - AvatarData.BodyFacing` and an
  avatar spawns at `BodyFacing`; `AvatarSettings.asset`'s `_defaultRunData.avatarAngle` follows.
- **Hands never showed.** `AvatarSettings.asset`'s `showMask` was 503, the Hands bit off for every
  avatar; it is 511 now, and the skin decides: `AvatarSkinElements.Classic` (everything but the hands) is
  the default of a fresh skin and of the classic one.
- **Notches on the silhouettes** were cells dropped under `MinCoverage` 0.04 where the outline barely
  crossed a cell corner; it is 0.002, every outline still validates.
- **New skins start random** (`AvatarSkinRandom`), from "Create skin" and from a Random button; Classic
  stays the default. Created skins are numbered.
- **Turning the whole skin** (`AvatarSkinEditing.Rotate`) and a downward triangle preset (38 presets,
  `presets.blob` 32,013 B).
- **The damage slider** moved beside the bot switch, over the arena.
- **"My skins"**: a press on a row wears it, a broken file has Delete (`AvatarSkinService.DeleteFile`, by
  path, never the worn file or one outside `skins/`).
- **Icons draw the eyes and hands** (`AvatarPreviewFace`), shrunk to fit them.
- **Steering outside the free space** is blocked: only the `arena` element carries `control-surface`.

**A test overwrote one of the author's files.** Between the two reviews the author made a skin of their
own (`skins/6ed896d0-...json`, classic colours, every part on); a scripted preset pick in Play mode replaced
its geometry before a fresh backup was taken. Its colours, name and parts survived; the grid did not.
Back up `skins/` immediately before every Play mode run, not once per session.

**Verification (second review):** compile errors 0; Pinpoint assemblies 4946/4946; Broad 8842/8842. Play
mode: the triangle points where it walks, hands show when on, icons draw eyes and hands, Create wears a
random new skin, a broken file has Delete. `skins/` restored from the backup taken before the last run.

**Third pass:** the squish stretched across the heading once the body turned by `BodyFacing` - it now
stretches along the body's own y. Random cleared the skin's id, so neither it nor any later edit saved -
it keeps the id now. Presets that look alike in one colour were dropped (circle and triangle 6x6, two
plain squares, two near-octagons), three distinct patterns added: 35 presets, and
`AvatarSkinPresetsTests.NoTwoPresets_ShareAForm_AndNoneIsTheClassicOne` keeps it so. Pinpoint assemblies
4949/4949.

**Fourth pass:** turning the whole skin bakes the quarter into the skin's own meshes (a mirrored part's
mesh turns the other way); a catalogue shape still takes it through its part's rotation. The Classic
card is a preset like the others again - its cube goes into the worn skin. The main menu keeps the modes
in its column and moves Sandbox, Avatar and Achievements into a row of icons under it, the label as a tooltip;
Settings is the last full button, under the row. Pinpoint assemblies 4950/4950.

**Random and new files:** Random overwrites the worn skin's file (measured: three presses over an own
skin, no new file). A new file is written only while the built-in Classic is worn - it is read-only, so
the first edit of any kind becomes "My skin" and every later one overwrites that. The old Classic card
re-wore the built-in on every press, which is what made each Random after it a new file.

**Random is off while the built-in Classic is worn** - it would write a new file; "Create skin" is the
way to a random new one. The menu's icon row is flush with the column (a gap class on every button but
the first, since USS has no `:last-child`); Avatar took the player icon, Sandbox a new `MenuSandbox.svg`
(an arena with the avatar and two shots).

**Closed 2026-10-15** - accepted by the author after the fourth review pass. What stays open lives in
`MULTIPLAYER_PLAN.md` section 2 (the network half of telling avatars apart).

