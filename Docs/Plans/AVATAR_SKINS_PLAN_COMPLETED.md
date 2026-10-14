# Avatar skins

## Goal

The avatar's body is a GRID whose every cell holds a geometric shape (any of the built-in catalogue,
or one the skin defines itself) or nothing. A skin is ONE JSON file that says the grid, which shape
and colour slot each cell takes, the body's drawn size and the colours. The player builds their skin
like a Geometry Dash icon - a geometry preset plus colours from a shipped palette - in an "Avatar"
screen, or writes the JSON by hand and imports it, on every platform. Skins live in `skins/` at the
save root and travel with a profile archive and the cloud save.

## Context

**What exists.** `AvatarSkinState` (`Assets/Code/Services/Shared/Avatars/AvatarSkinState.cs`) is a
flat set of colours. `AvatarSettings.FallbackSkin` is the only skin anyone uses:
`InframeAvatarService.CreateAvatar` applies it and `GameAvatarService` re-applies it every frame
under `#if DEBUG`. `AvatarData.SetSkin` caches the body/dash/shadow colours; `AvatarData.SetCells`
paints every body cell the same colour with `ShapeId.Square.Fill`. The grid is a fixed 5x5
(`ShatterGridMath.Side`), and `AvatarData.TakeIds` takes `ShatterGridMath.CellCount` inframe ids per
grid (body and shadow). `BH.SDK.Models.AvatarSkin` is an empty placeholder.

**Why the grid stays.** Health reads as "lit cells out of the whole body": a lost cell is a ghost,
never a hole (`Docs/Architecture/AVATAR_RENDERING.md`, "The body is a grid"). With empty cells the
rule becomes "lit out of the FILLED cells" - the ranks, the fade and `MinWholeness` run over the
filled cells only, so the reading survives any silhouette.

**Shapes.** 497 built-in shapes, generated (`BH.SDK.Services.Shapes.ShapeCatalogService`), each named
by `ShapeCatalogService.GetName` (`Square`, `Circle_T8`, `Hexagon_S4_T16_I`) and identified by a
`ShapeId` derived from its parameters (`ToShapeId`). Meshes are resolved per `ShapeId` by
`Core`'s `ShapeMeshRegistry`; a shape a skin defines itself is registered like a level's own shape
(`RegisterUserDefined`/`UnregisterUserDefined`) and mapped into a `LevelState` with
`ShapeInstancesGroup.AddShape`. An inframe object is repointed at another shape with
`ShapeInstancesGroup.SetInframeShape`. Background: `Docs/Architecture/SHAPE_GEOMETRY.md`. Skin
shapes are not level resources and do not count against `ResourceRules.MaxCompositeShapes`.

**The bump.** `skins/` joins the profile, so `ProfileCategory` gains a variant. That enum is
serialized in `ProfileManifest.Categories`, so `ProfileManifest` bumps by the full procedure
(`Docs/VERSION-BUMP.md`, "After release: the full procedure"). gv 1.2.0 (2026-10-03) shipped
`V2_SimplifyEntrance`, so this takes a NEW generation, `V3_AvatarSkins`. The skin files themselves
are new domains (no snapshot, no migrator) declared at that same constant. Nothing else changes
shape: the chosen skin lives in `skins/selection.json`, NOT in `UserSettings`. If any step needs a
member, key or enum variant on another existing model, stop and report.

**Only what is needed is interpreted.** At launch the game reads `selection.json` and the ONE skin
file it names. The `skins/` folder is scanned, the preset pack parsed and previews built only when
the Avatar screen opens. Only the active skin's own shapes are registered as meshes.

**Must not break.**

- The default look: `builtin/classic` (5x5, every cell `Square` in slot 1, today's colours) draws
  exactly as today. Pinned by tests (C4).
- The shatter behaviour at 5x5: `ShatterGridMathTests` stays green with only the new arguments added.
- Determinism: skins are cosmetic; no position, collider or random channel moves. The collider is
  never scaled by the skin's size.
- `GraphicsSettings.Avatar.Render` off: one square in slot-1 colour, as today.
- Old profile archives (generation 2) still import.

**The Unity Editor is the executor's.** For the work of this plan the author has granted full use of
the `unity-mcp` server, which replaces the per-action asks of `.claude/rules/mcp-usage.md`:
creating, editing and deleting assets, scripts, prefabs, scenes, `.uxml`/`.uss`; `execute_menu_item`
(including `Tools/Avatar Kit/*` and the localization sync); `execute_code`; entering and exiting Play
mode; `refresh_unity`; screenshots. Use it to do the steps AND to check them: run the menu items
yourself (D2), enter Play mode and look at the avatar on the menu, sandbox and game screens instead of
leaving those checks to the author. What stays outside the grant: anything this plan does not need;
creating an `.asmdef` (rule 5 - ask, and continue the rest); builds; `Remove Keys Missing From YAML`;
touching the author's unrelated uncommitted work (see "Files"); commits (rule 2). The rest of
`mcp-usage.md` still holds - check the connected instance first, wait for the domain reload before a
test run, never claim a result the tool did not return - and every mutation is listed in the report.

## Decisions

| Question | Decision |
|---|---|
| Grid | Columns and rows each in [`AvatarSkinRules.MinGridSide`, `AvatarSkinRules.MaxGridSide`] = [3, 8]; cells may be rectangles |
| Cell matrix | `cells`: list of strings, TOP row first, one character per cell. `.` = empty; `1`-`9` then `a`-`z` = part 1-35. Rows = list length, columns = string length |
| Parts | `parts`: list; a part = shape + colour slot + rotation + mirror + scale. Cells reference parts, so a 64-cell body needs only a few parts |
| Part shape | `shape`: a built-in catalogue NAME (`ShapeCatalogService.GetName`), or `custom`: an index into the skin's own `shapes`. Exactly one of the two |
| Custom shapes | `shapes`: up to `AvatarSkinRules.MaxCustomShapes` = 8 geometries, each validated by the existing `RuleShapeGeometry` (`ValueRules.MaxShapeTriangles`, points in [-`ValueRules.MaxShapePoint`, +`MaxShapePoint`]) |
| Filled cells | At least `AvatarSkinRules.MinFilledCells` = 5, and all filled cells one 4-connected group (a body is one piece) |
| Drawn size | `size`, a scalar on the body and shadow containers, in [`AvatarSkinRules.MinBodySize`, `AvatarSkinRules.MaxBodySize`] = [0.6, 1.25], default 1. The collider, rings, eyes and hands are not scaled |
| Colours | Three body slots (`slots`, part colour 1-3), plus `eyes`, `hands`, `shadow`, `move_effect`, `dash_effect`, `damage_effect`, `dash_body` (the fields `AvatarSkinState` already has). Body alpha clamped up to `AvatarSkinRules.MinBodyAlpha` = 0.5 at resolve time |
| GD-style building | The Avatar screen picks a GEOMETRY preset (cells, parts, shapes, size) and colours from the palette; it writes the active skin file. Picking slot colours re-derives hands/effects/dash body (`AvatarSkinDerivation`); a hand-written file keeps whatever it says |
| Presets | Generated by `AvatarSkinGenerator` (SDK, pure, seeded) into candidate files; the author deletes what they do not want; the rest is packed into one shipped file |
| Palette | `AvatarColorPalette` - C# literals, 12 hues x 4 lightness rungs + 8 greys; the author curates by editing the list |
| Ids | Active-skin choice is a file id (file name without `.json`) or `builtin/classic`. `/` cannot occur in a file name, so they never collide. `selection.json` is reserved |
| Active skin is a file | The first edit in the Avatar screen while on `builtin/classic` writes `skins/my-skin.json` (`-2`, `-3`... when taken) and selects it. "Skin is one JSON file" holds from then on |
| Broken / newer file | Listed greyed with the validation message / "needs a newer version of the game"; not selectable. Selected but broken or missing: `builtin/classic` is drawn, `selection.json` untouched |
| Mobile | Import/export through `FileSystemService` (SAF on Android), the same pickers the editor uses; `PickedLocationStores` opens what the picker returns |
| Cloud / profile | `ProfileCategory.Skins` = `skins/`; in `ProfileCategory.All` and `CloudPaths.SyncedCategories`; per file, newer side wins whole (like `resources/`) |
| Rings | Stay code (`AvatarRingStyle`): the hitbox ring IS the hitbox and a skin must not hide it; the per-player ping colour is multiplayer's |
| Where the player builds | A new "Avatar" button on the start menu opening an `AvatarKitView`; the menu arena's live avatar behind it is the full-size preview |
| Unlocks | None |

## The file

```json
{
  "name": "Hex knight",
  "size": 1.0,
  "cells": [
    ".1111.",
    "122221",
    "123321",
    "122221",
    ".1111."
  ],
  "parts": [
    { "shape": "Hexagon", "slot": 1 },
    { "shape": "Square", "slot": 2, "scale": 0.9 },
    { "custom": 0, "slot": 3, "rotation": 90, "mirror": true }
  ],
  "shapes": [ { "vertices": [...], "indices": [...] } ],
  "slots": [ "<colour>", "<colour>", "<colour>" ],
  "eyes": "<colour>"
}
```

Envelope, colour notation and key spelling are whatever `SerializeData` writes - the docs show an
exported file, never a hand-typed guess. Optional keys: see A8.

## Files

SDK (`Assets/Plugins/BH.SDK`, its own submodule; `.claude/rules/sdk-format.md`):

- modified `Models/AvatarSkin.cs`; created `Models/AvatarSkinPart.cs`, `Models/AvatarSkinShape.cs`,
  `Models/AvatarSkinSelection.cs`, `Models/AvatarSkinPack.cs`, `Models/AvatarSkinDefaults.cs`.
- created `Rules/AvatarSkinRules.cs` (beside `AvatarRules` - grep its folder).
- created `Validations/AvatarSkinValidation.cs`, `Utils/AvatarSkinIds.cs`,
  `Services/Skins/AvatarSkinShapes.cs` (name -> `ShapeId` lookup), `Services/Skins/AvatarSkinGenerator.cs`.
- modified `Models/Profile/ProfileCategory.cs`, `Models/Profile/ProfileManifest.cs` (attribute only),
  `Services/Profile/ProfileLayout.cs`, `Versions/ModelGenerations.cs`, `Versions/ModelDomains.cs`,
  `Models/Names.cs`, `Models/FileNames.cs`.
- created `Versions/V2/ProfileManifestV2.cs`, `Versions/V2/Migrations/ProfileManifestV2ToV3.cs`.
- created `Tests/AvatarSkinTests.cs`, `Tests/AvatarSkinGeneratorTests.cs`; modified the profile-layout
  and manifest tests that enumerate categories (grep `ProfileCategory.All` under `Tests/`).
- modified `Docs/FILE_LAYOUT.md`, `Docs/VERSIONING.md` (the generation list).

**`FileNames.cs`, `Names.cs`, `ModelDomains.cs` carry the author's uncommitted statistics work.** Only
add; never reorder, reformat or revert. `git -C Assets/Plugins/BH.SDK diff` before and after. The same
holds in the parent repo: the `Assets/Addressables/Strings/*.asset` tables, the Cloud services and the
Discord plugin already carry the author's changes - a localization import adds to the tables, nothing
here reverts, reimports from git or discards them. `git status` before and after.

Client:

- modified `Assets/Code/Services/Shared/Avatars/`: `ShatterGridMath.cs`, `AvatarData.cs`,
  `AvatarSkinState.cs`, `AvatarController.cs`, `AvatarSettings.cs`, `AvatarRingStyle.cs` (comment),
  `CLAUDE.md`; created `AvatarSkinResolver.cs`, `AvatarSkinDerivation.cs`, `AvatarColorPalette.cs`,
  `AvatarSkinBuiltins.cs`.
- created `Assets/Code/Services/Root/Services/AvatarSkinService.cs`; modified `RootScope.cs`,
  `RootEntryPoint.cs`, `Services/InframeAvatarService.cs`, `Assets/Code/Services/Game/Services/GameAvatarService.cs`,
  and the other three avatar services (grep `InframeAvatar.CreateAvatar()`).
- modified `Assets/Code/Core/Utils/PathUtils.cs` (`GetSkinsDirectoryInfo`).
- modified `Assets/Code/Services/Shared/Cloud/CloudPaths.cs`, `Assets/Code/Services/Root/Services/Cloud/CloudSyncEngine.cs`
  (+ its report type), `Assets/Code/Services/Root/Services/ProfileTransfer/ProfileTransferService.cs`,
  `Assets/Code/Services/Root/ViewsUnmanaged/ProfileTransferWindowView.cs`.
- created `Assets/Code/Services/Menu/Views/AvatarKitView.cs` (+ small element classes beside it:
  `AvatarSkinPreviewElement.cs`), its `.uxml`/`.uss` under `Assets/UI Toolkit/` next to the other
  menu screens; modified `StartMenuView.cs`, the start menu `.uxml`, `MenuScope.cs`.
- created `Assets/Code/Services/Editor/AvatarKitMenu.cs` (generate candidates, pack presets).
- created `Assets/Art/AvatarKit/Candidates/*.json` (generated), `Assets/StreamingAssets/AvatarKit/presets.json` (packed).
- tests: modified `Assets/Code/Services/Shared/Tests/ShatterGridMathTests.cs`, `CloudPathsTests.cs`;
  created `Assets/Code/Services/Shared/Tests/AvatarSkinResolverTests.cs`,
  `AvatarColorPaletteTests.cs`, `AvatarSkinPackTests.cs`, `Assets/Code/Services/Root/Tests/AvatarSkinServiceTests.cs`.
- strings: `DocsPublic/game/<lang>.yaml`, every language, through `localization-sync`.

Docs: `Docs/Architecture/AVATAR_RENDERING.md`, `Docs/Architecture/CLOUD_SAVES.md`, `Docs/TODO-TRIAGE.md`,
root `CLAUDE.md` (one map row), `DocsPublic/values.yaml`, `DocsPublic/<lang>/docs/1_game/` (new
`15_skins.md`, plus `14_profile-transfer.md`) in every language folder.

## Steps

### A. SDK: the format and the bump

**A1. Read first.** `Docs/NAMING.md`, `.claude/rules/sdk-format.md`, `Assets/Plugins/BH.SDK/CLAUDE.md`,
`Docs/MODEL_CONTRACT.md` and `Versions/README.md` (SDK), `Docs/VERSION-BUMP.md` "After release", and
`Models/CloudManifest.cs` as the shape of a new domain.

**A2. The generation.** `ModelGenerations.V3_AvatarSkins = 3` with an XML doc ("`ProfileManifest`
gains `ProfileCategory.Skins`; the avatar skin domains start here"), and `Current` moves onto it.

**A3. Constants.** `AvatarSkinRules`: `MinGridSide = 3`, `MaxGridSide = 8`,
`MaxCellCount = MaxGridSide * MaxGridSide`, `MinFilledCells = 5`, `MaxParts = 35`,
`MaxCustomShapes = 8`, `SlotCount = 3`, `MinBodySize = 0.6f`, `MaxBodySize = 1.25f`,
`MinBodyAlpha = 0.5f`, `MinPartScale = 0.2f`, `MaxPartScale = 1f`. One-line XML doc each.

**A4. Models.** Each `[RuleContainer] [GenerateModel] public sealed partial class ... : IModel<T>`;
the two root files also carry `[ModelGeneration(<domain>, ModelGenerations.V3_AvatarSkins)]`. Keys:
one instance per file, so full `snake_case` words; reuse an existing `Names` constant when the word
exists (`Names.Name`, `Names.Vertices`, `Names.Indices`). Constructors set the classic values (A5).

`AvatarSkin` (root, domain `ModelDomains.AvatarSkin`):

| Member | Type | Key | Rules |
|---|---|---|---|
| `Name` | `string` | `Names.Name` | `RuleNotNull`, `RuleStringMax(ValueRules.MaxEditorName)` |
| `Size` | `float` | `size` | clamp [`MinBodySize`, `MaxBodySize`] |
| `Cells` | `List<string>` | `cells` | `RuleNotNull` |
| `Parts` | `List<AvatarSkinPart>` | `parts` | `RuleNotNull`, max `MaxParts` |
| `Shapes` | `List<AvatarSkinShape>` | `shapes` | `RuleNotNull`, max `MaxCustomShapes` |
| `Slots` | `Color4Value[]` | `slots` | `RuleNotNull`, exactly `SlotCount` |
| `Eyes`, `Hands`, `Shadow`, `MoveEffect`, `DashEffect`, `DamageEffect`, `DashBody` | `Color4Value` | `eyes`, `hands`, `shadow`, `move_effect`, `dash_effect`, `damage_effect`, `dash_body` | - |

`AvatarSkinPart` (nested, NO `[ModelGeneration]` - check how other non-domain nested models such as
`CloudLevelEntry` are declared and copy it): `Shape` (`string`, key `shape`, `RuleOptional`),
`Custom` (`int`, key `custom`, default -1 = none), `Slot` (`int`, key `slot`, 1..`SlotCount`, default
1), `Rotation` (`float`, key `rotation`, degrees, default 0), `Mirror` (`bool`, key `mirror`), `Scale`
(`float`, key `scale`, clamp [`MinPartScale`, `MaxPartScale`], default 1).

`AvatarSkinShape` (nested): `Vertices` (`List<Vector2Value>`), `Indices` (`List<int>`), implements
`IShapeGeometry` and carries `[RuleShapeGeometry]` exactly as `CompositeShape` does.

`AvatarSkinSelection` (root, domain `ModelDomains.AvatarSkinSelection`): `Skin` (`string`, key
`skin`, default `AvatarSkinIds.Classic`).

`AvatarSkinPack` (root, domain `ModelDomains.AvatarSkinPack`): `Skins` (`List<AvatarSkin>`, key
`skins`). Used only for the shipped presets file.

Header comment on `AvatarSkin`, max two lines: a skin is one file; the format is
`DocsPublic/.../15_skins.md`.

**A5. `AvatarSkinDefaults`** (static, `Color4Value`s): the classic colours, copied from today's
`AvatarSkinState.Default` (`colorBackground` -> slot 1; slots 2 and 3 = slot 1; `colorEyes` ->
`Eyes`; ... `colorDashBody` -> `DashBody`). From now on THIS is the one owner of those numbers. Do not
change a value.

**A6. `AvatarSkinIds`**: `Classic = "builtin/classic"`, `IsBuiltin(id)`, `FromFileName(name)` (strips
`.json`; null for `selection.json` or another extension), `FileNameOf(id)`.

**A7. `AvatarSkinShapes`** (SDK, static): a lazily built `Dictionary<string, ShapeId>` from
`ShapeCatalogService.EnumerateCatalog()` -> `GetName` -> `ToShapeId`, ordinal case-sensitive;
`TryGet(name, out ShapeId)`; `AllNames`. Also `Geometry(name) -> CompositeShape` via
`ShapeCatalogService.Build`, cached (the UI previews draw it).

**A8. `AvatarSkinValidation.Validate(AvatarSkin) -> IReadOnlyList<string>`** (empty = valid; English,
short, names row/column/part - they are diagnostics for a JSON author and the UI shows them as-is,
not localized):

- rows count and every row length in [`MinGridSide`, `MaxGridSide`], all rows the same length;
- every character `.`, or a part code whose part exists;
- filled cells >= `MinFilledCells`, all one 4-connected group;
- each part: exactly one of `Shape`/`Custom`; a `Shape` that `AvatarSkinShapes.TryGet` knows; a
  `Custom` inside `Shapes`; `Slot` in 1..`SlotCount`;
- `Slots.Length == SlotCount`.

Rules the generated attributes already enforce are not repeated here.

**A9. Registration.** `ModelDomains.AvatarSkin`, `AvatarSkinSelection`, `AvatarSkinPack` (new
`// Avatar` group). `FileNames.SkinsDirectory = "skins"`, `FileNames.SkinSelectionFileName =
"selection.json"`, `FileNames.SkinPresetsFileName = "AvatarKit/presets.json"` (relative to
StreamingAssets). Register the new types wherever `CloudManifest` had to be registered (read how it
got into `VersionedTypeRegistry`).

**A10. The bump of `ProfileManifest`** - the procedure, in order:

1. `ProfileCategory.Skins = 1 << 7` (`<c>skins/</c> - avatar skins and the selection.`), added to `All`.
2. Freeze `Versions/V2/ProfileManifestV2.cs` with `[ModelGeneration(ModelDomains.ProfileManifest,
   ModelGenerations.V2_SimplifyEntrance)]`, per `Versions/README.md`. Its `Categories` stays typed as
   the live `ProfileCategory` (README: nested types stay current) - read that rule before writing.
3. `Versions/V2/Migrations/ProfileManifestV2ToV3.cs : ModelMigration<ProfileManifestV2, ProfileManifest>` -
   copies every member; `Categories` unchanged (a v2 archive never carries skins).
4. `ProfileManifest`'s attribute -> `V3_AvatarSkins`.
5. `ProfileLayout`: `Skins` -> `FileNames.SkinsDirectory` in the category -> folder mapping and its
   list; `CategoryOf("skins/x.json") == Skins`.
6. Re-bake / corpus re-save: NOT needed - `ProfileManifest` lives in no level. Say so in the report.

**A11. SDK tests** (three attributes each, `.claude/rules/tests.md`):

- `AvatarSkin` JSON round trip `Equals`; the classic constructor validates clean.
- Minimal JSON (`name`, `cells`, `parts` only, in the envelope `SerializeData` writes) reads back with
  every omitted member at its constructor value. **If the generated reader instead rejects or zeroes
  missing keys,** keep the test asserting what happens and record in E2 that every key is required. Do
  not special-case the reader.
- Validation: one passing skin per edge (3x3, 8x8, 3x8, holes allowed, custom shape); one failing case
  per bullet in A8, each producing exactly one message.
- `AvatarSkinShapes`: `TryGet("Square")` equals `ShapeId.Square.Fill`; every catalogue name resolves;
  an unknown name does not.
- `ProfileManifestV2ToV3`: a v2 envelope (build it as existing migration tests do) reads as a v3
  manifest with identical members; `ProfileLayout.CategoryOf` answers `Skins` for `skins/a.json`.
- A skin envelope above `V3_AvatarSkins` throws `NewerGenerationException`.

### B. The grid: shapes, holes, size

**B1. Capture before editing.** From the CURRENT `ShatterGridMath`, record `CellScore(i, 12345u)` for
i = 0, 12, 24 and `BuildRanks(12345u)`; hard-code them into a new 5x5 regression test (B3).

**B2. `ShatterGridMath`** takes the grid explicitly:

- `CellPosition(int index, int columns, int rows)` - index 0 bottom-left, `x = index % columns`,
  `y = index / columns`, `((x + 0.5) / columns - 0.5, (y + 0.5) / rows - 0.5)`.
- `CellSize(columns, rows)` / `ExactCellSize(columns, rows)` -> `float2` (`1.02 / n` and `1 / n` per
  axis); `CellSizeFor(alpha, columns, rows)`.
- `CellScore(index, seed, columns, rows)`: `cornerDistance = length(float2(0.5 - 0.5 / columns,
  0.5 - 0.5 / rows))` (equals today's at a square grid). `WoundInfluence`'s `* Side` becomes
  `* (columns + rows) * 0.5f`.
- `BuildRanks(uint seed, int columns, int rows, in FixedList128Bytes<byte> cellParts)`: `cellParts`
  is the skin's per-cell list (0 = empty, C1); ranks ONLY the filled cells, `0..filledCount-1`; an
  empty cell's rank is `byte.MaxValue`.
- `CellAlpha(int rank, float wholeness, int filledCount)`; `MinWholeness(int filledCount) => 1f / filledCount`.
- `Side`/`CellCount` are deleted; anything still needing "the classic grid" uses the builtins (C3).

**B3. `ShatterGridMathTests`**: existing tests pass `5, 5` and a full mask. Add: the B1 regression
values; at 3x3, 8x8, 6x3, 3x8 ranks are a permutation of `0..n-1` over filled cells; empty cells get
`byte.MaxValue`; every cell lies inside the body; `CellAlpha` all 1 at wholeness 1, all 0 at 0; a mask
with holes keeps the "last filled cell holds" rule.

**B4. `AvatarController`**: `MinWholeness` const -> `FilledCellCount` property (initial 25, the
classic grid) and `ShatterGridMath.MinWholeness(FilledCellCount)` where the const was read; fix the
comment beside it.

### C. The skin at runtime

**C1. `AvatarSkinState`** keeps its colour fields and `GetDashBody`; `colorBackground` = slot 1.
Adds: `byte columns, rows`; `float size`; `FixedList128Bytes<byte> cellParts` - per cell in GRID
order (index 0 bottom-left), 0 = empty, else part index + 1; `FixedList4096Bytes<AvatarSkinPartState>
parts` where `AvatarSkinPartState { ShapeId shape; byte slot; float rotation; bool mirror; float scale; }`
(a `ShapeId` is a 16-byte Guid, so 35 parts need the 4096 list); `FixedList64Bytes<float4> slots` (3). `Default` becomes a static PROPERTY returning
`AvatarSkinResolver.Resolve(AvatarSkinBuiltins.Classic, ...)`. Drop `[Serializable]` once C5 lands.
`AvatarData` is copied every frame (`InframeAvatarService.GetAvatar`), so **keep the cached part
table OUT of `AvatarData`**: `AvatarData` keeps only what `SetCells` reads per cell (C6).

**C2. `AvatarSkinResolver.Resolve(AvatarSkin skin, Func<int, ShapeId> customShapeIds) -> AvatarSkinState`**
(static, Services.Shared, pure): flips rows (JSON row r -> grid y = rows - 1 - r); maps built-in names
via `AvatarSkinShapes`; custom indices via the callback (the service supplies the ids it registered);
`Color4Value` -> `float4` with the project's existing conversion (grep, do not write one); clamps body
alphas to `MinBodyAlpha`, `size` and part scales to their ranges; an invalid skin resolves to
`Default`.

**C3. `AvatarSkinBuiltins`** (Services.Shared): `Classic` - 5x5, every cell part 1, part 1 =
`Square` slot 1, `AvatarSkinDefaults` colours, size 1.

**C4. `AvatarSkinDerivation.FromSlots(AvatarSkin skin, Color4Value s1, s2, s3, eyes)`** - writes the
slots and eyes, and DERIVES: `Hands` = s1 lerped 35% to white; `MoveEffect` = s1 at alpha 0.6;
`DashEffect` = s2 at alpha 0.6; `DashBody` = s1 lerped 40% to s2; `Shadow` and `DamageEffect` stay
`AvatarSkinDefaults` (the damage red is a signal, `AVATAR_HUD_HISTORY.md`). Gamma-space lerps (the
project's colour path is pass-through).

Tests (`AvatarSkinResolverTests`): `Resolve(Classic)` equals today's default colour for colour
(hard-code today's `AvatarSkinState.Default` values BEFORE C1 changes it), 5x5, 25 filled, every part
`ShapeId.Square.Fill`; the row flip; holes resolve to 0; alpha/size/scale clamps; invalid -> `Default`;
derivation values on two slot sets.

**C5. `AvatarSettings`**: remove `_fallbackSkin`/`FallbackSkin`. Do not hand-edit
`AvatarSettings.asset` (`.claude/rules/unity-assets.md`); its orphan key is dropped on the next save.

**C6. `AvatarData`.**

- `TakeIds`/`ReturnIds`/`Add`/`Remove`: `AvatarSkinRules.MaxCellCount` cells per grid. Today every
  screen creates exactly one avatar, so 128 cell objects per avatar instead of 50 fits
  `ResourceSettings.InframeCapacity`'s reserve. A screen creating more than one: stop and report.
- `SetSkin(in AvatarSkinState skin, ShapeMeshRegistry meshes, ref LevelState levelState)`:
  1. for every part's `ShapeId`, `levelState.ShapeInstances.AddShape(id, meshes)` (a no-op for an id
     already mapped; custom ids are registered by the service first);
  2. for each cell i < columns*rows that is filled: `SetInframeShape(BodyCellIds[i], part.shape)` and
     the same for `ShadowCellIds[i]`. The shapes now live in `LevelState`, so `AvatarData` keeps no
     `ShapeId`: it stores `cellParts` (`FixedList128Bytes<byte>`) and a per-part
     `FixedList512Bytes<AvatarCellLook>` where `AvatarCellLook { float rotation; float scale; byte slot;
     bool mirror; }` - what `SetCells` reads every frame, small because `AvatarData` is copied every
     frame;
  3. store `columns`, `rows`, `size`, the three slot colours, and invalidate the rank cache.
- `SetCells`: iterate `columns * rows`; empty cells and every id past the grid inactive. Ranks rebuild
  when the seed or the mask changed. A filled cell's colour = `lerp(slotColour, dashBody, dashTint)`,
  then the existing ghost/lit maths. Transform per cell: position `CellPosition`, rotation
  `part.rotation`, scale `CellSizeFor(...) * part.scale` with x negated when `mirror` (both shape
  materials are `_Cull Off`, `SHAPE_GEOMETRY.md`). The shadow grid uses the same mask, shapes and
  transforms with `_skinShadowColor`.
- `SetRun`: the body and shadow container scale becomes `size * (1 + squish, 1 - squish)`. Nothing on
  `ObjectId` changes - the collider radius is derived from `RunData.avatarScale`, not from these.
- Collapsed branch (`!shatterEffect`): cell 0 only, `Square`, full size, slot 1 - as today. It must
  `SetInframeShape(cell 0, ShapeId.Square.Fill)` since cell 0 may hold another shape now.

**C7. `AvatarSkinService`** (Services.Root, `RootScope` singleton, disposed with it). Read
`Assets/Code/Services/Root/CLAUDE.md` and `Assets/Code/Services/Shared/Progress/CLAUDE.md` first.

- `Current` (`AvatarSkinState`), `CurrentId`, `CurrentModel` (`AvatarSkin`),
  `IObservable<AvatarSkinState> Changed` (UniRx `Subject`).
- `UniTask LoadActive(ct)` - at launch: `selection.json` (missing -> `Classic`), then ONLY that file;
  validate; register its custom shapes; resolve. Anything wrong -> classic, logged via `BHLogger`.
- `UniTask<IReadOnlyList<AvatarSkinEntry>> ScanLibrary(ct)` - only when the Avatar screen asks: every
  `skins/*.json` except `selection.json`, parsed and validated, `NewerGenerationException` per file
  into `Error`. Entry: `Id`, `DisplayName` (`Name`, or the id when empty), `Model` (null if broken),
  `Error`.
- `UniTask<IReadOnlyList<AvatarSkin>> LoadPresets(ct)` - parses `StreamingAssets/AvatarKit/presets.json`
  (`BasePathType.StreamingAssets`, `FileLoaderService.Load<AvatarSkinPack>`) once and caches it.
- `UniTask Select(id, ct)`, `UniTask SaveActive(AvatarSkin model, ct)` (writes the active file; on
  `Classic` first creates `my-skin.json` and selects it), `UniTask<string> Duplicate(ct)`,
  `UniTask Delete(id, ct)` (through `DangerousActionView` in the UI; never the active one - switch to
  classic first), `UniTask<string> Import(string pickedLocation, ct)` (copies through
  `PickedLocationStores` into `skins/`, validating first; a name clash gets `-2`...),
  `UniTask Export(id, string pickedLocation, ct)`.
- Mesh lifecycle: on every change of the active skin, `RegistryManager.AddUserShape` its custom shapes
  as `CompositeShape`s with FRESH `ShapeId.NewId()`s (never ids from a file - two files may share
  geometry ids), and `RemoveUserShape` the previous skin's. Only the active skin's shapes are ever
  registered.
- Every write takes the busy slot (`BusyGateService.TryEnter`, `using` the handle - root `CLAUDE.md`,
  "Anything that WRITES"), writes with `SaveAtomic`, and respects `FileLoaderService.GameSavesSuppressed`
  (skip the write, keep the in-memory choice) like `settings.json`.
- `UniTask Reload(ct)` re-runs `LoadActive` - called after a cloud pull or profile import touching
  `skins/` (C9).
- `RootEntryPoint` awaits `LoadActive` where it loads `settings.json`, before any avatar exists.
- Takes its root directory through the constructor (default `PathUtils.GetSkinsDirectoryInfo()`) so
  tests run on a temp folder.

Tests (`AvatarSkinServiceTests`, temp folder, the way `CloudSyncServiceTests` isolate theirs): no
folder -> classic; selection of a valid file -> that skin; broken/missing selected -> classic and
`selection.json` not rewritten; `SaveActive` on classic creates `my-skin.json` and selects it; twice
from classic -> `my-skin-2.json`; import of a broken file is refused; `Changed` fires on `Select`;
switching skins unregisters the previous custom shapes (fake/spy `RegistryManager` seam if needed -
add the narrowest interface, do not touch `Core` more than that).

**C8. Applying it.**

- `InframeAvatarService` injects `AvatarSkinService` and `RegistryManager`; `CreateAvatar` applies
  `Current`; it subscribes to `Changed` and re-skins every live avatar (`GetAvatar` -> `SetSkin` ->
  `SetAvatar`, per its own struct-copy comment); disposes the subscription.
- Each of the four avatar services sets `AvatarController.FilledCellCount` from `Current` on create
  and on `Changed`.
- `GameAvatarService`'s `#if DEBUG` per-frame re-apply uses `Current` (with `FallbackSkin` it would
  undo the player's choice every frame in Debug builds - and it no longer compiles after C5).

**C9. Profile and cloud.**

- `CloudPaths.SyncedCategories |= ProfileCategory.Skins`. In `CloudSyncEngine`, a pulled name under
  `Skins` sets a new `SkinsChanged` flag on the sync report (mirror `LibraryChanged`), and
  `CloudSyncService` calls `AvatarSkinService.Reload` when it is set. Conflict rule: newer side wins
  whole, as for `resources/` - follow whatever code path `Library` takes and make `Skins` take it too.
- `ProfileTransferService`: treat `Skins` as a plain folder category. Read how `Library`/`Backups` are
  handled in export, import plan, apply and the summary, and mirror the generic branch; after an
  import that included `Skins`, call `AvatarSkinService.Reload`. `ProfileTransferWindowView`: a label
  key for `Skins` beside `LibraryKey`.
- Tests: `CloudPathsTests` - `skins/a.json` is synced, category `Skins`. Extend the existing cloud
  engine and profile transfer tests where they enumerate categories, one case each: a skin file pulled,
  a skin file carried by an archive.

### D. The presets, the palette, the Avatar screen

**D1. `AvatarSkinGenerator.Generate(uint seed) -> AvatarSkin`** (SDK, pure, deterministic). Identicon
style, so the result is symmetric and one piece:

1. Grid: square (70%) or not; side(s) uniform in [`MinGridSide`, `MaxGridSide`].
2. Mask: decide the left half (and the middle column when odd), mirror it to the right; with 30%
   probability also mirror top to bottom. Fill probability uniform in [0.55, 0.85]. Reject and redraw
   (next sub-seed, max 32 tries) unless: filled >= max(`MinFilledCells`, 40% of cells), one
   4-connected group, at least one filled cell in the first and last row and column.
3. Band per filled cell: Chebyshev distance to the nearest empty cell or the border - rim (1), inner
   (2), core (>= 3).
4. Style, one per skin, uniform from this table; each band becomes one part with the slot given:

| Style | Rim (slot 1) | Inner (slot 2) | Core (slot 3) |
|---|---|---|---|
| `blocks` | `Square` | `Square` | `Square` |
| `dots` | `Circle`, scale 0.85 | `Circle`, scale 0.85 | `Circle`, scale 0.85 |
| `hex` | `Hexagon` | `Hexagon` | `Circle` scale 0.7 |
| `gems` | `Square` rotated 45, scale 0.72 | same | same |
| `rings` | `Circle_T4` | `Circle` | `Circle` scale 0.6 |
| `frame` | `Square` | `Square_T4` | `Square` scale 0.6 |
| `smooth` | `Square`, except a rim cell whose two orthogonal outside-facing neighbours are both empty gets `RightTriangle` rotated so its right angle points inward | `Square` | `Square` |
| `tri` | `Triangle`, rotation 0 on even columns, 180 on odd | same | `Square` |

   Names must be verified against `AvatarSkinShapes.AllNames` (a test does it); if one does not exist,
   pick the nearest catalogue name and note it in the report. The `smooth` rotation: one part per
   needed orientation (four at most), derived from which pair of neighbours is empty.
5. Slots: `AvatarSkinDefaults` colours (presets carry geometry; the player picks colours). Size 1.
6. Name: `"<style> <seed>"`.

`AvatarSkinGeneratorTests`: 500 seeds - every result validates, is mirror-symmetric left/right, is
deterministic (same seed twice equal); every style name resolves; the 500 contain no two equal
`(Cells, Parts)` pairs after dedup (`GenerateMany(count, startSeed)` skips duplicates).

**D2. Editor tool `AvatarKitMenu`** (`Assets/Code/Services/Editor/`): `Tools/Avatar Kit/Generate
Candidates` writes 300 unique skins (`GenerateMany`) as one JSON each into
`Assets/Art/AvatarKit/Candidates/` (`<style>-<seed>.json`), skipping existing names so a re-run never
overwrites the author's edits; `Tools/Avatar Kit/Pack Presets` packs every candidate file, sorted by
name, plus `AvatarSkinBuiltins.Classic` first, into `Assets/StreamingAssets/AvatarKit/presets.json`.
Run both menu items yourself through MCP (granted, see Context), then check that
`presets.json` exists and `AvatarSkinPackTests` passes. **The author then deletes the candidates they do
not want and re-packs.**

`AvatarSkinPackTests` (Services.Shared.Tests): `presets.json` exists, parses, every entry validates,
the first is classic, and its count equals the candidate files + 1 - which fails when a candidate was
deleted without re-packing.

**D3. `AvatarColorPalette`** (Services.Shared): `IReadOnlyList<Color4Value> Colors` as literals -
12 hues every 30 degrees starting at red, each at 4 rungs (deep, strong, light, pale), then 8 greys
from white to black. Compute the values once with any OKLCH tool at OKLab lightness 0.45 / 0.60 /
0.75 / 0.88 and the largest in-gamut chroma capped at 0.18, and write them as hex literals with a
comment naming that recipe. The author curates by editing lines. `AvatarColorPaletteTests`: no
duplicates, all alpha 1, count = list length (no magic number in the test).

**D4. `AvatarKitView`** (Services.Menu, registered in `MenuScope`; opened by a new "Avatar" button on
`StartMenuView`). Read `.claude/rules/ui-toolkit.md` and `Docs/Architecture/UI_LAYOUT.md`; copy the
structure of an existing full-screen menu view (`LevelsView`).

- Three tabs: **Shapes** - a virtualized grid (`ListView` of rows or the project's existing grid
  pattern) of every preset; clicking one replaces the active skin's `Size`/`Cells`/`Parts`/`Shapes`
  and keeps its colours, then `SaveActive`. **Colors** - four target buttons (slot 1, 2, 3, eyes) and
  the `AvatarColorPalette` swatch grid; a swatch sets the target and runs `AvatarSkinDerivation`, then
  `SaveActive`. **My skins** - `ScanLibrary` cards (select, duplicate, delete), broken ones greyed with
  their message, plus Import / Export (`FileSystemService.CanPickFile` / `CanSaveFile`, extension
  `json`) and "Open folder" (only when `PathUtils.CanOpenFolder`).
- `AvatarSkinPreviewElement`: draws a skin with `generateVisualContent` - each filled cell's part
  geometry (built-in via `AvatarSkinShapes.Geometry`, custom from the model) transformed into its cell
  rect, filled with its slot colour. Built on first draw and cached per model; previews are created
  only for visible rows. A "Damage" slider in the screen header repaints the big preview through
  `ShatterGridMath.CellAlpha`/`GhostedCellColor` at a fixed seed.
- Saves are debounced by the view (one write after the last click, e.g. 400 ms, the way
  `DebounceSave` callers do it) and go through the service, which takes the busy slot.
- The live arena avatar behind the screen recolours via C8.

**D5. Strings** for the menu button, tab names, target buttons, the library actions, the slider, the
broken/newer captions and the profile category label. Read `Assets/Addressables/CLAUDE.md`, add to
every `DocsPublic/game/<lang>.yaml`, import with `localization-sync`. Presets have no localized names
(the screen shows shapes, not titles).

### E. Docs

**E1. `DocsPublic/values.yaml`**: `skin.grid-min`, `skin.grid-max`, `skin.parts-max`,
`skin.custom-shapes-max`, `skin.filled-min`, `skin.size-min`, `skin.size-max`. If `ValuesYamlTests`
maps keys to constants, add the mappings.

**E2. Public pages, every language folder under `DocsPublic/`:**

- new `1_game/15_skins.md`: the Avatar screen (shapes, colours, my skins); the file format key by key
  with one exported example; `.` and part codes; built-in shape names (point at where the editor's
  shape search lists them, do not paste 497 names); custom shapes and their limits; which keys are
  optional (per A11); import/export on phone and desktop, where `skins/` lives on desktop (reuse the
  wording `14_profile-transfer.md` uses for the save folder).
- `14_profile-transfer.md`: the Skins category; Steam Cloud carries `skins/`; an archive made by this
  version does not open in an older one (generation 3).
- Values by key, per `DocsPublic/CLAUDE.md`.

**E3. Internal docs.**

- `AVATAR_RENDERING.md`: the grid section - skin-sized grid, shapes per cell, holes, ranks over filled
  cells, ids taken for `MaxCellCount`, size scales containers not the collider; replace "A skin does
  not pick the body's shape ... rewritten after 1.0" with the current rule; the ring paragraph - rings
  stay code, and why. New section "Skins": the file, builtins vs files vs presets, selection, what is
  interpreted when, mesh lifecycle, why `ProfileManifest` took generation 3.
- `CLOUD_SAVES.md`, "What syncs": a `skins/` row.
- `Assets/Code/Services/Shared/Avatars/CLAUDE.md`: the 5x5 invariant and the "ring colours move to
  `AvatarSkinState`" line.
- Comments in `AvatarRingStyle.cs`, `AvatarData.cs`, `AvatarController.cs`, `ShatterGridMath.cs` that
  say "until the skin format exists" or "5x5": make them current (`.claude/rules/code-comments.md`).
- SDK `Docs/FILE_LAYOUT.md` (`skins/`), SDK `Docs/VERSIONING.md` (generation 3 and what moved).
- `Docs/TODO-TRIAGE.md`: remove "Avatar skins" and "Free in-game skins, maybe custom ones"; add "A
  full in-game skin editor (cell painting, custom-shape drawing)".
- Root `CLAUDE.md`, Subsystems table: "How does a skin work, and where does a player's skin file go?"
  -> `Docs/Architecture/AVATAR_RENDERING.md`, "Skins".

## Verification

Modes per `Docs/TESTING.md`. Refresh Unity and wait for the domain reload before each run; a total that
did not grow by the added tests means a stale assembly.

1. SDK headless: `dotnet test` on the SDK test project (as SDK `CLAUDE.md` describes) - `AvatarSkinTests`,
   `AvatarSkinGeneratorTests` and the migration tests green, nothing newly red.
2. The bump: `run_tests(mode: "EditMode", test_names: ["BH.SDK.Tests.ModelGenerationsTests",
   "BH.SDK.Tests.VersionedTypeRegistryTests", "BH.SDK.Tests.EnvelopeShapeTests"])`, then
   `run_tests(assembly_names: ["BH.SDK.Tests", "Core.Tests"], category_names: ["5_extreme"])` - the
   procedure asks for it on every format change.
3. Pinpoint: the new and modified test classes (use the namespaces the files declare).
4. Pinpoint assemblies: `BH.SDK.Tests`, `Services.Shared.Tests`, `Services.Root.Tests`, minus `5_extreme`.
5. Broad - `AvatarData` runs on every screen and in the bot runs.
6. `git -C Assets/Plugins/BH.SDK diff`: the author's earlier hunks intact.
7. `grep -rn "FallbackSkin\|ShatterGridMath.Side\|ShatterGridMath.CellCount" Assets/Code` - nothing.
8. No em or en dash in any touched file (rule 3).
9. Play mode through MCP (granted, see Context), with screenshots: the menu avatar is classic and looks
   as before; open the Avatar screen, pick a `hex` preset and two slot colours, the arena avatar
   follows and `skins/my-skin.json` + `skins/selection.json` exist on disk; exit and re-enter Play mode,
   the skin survives; the sandbox and the editor preview avatar wear it; `read_console` has no new
   errors. Exit Play mode before any `.cs` edit or test run. Whatever of the list below this already
   covered, say so in the report instead of handing it to the author.

**By hand, for the author** (what MCP cannot reach - feel, a device, a second machine):

- Fresh profile: menu avatar exactly as before; Avatar screen opens, Shapes tab lists the packed
  presets, classic first.
- Pick a `hex` preset: the arena avatar becomes hexagons immediately; `skins/my-skin.json` and
  `skins/selection.json` exist. Pick slot colours: body, hands, trails follow. Restart: unchanged.
- Play a level with lives, take hits: filled cells ghost in tear order, holes stay holes, the last cell
  holds, the hitbox ring shows; dash tints the body. A `size` 0.6 skin: smaller body, same collision
  (dodge the same bullet gap as with classic).
- Graphics > avatar render off: one square in slot 1.
- My skins: Export, edit the file (add a custom triangle shape, a `.` hole), Import: the edited skin
  shows and draws; break it (a `z` with 3 parts): greyed with the row/column message.
- Android: Import/Export through the system picker, then select the imported skin.
- Steam, two machines: change the skin on one, launch the other: the skin and selection arrive.
  Profile transfer: export with Skins, import on a clean profile: the skin returns.
- Editor preview avatar and sandbox wear the skin.
- Curate: delete candidates in `Assets/Art/AvatarKit/Candidates/`, run Pack Presets, `AvatarSkinPackTests` green.

## Out of scope

- A full in-game skin editor (painting cells, drawing custom shapes). The kit (presets + palette) and
  the JSON route cover building; the editor is a later plan.
- Per-player skins and ping colours (multiplayer), ring colours, level-forced skins, skin textures.
- Unlocks, purchases, achievements.
- Release texts and version numbers (`changelog`, `version-bump` skills). The model generation moves
  here (A2) because the format moves here; `gv`/`sv` are the release's.

## Execution record (2026-10-14)

Executed top to bottom. Factual corrections absorbed on the way, none of them changing what was built:

- **The public page is `1_game/16_skins.md`**, not `15_skins.md`: `15_achievements.md` already holds 15.
- **Validation also checks each custom shape's geometry** (`ShapeGeometryUtils.Analyze`): nothing runs the
  rule engine over a skin, so `RuleShapeGeometry` alone would never reject a broken triangle list.
- **`AvatarData` keeps no per-part `ShapeId` list**: 35 Guids do not fit a `FixedList512Bytes`. Shapes are set
  once in `SetSkin` (`SetInframeShape`); only cell 0's is kept, to leave the collapsed mode.
- **`AvatarController.FilledCellCount` is fed every frame** from `InframeAvatarService.FilledCellCount` by the
  four avatar services, beside `ShatterEffect`, instead of a `Changed` subscription in each.
- **Every Avatar-screen button listens to `ClickEvent`, never `Button.clicked`**: a pad's submit reaches a
  button only as a synthesised `ClickEvent` (`UINavigationService`).
- **Preset cards are drawn in the player's colours**: presets carry the default colours in every slot, so a
  style's rim/inner/core bands were invisible on a card.
- **A colour in a skin file is `[0,{"r":…}]`**: `Color4Value` is the polymorphic `IColor4`, written with its
  discriminator. The public page shows that form.
- **`ResourceMetaAiGeneratedTests` used `ModelGenerations.Current` as `LevelMeta`'s generation**; it now asks
  `VersionedTypeRegistry` for the domain's own, since `Current` moved to 3.
- **Skin files are written by `AvatarSkinService` itself** (atomic, busy slot, suppression honoured), so they
  raise no `DocumentWritten`; Steam Cloud carries them at the final push, as it does the library.
- **No re-bake or corpus re-save**: `ProfileManifest` lives in no level (A10 step 6).

Verified:

- SDK headless (`dotnet test`): 2189 passed, 0 failed.
- Unity, after a refresh: Pinpoint assemblies (`BH.SDK.Tests`, `Services.Shared.Tests`, `Services.Root.Tests`,
  `Services.Menu.Tests`, minus `5_extreme`) 3604/3604; `5_extreme` of `BH.SDK.Tests` + `Core.Tests` 16/16;
  Broad (all eleven EditMode project assemblies, minus `5_extreme`) 8199/8199.
- `Tools/Avatar Kit/Generate Candidates` wrote 300 candidates, `Pack Presets` packed 301 presets (classic first).
- Play mode, through MCP: the menu shows the Avatar button; the screen opens; preset cards and the big preview
  draw; picking a `hex` preset wrote `skins/my-skin.json` and `skins/selection.json` and re-dressed the arena
  avatar; slot colours recolour it; the damage slider tears the preview rim first; My skins lists classic and
  the file, worn one marked; a fresh Play mode wears `my-skin` (28 filled cells); the sandbox avatar wears it;
  `Graphics > avatar render` off draws one square. The test `skins/` folder was deleted afterwards.

Left to the author (nothing here could reach it): a level played with lives (cells ghosting in tear order, a
`size` 0.6 skin keeping the same collision), the editor's preview avatar, Android import/export through the
system picker, Steam Cloud between two machines, a profile export/import carrying `skins/`, and curating the
candidates (delete, then `Tools/Avatar Kit/Pack Presets`).

## Format revision (2026-10-14)

Asked by the author after execution, before any release carried generation 3, so the skin domains changed in
place (nothing on a player's disk has their shape). What moved, and why:

- **A skin is identified by an `AvatarSkinId` (Guid) inside it**, and its file is `<id>.json`. The game looks
  at that name first and scans `skins/` only on a miss, so a file under any name still loads and is saved back
  where it is. Built-in ids are version-0 guids; presets carry them too, so none can be a file.
- **No strings in the format.** The grid is `columns` x `rows` plus a 64-bit `mask` (bit `row * 8 + column`,
  row 0 at the bottom); `cells` holds one part index per filled cell, or nothing for "part 0 everywhere".
- **Colours and meshes are stored once.** A part names a `ShapeId` (catalogue or one of the skin's `meshes`,
  each with its own id) and an index into `colors` (1-`AvatarSkinRules.MaxColors`). Slots and the char codes
  are gone; `MaxParts` is 32.
- **Everything but the grid is optional**: `elements` (`AvatarSkinElements`) switches eyes, hands, shadow,
  the three effects and the dash tint; the Avatar screen has one toggle per flag.
- **A generator bug surfaced**: a generated reader read `ulong` through `Convert.ToUInt64`, which throws on the
  `BigInteger` a text reader hands over above `long.MaxValue`. `JsonPrimitives.ReadUInt64` now reads it, and
  the Roslyn assembly was rebuilt. No model had a `ulong` before, so nothing on disk is affected.
- Candidates regenerated with identical geometry and names (the `.meta` GUIDs kept); the pack re-packed.
- **Presets are never faces** (the author's call: a skin is an abstract body, eyes are a separate part). The
  generator refuses enclosed holes that read as eyes or a mouth (`AvatarSkinGenerator.LooksLikeAFace`); the
  145 candidates that did were deleted and Generate refilled their seeds.
- **The preset pack is a `.blob`** (`StreamingAssets/AvatarKit/presets.blob`, loaded through
  `FileLoaderService.LoadEnvelopeUri`): a build file packed from the JSON candidates, never a player's.
  Measured on the 304-preset pack: JSON 291 KB (16.8 KB gzip), blob 126 KB (10.9 KB gzip).
