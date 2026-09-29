# Colliders Only

## Goal

A player can turn on **Colliders Only** in Settings > Interface. While it is on, a level played in
the GAME screen draws every shape as its collider, filled with one flat colour from settings. Nothing
else visual is drawn: shapes without a collider, effects, texts, post-processing and the theme
background are all gone. The same colour setting also tints the level editor's collider overlays.

## Context

- **Why.** The mode is for practice: it strips all visual noise so only what can hit the player is
  on screen.
- **Decided with the author, 2026-09-30:**
  - **Game screen only.** Not the editor, not the sandbox, not the menu background.
  - **Only visual things change.** Audio, collision, camera (shake included), checkpoints, the HUD
    and statistics behave exactly as without the mode. A run in this mode counts like any other.
  - **Hidden:** shape visuals, shapes with no collider, effects (VFX), post-processing, level texts,
    and the theme background (replaced with black).
  - **Fills are TRANSPARENT by default.** A `Use Alpha` toggle (default on) decides:
    - **On:** the colour's alpha is used. Every level shape goes to the transparent pool and draws
      with the transparent material.
    - **Off:** alpha is forced to 1 and the alpha slider is locked. Every shape keeps its own
      opaque/transparent verdict and draws through the matching material.
  - **The colour is not an editor setting.** It lives in `InterfaceSettings` and is shared with the
    editor's collider overlays.
  - **Colour picker:** the existing `ColorWheelView` moves down so the settings screen can use it.
  - **Settings versioning:** the new members JOIN the unshipped generation `V2_SimplifyEntrance`.
    Testers are not players, and a beta does not close a generation (`Docs/VERSION-BUMP.md`, "A beta
    does not ship", written 2026-09-30). No new generation, no new snapshot. The precedent is
    `InterfaceSettings.LevelsLayout`, which joined V2 the same way: a V1 file reads back without the
    key, so the constructor default applies.

**How it works.** No overlay objects are created. The editor's overlay approach is capped at 256
fills (`EditorSettings.World.ColliderViewMaxObjects`) and cannot carry a whole game frame. Instead
the per-frame jobs substitute data directly, in `BuildInstancesJob`'s ShapeObject branch:

| Field | Normal | In this mode |
|---|---|---|
| `MeshIds` | the shape's mesh | the COLLIDER's mesh; 0 (= not drawn) when the collider is null or disabled |
| `MaterialIds` | per texture and verdict | the standard shape material for "no texture" - the one every untextured shape already draws with |
| `ShapeUVs` | the shape's UV | `defaults.uv` |
| `ShapeColorMatrices` | the shape's colour | the flat colour |

Nothing new is rendered and no new material, shader, system or entity exists: the same jobs, the
same `RenderInstancesSystem`, the same two shape materials. The mode is equivalent to a level whose
every shape had its collider as its shape, no texture and one flat colour. Mesh 0 is the engine's
existing "no mesh, skip this slot" convention (`BuildInstancesParentingJob` sets
`ShapeVisibles = MeshIds != 0`, `RenderShapeInstancesChunkJob.IsDrawable` checks `> 0`), which is the
honest answer for an object with no collider: it has nothing that can hit, so nothing is drawn.

This is exactly how the editor draws a collider (`ColliderOverlayService`: `SetInframeShape(id,
colliderId)`). It is correct because collider ids live in the same `ShapeId` space and resolve
through the same `ShapeId2MeshId` map. Collision is untouched: it reads `ColliderIds`, transforms and
`CompositeShapes`, never meshes.

**Inframe objects are ALWAYS exempt** (`ObjectId.IsInframe()`). These are the avatar (body cells with
null colliders, hitbox ring, eyes as inframe TEXTS, three inframe EFFECTS) and the cursor
(`InframeCursorService`). Without the exemption the avatar vanishes.

**The pool rule you must not break.** Read `Assets/Code/GamePlayer/CLAUDE.md`, "The opaque/transparent
split", and the header of `GamePlayer/Tests/ShapeMaterialSelectionTests.cs`.

- A shape in the OPAQUE pool drawing through the TRANSPARENT material has neither ZWrite nor depth
  sorting. The pool (`BuildIdsJob`) and the material (`BuildInstancesJob`) must therefore agree.
- That is why `Use Alpha` on moves every level shape into the transparent pool, rather than only
  changing its material.
- The transparent pool is sized from the level's own measured split. `LevelPlayer.EnsureCapacity`
  therefore grows the transparent request by the opaque one while the mode forces transparency.
  Otherwise the first frame overflows and `TryGrowForFrame` logs a mid-playback warning.

**The layer rules.**

- `LevelPlayer` is a ROOT singleton. A flag set from the Game scope must be restored when that scope
  disposes, or it leaks into the editor and the menu. `EditorPostProcessingService` is the shape to
  copy.
- `GameEditor` does not reference `Services.Shared`, and `Services.Shared`/`Services.Root` do not
  reference `GameEditor`. `Shared` is referenced by both, so that is where the wheel moves.

## Files

**Moved:**
- `Assets/Code/GameEditor/Composites/Values/ColorWheelView.cs` (+ `.meta`) ->
  `Assets/Code/Shared/UI/ColorWheelView.cs`, namespace `BH.Shared.UI`.

**Created:**
- `Assets/Code/GamePlayer/Utils/CollidersOnlyMath.cs`
- `Assets/Code/Services/Game/Services/GameCollidersOnlyService.cs`
- `Assets/Code/GamePlayer/Tests/CollidersOnlyMathTests.cs`

**Modified, SDK:**
- `Assets/Plugins/BH.SDK/Models/Names.cs`
- `Assets/Plugins/BH.SDK/Models/SettingGroups/InterfaceSettings.cs`
- `Assets/Plugins/BH.SDK/Versions/ModelGenerations.cs` (the V2 summary only)
- `Assets/Plugins/BH.SDK/Tests/InterfaceSettingsTests.cs`
- `Assets/Plugins/BH.SDK/Tests/UserSettingsMigrationTests.cs`

**Modified, game:**
- `Assets/Code/GameEditor/Composites/Values/Color3ValueView.cs`
- `Assets/Code/GameEditor/Composites/Values/Color4ValueView.cs`
- the four other constructors of the wheel: `ThemeEditorView.cs`, `BeatWindowView.cs`,
  `InspectorEventKeyMarkerView.cs`, and any file the compiler names after the move
- `Assets/Code/Services/GameEditor/Utils/ColliderOverlayMath.cs`
- `Assets/Code/Services/GameEditor/Services/ColliderOverlayService.cs`
- `Assets/Code/Services/GameEditor/Services/SelectionColliderOverlayService.cs`
- `Assets/Code/Services/GameEditor/Tests/ColliderOverlayMathTests.cs`
- `Assets/Plugins/BH.SDK/Models/SettingGroups/GameEditor/EditorSelectionSettings.cs` (comment only)
- `Assets/Code/GamePlayer/Jobs/BuildInstancesJob.cs`
- `Assets/Code/GamePlayer/Jobs/BuildIdsJob.cs`
- `Assets/Code/GamePlayer/Jobs/BuildInstancesParentingJob.cs`
- `Assets/Code/GamePlayer/Providers/TextsProvider.cs`
- `Assets/Code/GamePlayer/LevelFrameStateBuilder.cs`
- `Assets/Code/GamePlayer/LevelPlayer.cs`
- `Assets/Code/Services/Game/Services/GameCameraService.cs`
- `Assets/Code/Services/Game/GameScope.cs`
- `Assets/Code/Services/Shared/Utils/SettingsValues.cs`
- `Assets/UI Toolkit/UXML/Root/SettingsScreen.uxml`
- `DocsPublic/game/en.yaml`, `ru.yaml`, `zh.yaml` (+ the string table, via the `localization-sync`
  skill)

**Docs:**
- `DocsPublic/{en,ru,zh}/docs/1_game/4_settings.md`
- `DocsPublic/{en,ru,zh}/docs/2_editor/7_reference/14_editor-settings.md`
- `Assets/Code/GamePlayer/CLAUDE.md`
- `Assets/Code/Services/Game/CLAUDE.md`
- `Assets/Code/Shared/CLAUDE.md`
- `Assets/Code/GameEditor/Composites/CLAUDE.md`
- `Docs/Editor/VIEWPORT_OVERLAYS.md`

## Steps

### Part A - the settings model (SDK)

**A1. Keys.** In `Names.cs`, add three SINGLE-policy keys (`Docs/NAMING.md`: full words,
`snake_case`, since every `UserSettings` group is SINGLE). Build each from word fragments the way
`HitboxRingOpacity` is built (`Hitbox + _ + Ring + _ + Opacity`), adding any fragment that does not
exist yet with a `/// <summary> Word fragment, built into X. </summary>` line.

| Constant | Value |
|---|---|
| `CollidersOnly` | `"colliders_only"` |
| `ColliderColor` | `"collider_color"` |
| `ColliderUseAlpha` | `"collider_use_alpha"` |

**Trap:** the existing `Names.Color` is the MULTI abbreviation `"clr"`. Do NOT build `collider_color`
from it. If no constant with the value `"color"` exists, add
`public const string ColorWord = "color";`, with a summary saying it is the full word, because
`Color` is the MULTI abbreviation.

Check: `grep -n '"colliders_only"\|"collider_color"\|"collider_use_alpha"' Names.cs` finds each value
in a summary line.

**A2. Members.** In `InterfaceSettings.cs`:

- Add three members, declared LAST, after `LevelsLayout`, in this order:
  - `bool CollidersOnly`, with `[JsonProperty(Names.CollidersOnly)]`;
  - `Color4Value ColliderColor`, with `[JsonProperty(Names.ColliderColor)]`. `Color4Value` is
    `BH.SDK.Models.Values.Color4Value`;
  - `bool ColliderUseAlpha`, with `[JsonProperty(Names.ColliderUseAlpha)]`.
- Add a constant `public const float DefaultColliderAlpha = 0.6f;`.
- Add a factory `public static Color4Value DefaultColliderColor() => new(1f, 0.25f, 0.2f,
  DefaultColliderAlpha);`.
  - The RGB is the hue `ColliderOverlayMath.Hue` holds today; keep it identical.
  - It is a method, not a static field, because `Color4Value` is a mutable class.
- In BOTH constructors, set `CollidersOnly = false; ColliderColor = DefaultColliderColor();
  ColliderUseAlpha = true;`.

Write one `//` block above the three members, following Rule 3 (above the XML docs, one blank line
around it). It must say:

- They joined the unshipped generation V2_SimplifyEntrance, like `LevelsLayout`. A V1 file reads back
  without the keys, i.e. mode off, the default colour, alpha used.
- The hue used to be a hard-coded constant on purpose ("a colour field is a way for it to end up
  invisible"). It is a setting now at the author's request. The guard against an invisible fill is
  `CollidersOnlyMath.MinAlpha` plus the settings Reset, not the absence of the field.
- The alpha is read only while `ColliderUseAlpha` is on. Off, the fill is opaque and the stored alpha
  is kept untouched for when it is turned back on.

Check: the SDK compiles. The generator writes `Copy`/`Equals`/JSON for the new members itself;
nothing else in the file needs editing. If the generator refuses `Color4Value`, STOP and report.
Compare with how `ThemeData` holds `Color4Value` members before concluding that.

**A3. The generation's summary.** In `ModelGenerations.cs`, extend the `V2_SimplifyEntrance`
`<summary>` with one clause: `InterfaceSettings` gained the Colliders Only switch, its colour and its
alpha toggle before any release carrying the generation. Do not add a constant, and do not move
`Current`.

**A4. Tests.** Each test carries the three attributes (`.claude/rules/tests.md`); copy them from a
neighbouring test in the same file.

- `InterfaceSettingsTests.cs`:
  - `CollidersOnly_Defaults_AreOffDefaultColourAndAlphaOn` - asserts `new InterfaceSettings()` has
    `CollidersOnly == false`, `ColliderUseAlpha == true`, and `ColliderColor` equal to
    `InterfaceSettings.DefaultColliderColor()`.
  - `CollidersOnly_JsonRoundTrip_KeepsAllThree` - set all three to non-defaults, serialize and
    deserialize the way the file's other round-trip tests do, and assert equality.
- `UserSettingsMigrationTests.cs`:
  - `V1File_WithoutColliderKeys_ReadsTheDefaults` - take the V1 JSON fixture the file already uses
    (or the smallest V1 settings JSON another test builds), migrate it, and assert the three defaults
    as above.

Check: the SDK tests pass. Headless is fine: `dotnet test` on the SDK's test project (see
`Docs/TESTING.md`, "no Editor connected").

### Part B - move the colour wheel to `Shared`

**B1.** Move the file with its meta, so the GUID is kept:

```
git mv "Assets/Code/GameEditor/Composites/Values/ColorWheelView.cs" "Assets/Code/Shared/UI/ColorWheelView.cs"
git mv "Assets/Code/GameEditor/Composites/Values/ColorWheelView.cs.meta" "Assets/Code/Shared/UI/ColorWheelView.cs.meta"
```

- `Assets/Code/Shared/UI/` is a new folder; Unity writes its `.meta` on refresh.
- Change the namespace to `BH.Shared.UI`.
- Remove `using BH.GameEditor.Composites.Fields;` and replace the body of `SetMixed` with
  `_root.EnableInClassList("mixed-value", mixed)`. That is exactly what `MixedValueUI.Set` does;
  `MixedValueUI` itself stays where it is, since it has about 47 users.
- Add a trailing `//` on that line naming `MixedValueUI.Set` as the rule it copies.

**B2.** Add `using BH.Shared.UI;` to every file that stops compiling. Expected: `Color3ValueView.cs`,
`Color4ValueView.cs`, `ThemeEditorView.cs`, `BeatWindowView.cs`, `InspectorEventKeyMarkerView.cs`,
plus any other file the compiler names. No asmdef or AssemblyBuilder change: both `GameEditor` and
`Services.*` already reference `Shared`.

**Trap:** `memory/new-cs-never-joins-its-asmdef`. If the moved file shows assetType Unknown and a
test run reports `total: 0`, refresh the asset. If that does not help, rename the file and rename it
back.

**B3.** Add one method to the wheel, after `SetWheelEnabled`:

```csharp
/// <summary> Locks the alpha row at 1 without forgetting the alpha: <see cref="CurrentColor"/>
/// reads alpha 1 while locked, and the value set before locking comes back on unlock. </summary>
public void SetAlphaLocked(bool locked)
```

- **Implementation:**
  - keep a `bool _alphaLocked` and a `float _alphaBeforeLock`;
  - on lock, store `_alpha`, set `_alpha = 1f`, update the sliders and
    `_alphaSlider?.SetEnabled(false)`;
  - on unlock, restore `_alpha` from the stored value, update the sliders and
    `_alphaSlider?.SetEnabled(true)`.
- Lock and unlock emit nothing.
- `SetColor` while locked stores the incoming alpha into `_alphaBeforeLock` and keeps `_alpha = 1f`.

**B4.** Update `Assets/Code/GameEditor/Composites/CLAUDE.md`, the line that describes the wheel: it
now lives in `Shared/UI`. Add a `UI/` entry to `Assets/Code/Shared/CLAUDE.md`'s per-subfolder index:
"the colour wheel, shared by the editor's value views and the settings screen".

Check: the project compiles. Open the editor's Theme editor and the Beat window by hand in Part G;
the wheel behaves as before.

### Part C - the editor reads the colour

**C1.** `ColliderOverlayMath.cs`:

- Delete `Hue`.
- Change `ResolveColor(float opacity)` to
  `ResolveColor(Color4Value color, float opacity) => new(color.R, color.G, color.B, math.saturate(opacity))`.
- The editor keeps its OWN two opacities (`ColliderOpacitySelection`/`ColliderOpacityView`). The
  setting's alpha is not read here; only its RGB is shared.
- Rewrite the header comment (around lines 22-24): the hue is `InterfaceSettings.ColliderColor`,
  shared with the game's Colliders Only mode, and the opacity stays the editor's own per-overlay
  setting.

**C2.** The call sites, `ColliderOverlayService.cs:131` and `SelectionColliderOverlayService.cs:133`,
pass `GameData.Settings.Interface.ColliderColor` as the new first argument.

**C3.** `EditorSelectionSettings.cs:55-57`: replace the "hue is not a setting" sentence with one
pointing at `InterfaceSettings.ColliderColor`.

**C4.** `ColliderOverlayMathTests.cs`: update `ResolveColor_KeepsOneHueAndClampsTheAlpha` to pass a
`Color4Value` and assert that the RGB comes from it and the alpha from the opacity (clamped).

Check: `Services.GameEditor.Tests` compiles.

### Part D - the frame pipeline (GamePlayer)

**D1. `GamePlayer/Utils/CollidersOnlyMath.cs`** is a static class in namespace `BH.GamePlayer.Utils`
(match the namespace of the folder's existing files). Burst-compatible, no managed types:

```csharp
/// <summary> The flat colour a Colliders Only fill draws with: the setting's colour, its alpha
/// floored at MinAlpha when alpha is used, forced to 1 when it is not. </summary>
public static float4 ResolveFill(float4 color, bool useAlpha)
    => new(color.xyz, useAlpha ? math.max(color.w, MinAlpha) : 1f);

/// <summary> Below this a fill over the black background is effectively invisible. </summary>
public const float MinAlpha = 0.15f;

/// <summary> What the camera clears to while the mode is on - the theme background is visual noise. </summary>
public static readonly float4 Background = new(0f, 0f, 0f, 1f);

/// <summary> The collider's own mesh, or 0 (not drawn) when it has none. </summary>
public static int GetColliderMeshId(in ShapeInstancesGroup shapes, ShapeId colliderId)
    => colliderId.IsEnabled() && shapes.ShapeId2MeshId.TryGetValue(colliderId, out var meshId) ? meshId : 0;

/// <summary> The material a fill draws with. Forced transparency picks the transparent Null
/// material; otherwise the object's own verdict picks, exactly as for a Null-textured shape. </summary>
public static int GetMaterialId(in ShapeInstancesGroup shapes, ObjectId objectId, bool forceTransparent)
    => forceTransparent
        ? (shapes.ResourceId2MaterialId.TryGetValue(TextureResourceId.Null, out var id) ? id : 0)
        : BuildInstancesJob.GetMaterialId(shapes, objectId, TextureResourceId.Null);

/// <summary> Capacity request adjusted for forced transparency: the transparent pool must hold
/// what the opaque one would have. </summary>
public static FrameCapacities ForForcedTransparency(FrameCapacities requested) => new(
    requested.Instances, requested.ShapesOpaque, requested.ShapesOpaque + requested.ShapesTransparent,
    requested.Effects, requested.Texts, requested.Tracks);
```

- Take the `FrameCapacities` constructor's parameter order from `GamePlayer/Models/FrameCapacities.cs`.
  The line above assumes `(instances, shapesOpaque, shapesTransparent, effects, texts, tracks)`.
- If `IsEnabled()` is not the name `ShapeId` uses for "not null and enabled", use the one
  `ColliderOverlayService.cs:150` uses.

**D2. `BuildInstancesJob`.**

- Add `[ReadOnly] public bool CollidersOnly;`, `[ReadOnly] public bool CollidersOnlyTransparent;` and
  `[ReadOnly] public float4x4 CollidersOnlyColor;`.
- In the ShapeObject branch (around lines 160-194), after `ColliderIds[shapeIndex] = colliderId;`
  (which stays unconditional):

```csharp
if (CollidersOnly && !id.IsInframe())
{
    MaterialIds[shapeIndex] = CollidersOnlyMath.GetMaterialId(ShapeInstances, id, CollidersOnlyTransparent);
    MeshIds[shapeIndex] = CollidersOnlyMath.GetColliderMeshId(ShapeInstances, colliderId);
    ShapeUVs[shapeIndex] = defaults.uv;
    ShapeColorMatrices[shapeIndex] = CollidersOnlyColor;
    break;
}
```

- Use the branch's own variable names for `id`. If the branch has no `break` shape (e.g. it is not
  inside a `switch`), wrap the normal path in `else` instead.
- If `defaults.uv` is not the name of the default UV in `BH.Shared.defaults`, use what
  `GetDefaultUV` falls back to.

**D3. `BuildIdsJob`.**

- Add the same two bools: `CollidersOnly` and `CollidersOnlyTransparent`.
- Where the pool is chosen (around line 116, `var wantsOpaque = ...`), append
  `&& !(CollidersOnly && CollidersOnlyTransparent && !instanceId.IsInframe())`.
- Mirror the render job in the two sort-key helpers (around lines 230-243), so batching keys match
  what is drawn. When `CollidersOnly && !objectId.IsInframe()`:
  - `GetBatchMaterialId` returns `CollidersOnlyMath.GetMaterialId(ShapeInstances, objectId,
    CollidersOnlyTransparent)`;
  - `GetBatchMeshId` returns `CollidersOnlyMath.GetColliderMeshId(ShapeInstances, collider)`, with
    the collider read from `ShapeInstances.Colliders` by `TryGetValue` (0 when absent).
- Extend the comment above `wantsOpaque` with one sentence: Colliders Only with alpha sends every
  level shape here to the transparent pool, because its material is transparent.

**D4. `BuildInstancesParentingJob`.**

- Add `[ReadOnly] public bool CollidersOnly;`.
- In the EffectObject branch (around line 136), make the write
  `EffectRenders[effectIndex] = EffectRenders[effectIndex] && visible && (!CollidersOnly || FrameIds.Ids[index].IsInframe());`.
- Do NOT use `LevelPlayer.EffectsActive`. `SettingsApplier` rewrites it on every settings change,
  and it would also hide the avatar's inframe effects.

**D5. `TextsProvider`.**

- Add `public bool HideLevelTexts { get; set; }`.
- In `Update` (around lines 326-341), extend the hide condition:
  `if (!state.FrameInstances.GlobalActiveMasks[instanceIndex] || (HideLevelTexts && !state.FrameTextInstances.TextObjectIds[textIndex].IsInframe()))`.
- Do NOT clear `LocalActiveMasks` instead: that mask composes down to children and would remove
  collision too.

**D6. `LevelFrameStateBuilder`.**

- Add public fields `CollidersOnly`, `CollidersOnlyTransparent` and `CollidersOnlyColor` (`float4x4`).
- Pass them into the three job initializers: `new BuildIdsJob` (around line 152),
  `new BuildInstancesJob` (around line 270) and `new BuildInstancesParentingJob` (around line 316).
- `BuildGeometry` (the bot lookahead) goes through the same `BuildInstances`. That is harmless:
  geometry and collision do not read the substituted fields.

**D7. `LevelPlayer`.** Add, next to `PostProcessingActive`:

```csharp
/// <summary> Draws every level shape as its collider in one flat colour and hides everything else
/// that is only visual - effects and texts. Inframe objects are exempt. Collision is unaffected. </summary>
public bool CollidersOnly
{
    get => _frameStateBuilder.CollidersOnly;
    set { _frameStateBuilder.CollidersOnly = value; _textsProvider.HideLevelTexts = value; }
}

/// <summary> Whether Colliders Only moves every level shape to the transparent pool (the fill's
/// alpha is used). Turning it on grows the transparent pool to hold the opaque one's share. </summary>
public bool CollidersOnlyTransparent
{
    get => _frameStateBuilder.CollidersOnlyTransparent;
    set
    {
        if (_frameStateBuilder.CollidersOnlyTransparent == value) return;
        _frameStateBuilder.CollidersOnlyTransparent = value;
        if (value) EnsureCapacity(Capacities);
    }
}

/// <summary> The fill colour, already resolved by CollidersOnlyMath.ResolveFill. </summary>
public float4 CollidersOnlyColor
{
    set => _frameStateBuilder.CollidersOnlyColor = new float4x4(value, value, value, value);
}
```

In `EnsureCapacity`, first line after `CompleteRenderJobs()`: `if (CollidersOnlyTransparent) requested =
CollidersOnlyMath.ForForcedTransparency(requested);`. `TryGrowForFrame` goes through
`EnsureCapacity` too. There the opaque share of the demand is about 0 while the mode is on, so it
adds nothing.

**D8. `CollidersOnlyMathTests.cs`** in `GamePlayer/Tests`. Use the three attributes with
`Metadata.Category.Easy` and the `ShapeInstancesGroup` setup of `ShapeMaterialSelectionTests`
(`new ShapeInstancesGroup(8, 32, 8, 8)`, `using var`).

- `ResolveFill_WithAlpha_KeepsItAboveTheFloor` - alpha 0.6 stays 0.6, alpha 0 becomes `MinAlpha`.
- `ResolveFill_WithoutAlpha_IsOpaque` - alpha 0.3 with `useAlpha: false` gives w == 1, with xyz
  unchanged.
- `GetColliderMeshId_NullCollider_IsNotDrawn` - `ShapeId.Null` gives 0.
- `GetColliderMeshId_KnownCollider_UsesItsMesh` - add `ShapeId2MeshId[someShapeId] = 7`, expect 7.
- `GetMaterialId_Forced_IsTransparentEvenForAnOpaqueVerdict` - register a Null transparent material
  11 and an opaque one 22, give the object an opaque verdict (`Shaders.Add(id, true)`), expect 11.
- `GetMaterialId_NotForced_FollowsTheVerdict` - same setup, expect 22.
- `ForForcedTransparency_MovesTheOpaqueShareIntoTransparent` - (opaque 10, transparent 5) gives
  transparent 15, with opaque and the other fields unchanged.

Check: `GamePlayer.Tests` compiles and these pass.

### Part E - the Game scope applies it

**E1. `Services/Game/Services/GameCollidersOnlyService.cs`**, `public class GameCollidersOnlyService
: IDisposable`. Constructor `(LevelPlayer player, GameData gameData)`:

- Store both and call `Apply(gameData.Settings)`.
- Subscribe `gameData.OnSettingsChanged += Apply;`, a plain C# event; see `GameView.cs:108-148`. This
  is needed because settings can be opened from the pause menu.
- `Apply(UserSettings settings)`:
  - read `var s = settings?.Interface; var on = s != null && s.CollidersOnly;`;
  - set `_player.CollidersOnlyTransparent = on && s.ColliderUseAlpha;`;
  - when `on`, set `_player.CollidersOnlyColor = CollidersOnlyMath.ResolveFill(new float4(s.ColliderColor.R,
    s.ColliderColor.G, s.ColliderColor.B, s.ColliderColor.A), s.ColliderUseAlpha);`;
  - set `_player.CollidersOnly = on;`;
  - if `on`, set `_player.PostProcessingActive = false` and `_appliedPostProcessing = true`;
  - else if `_appliedPostProcessing`, set `_player.PostProcessingActive = true` and
    `_appliedPostProcessing = false`.
- `Dispose()`:
  - unsubscribe;
  - `_player.CollidersOnly = false; _player.CollidersOnlyTransparent = false;`;
  - `if (_appliedPostProcessing) _player.PostProcessingActive = true;`.
  - Restoring post-processing only when this service turned it off is what keeps the editor's own
    post-processing toggle (`EditorPostProcessingService`) from being overwritten on the Game ->
    Editor round trip.

Write a `//` block above the class (Rule 3). It must say:

- `LevelPlayer` is a root singleton, so everything set here is undone in `Dispose`.
- Why effects are hidden in the parenting job rather than through `EffectsActive`.
- The mode is Game-only by the author's decision.

**E2. `GameScope.cs`:** register `GameCollidersOnlyService` right after `GameCameraService`, with the
same `Register<T>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces()` shape.

**E3. `GameCameraService.cs`** (around lines 62-63): replace the colour write with

```csharp
var color = _player.CollidersOnly
    ? CollidersOnlyMath.Background.ToColor()
    : _player.LevelFrameState.FrameBackground.Value.ToColor();
_cameraColor.Set(color);
```

(`ToColor` is the same extension already used on that line's `float4`.)

Check: the project compiles.

### Part F - the settings screen

**F1. Strings.** Follow `Assets/Addressables/CLAUDE.md` and the `localization-sync` skill. Add to
`DocsPublic/game/en.yaml`, `ru.yaml` and `zh.yaml`, next to the `settings_interface_*` keys:

| Key | en |
|---|---|
| `settings_interface_colliders-view` | `Colliders Only` (the section title) |
| `settings_interface_colliders-only` | `Draw Only Colliders` |
| `settings_interface-colliders-only_tooltip` | one sentence: draws only what can hit you, in one colour |
| `settings_interface_collider-use-alpha` | `Use Transparency` |
| `settings_interface-collider-use-alpha_tooltip` | one sentence: off, the fill is solid |
| `settings_interface_collider-color` | `Collider Color` |
| `settings_interface-collider-color_tooltip` | one sentence: also colours the editor's collider view |
| `hint_settings_interface-colliders-only` | the hint text |
| `hint_settings_interface-collider-use-alpha` | the hint text |
| `hint_settings_interface-collider-color` | the hint text |

- Write the three `hint_*` texts with the `kostya-churakov-style` skill; they are player-facing.
- ru and zh are translations. zh follows `DocsPublic/game/zh-glossary.md`.
- Then run the import (`Tools/Localization/Import Strings (YAML -> table)`). The skill covers it and
  it is a standing MCP exception. That gives each key its numeric `Id(...)` in the table.

**F2. UXML.** In `SettingsScreen.uxml`, after the `Game Interface` foldout closes (the one opening at
about line 680), add a foldout with the same attributes (`value="true" class="foldout1
settings-section"`). Its `text` binding goes to `settings_interface_colliders-view`. Inside it, three
rows:

1. A `Toggle` named `interface-colliders-only`, shaped exactly like the
   `interface-show-game-progress` row. Its label and tooltip bind to the two keys, and a
   `HintTooltipButton` carries `key="hint_settings_interface-colliders-only"`.
2. The same shape for `interface-collider-use-alpha`.
3. A row with a `Label` bound to `settings_interface_collider-color`, the hint button for
   `hint_settings_interface-collider-color`, and under it
   `<ui:Instance template="ColorWheelView" name="interface-collider-color"/>`.

- Add the `<ui:Template name="ColorWheelView" .../>` declaration at the top of the file. Copy it
  verbatim from `Assets/UI Toolkit/UXML/Editor/ResourceEditors.uxml:2`.
- The template carries its own `Style`/`ValuesStyle` sheets, so no `<Style>` line is added.
- `.claude/rules/ui-toolkit.md` loads with the file and governs where anything else lands.
- The `Id(...)` values come from the table after F1's import. Read them the way the skill describes,
  never invent one.

**Traps:**
- A `--` inside a UXML comment breaks the file silently (`memory/uxml-comment-double-dash`).
- A regex rewrite of `project://` refs eats `&quot;` (`memory/uxml-url-regex-eats-quot`).

**F3. `SettingsValues.cs`.** Follow the `Interface_ShowGameProgress` and `Interface_HitboxRingOpacity`
patterns line for line:

- **Fields:**
  - `public readonly Toggle Interface_CollidersOnly;`
  - `public readonly Toggle Interface_ColliderUseAlpha;`
  - `public readonly ColorWheelView Interface_ColliderColor;` (`using BH.Shared.UI;`)
- **Construction:**
  - `root.Q<Toggle>("interface-colliders-only")` and `root.Q<Toggle>("interface-collider-use-alpha")`;
  - `new ColorWheelView(root.Q<VisualElement>("interface-collider-color"), includeAlpha: true)`.
- **Subscriptions:** the two toggles through `SubscribeCallbackValue`. The wheel through
  `Interface_ColliderColor.ColorCommitted.Subscribe(Interface_ColliderColor_Committed).AddTo(_disposables)`.
  Use COMMITTED, not `ColorChanged`, so a drag is one write.
- **Handlers:**
  - `_CollidersOnly_Changed` writes `_gameData.Settings.Interface.CollidersOnly` and raises
    `_onAnyChanged`.
  - `_ColliderUseAlpha_Changed` writes `ColliderUseAlpha`, calls
    `Interface_ColliderColor.SetAlphaLocked(!e.newValue)`, and raises `_onAnyChanged`.
  - `_ColliderColor_Committed(Color c)` writes R, G and B always, and A only when
    `ColliderUseAlpha` is true, into the EXISTING `ColliderColor` instance. Then it raises
    `_onAnyChanged`.
- **`Push`:**
  - both toggles;
  - `Interface_ColliderColor.SetColor(new Color(cc.R, cc.G, cc.B, cc.A))`;
  - then `Interface_ColliderColor.SetAlphaLocked(!ColliderUseAlpha)`.
- **`Pull`:** both toggles. The colour is written by its handler only; `Pull` reads the wheel's
  `CurrentColor` for RGB only, and A only when alpha is used, the same rule as the handler.
- **`Dispose`:** `Interface_ColliderColor.Dispose();` next to the other disposals.

Check: the project compiles.

### Part G - docs

**G1. The Settings page.** In `DocsPublic/{en,ru,zh}/docs/1_game/4_settings.md`:

- Add Colliders Only to the Interface row of "The tabs" table.
- Add a short section `## Colliders Only`, placed before `## Graphics`. It covers:
  - what disappears and what stays (audio, collision, camera, the HUD, statistics);
  - that it applies to playing levels only;
  - the two options.
- Keep `DocsPublic/CLAUDE.md`'s rules.

**G2. The editor-settings reference.** In `DocsPublic/{en,ru,zh}/docs/2_editor/7_reference/14_editor-settings.md`,
around the "Preview Collider On Select" and collider-view text (lines 68-79 in en), add one sentence:
the fill colour is Settings > Interface > Colliders Only > Collider Color, and the opacity stays the
editor's own.

**G3. Contributor docs.**

- `Assets/Code/GamePlayer/CLAUDE.md`:
  - fix the stale "Active currently does nothing to a TextObject". `TextsProvider.Update` does read
    `GlobalActiveMasks` now;
  - add a short paragraph "Colliders Only" giving the substitution table from Context, the inframe
    exemption, the pool/material agreement, and the `EnsureCapacity` adjustment.
- `Assets/Code/Services/Game/CLAUDE.md`: one line for `GameCollidersOnlyService` and its restore
  contract. The same file says `SettingsView` is registered in `GameScope`; it is registered in
  `RootScope`, so correct that too.
- `Docs/Editor/VIEWPORT_OVERLAYS.md` (lines 118-158): the hue is `InterfaceSettings.ColliderColor`
  now, and the opacities stay editor settings.

## Verification

1. **Compile:** `read_console` shows no `error CS`. With an empty console and `total: 0`, read
   `Library/Bee/tundra.log.json`.
2. **Tests** (`Docs/TESTING.md`, Pinpoint assemblies):
   - the SDK tests (headless is fine);
   - `GamePlayer.Tests`;
   - `Services.GameEditor.Tests`;
   - `Shared.Tests`, if it exists as an assembly.
   All pass. The totals rise by the new cases: 3 SDK, 7 GamePlayer, and 0 in Services.GameEditor,
   where one test is changed.
3. **By hand, by the author:**
   - **Default state.** Settings > Interface: the new section is there, the mode is off, the colour
     is red at 0.6 alpha, and Use Transparency is on. Play any level: nothing changed.
   - **Mode on, alpha on.**
     - Turn the mode on and play a dense level, e.g. one from BotCorpus.
     - Only red translucent fills on black. Overlapping hazards show darker overlaps.
     - Decorations, texts, effects and post-processing are gone.
     - The avatar, its hitbox ring and eyes look normal; the audio is unchanged.
     - The player log has NO "Frame capacity grown mid-playback" warning.
   - **Hitboxes line up.** Graze a hazard edge: the hit matches the drawn fill.
   - **Alpha off.** Pause, Settings, Use Transparency off. The A slider locks at 1 and the fills turn
     solid on resume. Turn it back on: the previous alpha returns.
   - **Colour.** Change the colour from pause; the fills follow on resume.
   - **No leaks.**
     - Leave to the menu: the menu background arena draws normally.
     - Open the editor with the mode on: the level draws normally and post-processing follows the
       editor's own toggle.
     - The editor's collider view (toolbar button) uses the new colour at its own opacity.
   - **Sandbox:** the mode has no effect there.
   - **Wheel after the move:** the Theme editor and Beat window colour wheels behave as before.

## Out of scope

- Any keyframe or level-file change (the level format is untouched; only `UserSettings` moves).
- A per-level override, or a hotkey to toggle the mode mid-run.
- Colliders Only in the editor viewport, the sandbox or the menu.
- Marking runs made in this mode in statistics. The author decided they count as normal.
- Showing the avatar's own collider differently (the hitbox ring already does that).
- `Color3ValueView`/`Color4ValueView` stay in `GameEditor`: they are level-editing value views.

## Execution notes (2026-09-30)

Executed as written, with four small corrections absorbed on the way:

- `GameCollidersOnlyService` is also `IInitializable`, and `Apply` + the subscription moved into
  `Initialize()`. VContainer builds a singleton lazily and nothing depends on this one, so with
  `IDisposable` alone it was never constructed.
- `InterfaceSettings.ColliderColor` carries `[RuleNotNull]`, as `ThemeData.Matrix` does, so a
  hand-edited `null` cannot reach `Apply`.
- `CollidersOnlyMathTests` registers the mesh with `ShapeId2MeshId.Add`, not the indexer: the indexer
  on a `using var` struct is CS1654.
- `Services.Shared.Tests`' `SettingsDependencyTests.LongTab_IsBuiltOutOfCollapsibleSections` pins the
  Interface tab's OPEN sections; it now lists `Colliders Only`, which the plan opens (`value="true"`).

Tests: SDK headless 2291/2291; Unity EditMode, GamePlayer + Services.GameEditor + Shared +
BH.SDK + Services.Shared (minus `5_extreme`), 5783/5783. Localization import: 30 added (10 keys x 3
locales); export moved no bytes beyond ordering.
