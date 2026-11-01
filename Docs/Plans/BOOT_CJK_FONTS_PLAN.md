# Boot without the CJK fonts: the panel's fallback faces become addressable

## Goal

The boot no longer deserializes the UI's Chinese, Japanese and Korean fallback fonts before the first
frame: they ship in their own Addressables bundle, a CJK reader's boot waits for them, and everyone
else's boot loads them in the background once the first screen is up.

## Context

### Why

A phone takes 10-15 s from launch to the menu. Measured 2026-10-17 on a Xiaomi 2209116AG (Adreno
618, Android 13), `ANDROID_FREE_Debug` build, `gv 1.2.0`, from logcat timestamps (process start =
0):

| t, s | stage |
|---|---|
| 0 - 1.05 | Android / Java up to Unity |
| 1.66 - 4.21 | nothing logged until `InitializeScriptEngine OK` (IL2CPP start) |
| 4.44 - 5.74 | graphics device, PSO cache |
| 5.83 - 7.62 | loading `Game.unity` (ends at `UnloadTime`) |
| 7.62 - 10.82 | Awake/Start up to the first render (URP pipeline created at 10.82) |
| 10.82 - 12.23 | waiting for the panel, `RootScope.Build` |
| 12.23 - 12.9 | `RootEntryPoint` → `MenuScope` → `StartMenuView` |

Scope: a Development build with Autoconnect Profiler and without `BH_USE_BURST`; a release build has
not been timed yet (step 1 does it).

**What the scene drags in.** Nothing but localization is in Addressables (`Default Local Group` is
empty, no `Addressables.*` call exists in `Assets/Code`), so everything the one scene references
transitively is in `assets/bin/Data/data.unity3d` and is read before the first frame. Unpacked from
the `ANDROID_FREE_Release gv1.3.0 TEST` APK: `data.unity3d` is 25.45 MB packed, 44.71 MB unpacked;
its `sharedassets0.assets` is 36.17 MB, of which **~25.8 MB is embedded TrueType data** holding the
name records of Noto Sans SC, TC, JP and KR. That is the eight static faces of
`Docs/Architecture/CJK_FONTS.md` (2.45 + 5.05 + 2.63 + 2.70 MB, Regular and Bold each), pulled in by
one chain: `Game.unity` → `PanelSettings.asset` → `PanelTextSettings.asset` (fallback list) →
`NotoSans{SC,TC,JP,KR}-Regular SDF` (dynamic `FontAsset`, so the imported `Font` and its whole file
ship) → each Regular's weight table → its `-Bold SDF`. Nothing else references the eight SDF assets.

**Level text is already lazy and is not touched.** UniText's `CJKFallbackStack` reaches the scene too
(`GameResources` → `GameText.prefab`), but `UniTextFont.sourceFont` is `#if UNITY_EDITOR` and UniText's
build processor moves each font's payload to `StreamingAssets/UniText/Fonts/*.ufontz`, which
`EmbeddedFontCatalog.Resolve` reads on first use. So after this plan the font border is one rule:
**a face the first frame draws with is direct (JetBrains Mono, named in `Style.uss`); a face only some
text needs is loaded when it is needed** - UniText does that for level fonts by itself, Addressables
does it for the UI's CJK fallbacks.

### What must not break

- **Han unification order** (`Docs/Architecture/CJK_FONTS.md`, "The interface"): authored SC, TC, JP,
  KR; a Traditional reader gets TC moved to the front, a Japanese reader JP; KR never moves.
  `SettingsApplier` does this today by reordering the asset's list; afterwards the list is built in
  code in the same order and the same reorder applies.
- **A fallback `FontAsset` must come from an IMPORTED `Font`** (same doc). Loading the existing
  imported assets through Addressables keeps that true; do not build a `FontAsset` from a path.
- **The shared asset is handed back unchanged** on teardown (Play-mode exit in the Editor writes
  into the asset in memory otherwise). Today `SettingsApplier.RestoreHanFallbackOrder` does it; the
  new service does it for the panel half.
- **The boot never dies on a font.** A face that fails to load is logged and skipped; UI Toolkit's
  last-resort OS fallback then draws those glyphs, as it already does for anything outside the four
  faces.

### Accepted consequence

For a non-CJK reader, CJK the player typed themselves (a level title, an author name) seen in the
first second or two after the menu appears is drawn by the OS font, and an element already laid out
keeps that face until it is next re-rendered. The first screen (`StartMenuView`) shows no user
content, so in practice this needs a player to open the level browser within that window.

## Files

Created:
- `Assets/Code/Services/Root/Utils/UiFallbackFonts.cs` - the four faces in authored order and the
  reorder as a pure function.
- `Assets/Code/Services/Root/Services/UiFallbackFontService.cs` - loads, owns and applies the list.
- `Assets/Code/Services/Root/Tests/UiFallbackFontsTests.cs`
- `Assets/AddressableAssetsData/AssetGroups/UI Fonts CJK.asset` and its schema assets (created by the
  Editor in step 3, never by hand).

Modified:
- `Assets/Code/Shared/Localization/HanScript.cs` - `ReadsCjk`.
- `Assets/Code/Shared/Tests/HanScriptTests.cs`
- `Assets/Code/Services/Root/Services/SettingsApplier.cs`
- `Assets/Code/Services/Root/RootEntryPoint.cs`
- `Assets/Code/Services/Root/RootScope.cs` (one registration)
- `Assets/Code/Architecture/Services/Services.Root.asset` (three parents) and, regenerated from it,
  `Assets/Code/Services/Root/Services.Root.asmdef`
- `Assets/UI Toolkit/Text/PanelTextSettings.asset` (fallback list emptied)
- `Docs/Architecture/CJK_FONTS.md`, `Assets/Code/Services/Root/AGENTS.md`
- `Docs/Issues/BOOT_TIME_HISTORY.md` (created in step 13)

## Steps

Steps 3, 4 and 5 change editor state and assets: per `Docs/AgentRules/mcp-usage.md` and
`Docs/AgentRules/unity-assets.md`, **ask the author once for permission to do all three through the
Editor** before starting step 3 (a write to an `.asset` behind a live Editor is reverted by its next
`SaveAssets`, so none of them is done by editing YAML). Steps 1 and 12 need the phone and are the
author's.

### 1. Baseline (author)

Build `ANDROID_FREE_Release` from the current tree, install it on the same phone, then:

```
adb shell am force-stop com.vertoker.BulletHero
adb logcat -c
adb shell am start -W -n com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity
adb logcat -d > boot_before.log
```

Do it three times. Record per run: `TotalTime` from `am start -W`, and the logcat time from the
`Zygote ... com.vertoker.BulletHero` line to `[ViewManager]: Show StartMenuView`. Also record the size
of `assets/bin/Data/data.unity3d` inside the APK. The executor writes these into step 13's file; if
the author cannot provide them, step 13 says "no release baseline" rather than omitting the row.

### 2. `HanScript.ReadsCjk`

In `HanScript.cs` add, below `Tag`:

```csharp
/// <summary> Whether a reader of <paramref name="code"/> reads a CJK script: any <see cref="Tag"/>,
/// or Korean, which writes no Han and is therefore null there. </summary>
public static bool ReadsCjk(string code)
{
    if (Tag(code) != null) return true;
    if (string.IsNullOrEmpty(code)) return false;
    return string.Equals(code.Split('-', '_')[0], "ko", StringComparison.OrdinalIgnoreCase);
}
```

In `HanScriptTests.cs` add one `[TestCase]` method, `ReadsCjk_IsHanOrKorean`, with the three
attributes the existing methods carry (`VeryEasy`), cases: `zh` true, `zh-TW` true, `ja` true,
`ja-JP` true, `ko` true, `ko-KR` true, `KO` true, `en` false, `ru` false, `jv` false, `""` false,
`null` false.

### 3. The Addressables group (Editor, with permission)

Through `execute_code`, run (adjust only if a name does not compile; read the result back):

```csharp
var settings = UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject.Settings;
var template = settings.FindGroup("Default Local Group");
var group = settings.FindGroup("UI Fonts CJK") ?? settings.CreateGroup("UI Fonts CJK", false, false, true,
    template.Schemas, typeof(UnityEditor.AddressableAssets.Settings.GroupSchemas.BundledAssetGroupSchema),
    typeof(UnityEditor.AddressableAssets.Settings.GroupSchemas.ContentUpdateGroupSchema));
var schema = group.GetSchema<UnityEditor.AddressableAssets.Settings.GroupSchemas.BundledAssetGroupSchema>();
schema.Compression = UnityEditor.AddressableAssets.Settings.GroupSchemas.BundledAssetGroupSchema.BundleCompressionMode.LZ4;
schema.BundleMode = UnityEditor.AddressableAssets.Settings.GroupSchemas.BundledAssetGroupSchema.BundlePackingMode.PackTogether;
schema.IncludeInBuild = true;
foreach (var lang in new[] { "SC", "TC", "JP", "KR" })
foreach (var weight in new[] { "Regular", "Bold" })
{
    var path = $"Assets/UI Toolkit/Text/NotoSans{lang}-{weight} SDF.asset";
    var entry = settings.CreateOrMoveEntry(UnityEditor.AssetDatabase.AssetPathToGUID(path), group, false, true);
    entry.address = $"ui-font/NotoSans{lang}-{weight}";
}
UnityEditor.AssetDatabase.SaveAssets();
return $"{group.Name}: {group.entries.Count} entries, build {schema.BuildPath.GetValue(settings)}, load {schema.LoadPath.GetValue(settings)}, {schema.Compression}";
```

Expected: `UI Fonts CJK: 8 entries`, build and load paths are the LOCAL ones (the same as
`Localization-Assets-Shared`'s; compare with that group's schema if unsure), `LZ4`. The Bold faces
are explicit entries so their bundle membership does not depend on being an implicit dependency;
only the four Regular addresses are ever loaded.

### 4. Empty the panel's fallback list (Editor, with permission)

Through `execute_code`:

```csharp
var ts = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.TextCore.Text.TextSettings>(
    "Assets/UI Toolkit/Text/PanelTextSettings.asset");
ts.fallbackFontAssets = new System.Collections.Generic.List<UnityEngine.TextCore.Text.FontAsset>();
UnityEditor.EditorUtility.SetDirty(ts);
UnityEditor.AssetDatabase.SaveAssets();
return ts.fallbackFontAssets.Count;
```

Expected `0`, and `git diff` of `PanelTextSettings.asset` shows only `m_FallbackFontAssets` changed
to `[]`. Report the edit by file and field.

### 5. Assembly references (Editor, with permission)

`Services.Root` needs `Unity.Addressables`, `Unity.ResourceManager` and `UniTask.Addressables`. Add
the three existing external entries to `_privateParents` of
`Assets/Code/Architecture/Services/Services.Root.asset`:
`Assets/Code/Architecture/External/Unity.Addressables.asset`,
`.../Unity.ResourceManager.asset`, `.../UniTask.Addressables.asset` (`Core.asset` already lists the
same three - copy its pattern). Do it through the Editor (load the asset, append to the serialized
list via `SerializedObject`, apply), then run the menu item `Tools/AssemblyBuilder/Build All`.
Expected: `Services.Root.asmdef` gains three GUIDs and nothing else changes in it
(`git diff`). Wait for the domain reload before step 6.

### 6. `UiFallbackFonts` (pure)

`Assets/Code/Services/Root/Utils/UiFallbackFonts.cs`, namespace `BH.Services.Root.Utils`:

- `public readonly struct Face` with `Address` and `Family` (strings), a constructor.
- `public static readonly Face[] Authored` in this order, with a comment saying the order is
  load-bearing and pointing at `Docs/Architecture/CJK_FONTS.md`:
  `("ui-font/NotoSansSC-Regular", "Noto Sans SC")`, `("ui-font/NotoSansTC-Regular", "Noto Sans TC")`,
  `("ui-font/NotoSansJP-Regular", "Noto Sans JP")`, `("ui-font/NotoSansKR-Regular", "Noto Sans KR")`.
- `public static string FrontFamily(string hanTag)` - moved verbatim from
  `SettingsApplier.FrontHanFamily` (`zh-Hant` → `Noto Sans TC`, `ja` → `Noto Sans JP`, else null).
- `public static int[] Arrange(IReadOnlyList<string> families, string hanTag)` - returns the indices
  of `families` in draw order: authored order, except the family `FrontFamily(hanTag)` names, if
  present, moves to index 0. A null or absent front family returns `0..n-1`. `families` may be a
  subset of the authored four (some failed to load) and may be empty.

`Assets/Code/Services/Root/Tests/UiFallbackFontsTests.cs`, namespace `BH.Services.Root.Tests`, every
test with the three attributes (`VeryEasy`):

- `Arrange_KeepsAuthoredOrder_ForNonHanReader` - four families, tag null → `0,1,2,3`.
- `Arrange_MovesTcFront_ForTraditionalReader` - tag `zh-Hant` → `1,0,2,3`.
- `Arrange_MovesJpFront_ForJapaneseReader` - tag `ja` → `2,0,1,3`.
- `Arrange_KeepsOrder_ForSimplifiedReader` - tag `zh-Hans` → `0,1,2,3`.
- `Arrange_NeverMovesKr` - tag `ja` over families `SC, KR` (JP failed to load) → `0,1`.
- `Arrange_Empty` - no families → empty.
- `Authored_IsScTcJpKr` - asserts the four `Family` values in order, so a reorder of the array is a
  test failure and not a silent change of every Han glyph.

### 7. `UiFallbackFontService`

`Assets/Code/Services/Root/Services/UiFallbackFontService.cs`, namespace
`BH.Services.Root.Services`, `public class UiFallbackFontService : IDisposable`. Constructor takes
`PanelSettings` and `LocalizationService` (both already registered at the root - `SettingsApplier`
takes the same two).

- `public bool Loaded { get; private set; }`
- `public UniTask LoadAsync(CancellationToken cancellation)` - idempotent: the first call starts the
  load, later calls await the same load (hold a `UniTask.Lazy`/`AsyncLazy` or a cached
  `UniTask.Preserve()`d task). The load: for each `UiFallbackFonts.Authored` face, in order,
  `Addressables.LoadAssetAsync<FontAsset>(face.Address)`, awaited with `ToUniTask` and a token that
  is the service's own `CancellationTokenSource` linked with `cancellation`. Keep every handle. A
  face that throws or completes `Failed` is logged with `BHLogger.LogError` naming the address and is
  left out; it never rethrows. Time the whole load with a `Stopwatch` and log once:
  `CJK fallbacks loaded: <n>/4 in <ms> ms`. Then set `Loaded = true` and call `ApplyOrder()`.
  Cancellation (`OperationCanceledException`) is swallowed silently.
- `public void ApplyOrder()` - if nothing is loaded, writes nothing. Otherwise: capture the asset's
  list into `_authored` on the first write (it is empty after step 4, but capture it rather than
  assume it), compute `UiFallbackFonts.Arrange(families of the loaded faces,
  HanScript.Tag(_localization.Current))`, build the `List<FontAsset>` in that order, write it to
  `_panelSettings.textSettings.fallbackFontAssets` only when it differs (`SequenceEqual`), and log
  the order as `SettingsApplier` logs it today (`Set Han fallback order: ...`).
- `Dispose()` - cancel and dispose the token source, write `_authored` back if it was captured,
  then `Addressables.Release` every successful handle.

Comments: a short header comment naming the rule (a face only some text needs is loaded when needed)
and `Docs/Architecture/CJK_FONTS.md`; nothing more (`Docs/AgentRules/code-comments.md`).

### 8. Register it

In `RootScope.cs`, next to the `SettingsApplier` registration (it must exist before
`SettingsApplier` resolves):

```csharp
builder.Register<UiFallbackFontService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
```

### 9. `SettingsApplier` hands the panel half over

- Inject `UiFallbackFontService` (constructor parameter and field).
- Delete `_authoredFallbacks`, `FrontHanFamily` (moved in step 6) and the panel half of
  `ApplyHanFallbackOrder` and `RestoreHanFallbackOrder`. `ApplyHanFallbackOrder` keeps
  `ApplyHanLanguage()` (UniText - unchanged) and then calls `_uiFonts.ApplyOrder()`.
  `RestoreHanFallbackOrder` keeps only the UniText half. The comment block above them
  ("Han unification: ...") stays, reworded to say the panel list is now built by
  `UiFallbackFontService`.
- `UpdateLanguage` splits in two: the part up to and including `Texts.RefreshLanguage()` stays as is;
  the rest (`ApplyHanFallbackOrder`, `ApplyUnityLocale`, `NotifyLanguageChanged`, the cache update)
  moves, in the same order and with its comments, into `private void RepaintLanguage()`. Then:

```csharp
if (HanScript.ReadsCjk(_localization.Current) && !_uiFonts.Loaded)
{
    RepaintLanguageAfterFontsAsync().Forget();
    return;
}

RepaintLanguage();
```

  with `private async UniTaskVoid RepaintLanguageAfterFontsAsync()` awaiting
  `_uiFonts.LoadAsync(CancellationToken.None)` and then calling `RepaintLanguage()`. One comment line
  on why: a player switching to a CJK language in the first seconds would otherwise get the new
  strings shaped before their fonts exist.

### 10. `RootEntryPoint` decides when the load happens

Inject `UiFallbackFontService` and `LocalizationService`. In `StartAsync`:

- Right after `await LoadSettings();`:

```csharp
// A CJK reader's whole interface is drawn from these faces, so the first screen waits for them;
// anyone else's boot does not pay for them (Docs/Architecture/CJK_FONTS.md).
if (HanScript.ReadsCjk(_localization.Current)) await _uiFonts.LoadAsync(cancellation);
```

- Right after `_scopeManager.Boot(_launchArgs.BootScopeKey);`:
  `LoadFallbacksAfterFirstScreenAsync(cancellation).Forget();`, where that `UniTaskVoid` awaits
  `UniTask.DelayFrame(FramesBeforeFallbackLoad, PlayerLoopTiming.PostLateUpdate, cancellation)` and
  then `_uiFonts.LoadAsync(cancellation)`, catching `OperationCanceledException`. Declare
  `private const int FramesBeforeFallbackLoad = 2;` with a summary saying it lets the first screen
  render before the load starts competing with it. For a CJK reader the call is a no-op (already
  loaded).

### 11. Compile, tests, Editor check

- Refresh, wait for the domain reload, check `Library/Bee/tundra.log.json` if the console is empty
  with `total: 0`. Grep the edited `.cs` files for the new lines afterwards (an Edit can be silently
  reverted by Rider).
- Tests, per `Docs/TESTING.md`: **Pinpoint** `HanScriptTests` and `UiFallbackFontsTests`, then
  **Pinpoint assemblies** `Shared.Tests` and `Services.Root.Tests`. Report the real numbers.
- Play mode in the Editor is the author's (step 12) unless the author grants it here.

### 12. Hand check (author)

In the Editor, Play mode, Addressables Play Mode Script "Use Asset Database":

1. Language English. The console shows `CJK fallbacks loaded: 4/4 in ... ms` AFTER
   `[ViewManager]: Show StartMenuView`. Open Settings → language list: 中文 / 繁體中文 / 日本語 /
   한국어 drawn in Noto (not an OS face).
2. Switch to 日本語: the log shows `Set Han fallback order: NotoSansJP-Regular SDF, ...`; the UI is
   Japanese with no missing glyphs.
3. Restart Play mode with Japanese saved: the `loaded` line comes BEFORE `Show StartMenuView`.
4. Exit Play mode: `git status` shows no change to `PanelTextSettings.asset`.

On the phone, `ANDROID_FREE_Release` from the new tree, the step 1 commands three times, saved as
`boot_after.log`. Also check the APK: `assets/aa/Android/` holds a `ui fonts cjk` bundle of roughly
the fonts' size, and `assets/bin/Data/data.unity3d` is smaller than in step 1 by about that much.
Then once with the phone in Japanese (in-game language): the menu comes up in Japanese with no OS
face.

### 13. Record and document

- Create `Docs/Issues/BOOT_TIME_HISTORY.md` following `Docs/Issues/README.md` (status line, scope
  lines): the debug timeline and the `data.unity3d` breakdown from this plan's Context, the step 1
  and step 12 numbers side by side, and the two measured-but-untouched candidates below under "Open".
- `Docs/Architecture/CJK_FONTS.md`, "The interface": the fallback list is empty in the asset and
  built at runtime by `UiFallbackFontService` from the `UI Fonts CJK` Addressables group, in the
  order `UiFallbackFonts.Authored` owns; when it loads (CJK reader: before the first screen;
  everyone else: after it); the accepted first-seconds consequence; UI Builder previews no longer
  show CJK. Add the one-line border rule from this plan's Context. The "Every build carries ..."
  section stays true (every build still carries them, in a bundle).
- `Assets/Code/Services/Root/AGENTS.md`: the invariant line about `PanelTextSettings.asset` being
  the only CJK source becomes "the CJK fallbacks are `UiFallbackFontService`'s, loaded from
  Addressables; a fallback `FontAsset` must come from an IMPORTED `Font`", same link.
- Root `AGENTS.md`, the map, Subsystems table: one row - "Why does the game take seconds to open on
  a phone? What loads before the first frame?" → `Docs/Issues/BOOT_TIME_HISTORY.md`.

## Verification

| Check | Expected |
|---|---|
| Step 3 return value | `UI Fonts CJK: 8 entries`, local paths, `LZ4` |
| Step 4 return value / `git diff` | `0`; only `m_FallbackFontAssets` changed |
| Step 5 `git diff Services.Root.asmdef` | three GUIDs added, nothing else |
| Step 11 tests | Pinpoint and Pinpoint assemblies pass; numbers reported as returned |
| Step 12 Editor | the four observations in order |
| Step 12 APK | new bundle present; `data.unity3d` smaller by roughly the fonts |
| Step 12 phone | start-to-`StartMenuView` and `TotalTime` recorded before and after |

If step 12 shows `data.unity3d` NOT shrinking, something else still references an SDF asset: stop,
find it (grep the eight asset GUIDs across `Assets/**/*.asset|prefab|unity|uss|uxml|tss`), and report
rather than work around it.

## Out of scope

- **Lazy scopes** (`ScopeManagerSettings` holding prefabs): measured at ~2 MB of sources for all five,
  not worth it on its own. Listed under "Open" in step 13.
- **Splitting `GameResources`**: the menu's background arena plays a level, so most of it is needed
  by the first screen anyway.
- **IL2CPP size** (`libil2cpp.so` 185 MB, `global-metadata.dat` 32 MB in release; the 2.55 s before
  `InitializeScriptEngine OK`): a separate experiment (`il2cppCodeGeneration = OptimizeSize` for
  Android). Listed under "Open". Stripping level is not touched (`Docs/Issues/MODDING_ANALYSIS.md`).
- **UniText's `CJKFallbackStack`** and level fonts: already lazy (see Context).
- **Loading only the reader's own CJK face**: a CJK reader gets all four, because the chain shares
  ideographs and kana across faces.
- **Moving JetBrains Mono** or any other face the first frame draws with.
- Public docs and the changelog: nothing a player reads changes.

## Execution, 2026-10-17

Steps 2-11 and 13 done; steps 1 and 12 (the phone) are the author's and still open, so the file keeps
no suffix until they are.

- Step 3: `CreateGroup` got the template's schemas AND the two types, so the console logged "Cannot
  add multiple schemas of the same type" twice; the group holds exactly two schemas, 8 entries, the
  local paths of `Localization-Assets-Shared`, `LZ4`, `PackTogether`.
- Step 5: `Tools/AssemblyBuilder/Build All` regenerated EVERY project asmdef, not only
  `Services.Root`'s - the AssemblyBuilder assets have drifted from the files (every asmdef gained
  `Unity.Profiling.Core`, `Specifics.Shared.Tests` lost four references). All of them were restored
  from git and `Services.Root.asmdef` got only the three GUIDs by hand. The drift was then fixed in
  the builders: `Unity.Profiling.Core` moved to `Shared.asset`'s private parents, and
  `Specifics.Shared.Tests.asset` takes `Shared.Tests.asset` as a public parent, as `Core.Tests` does.
  Build All is now a fixed point; it dropped `Specifics.Steam`'s unused `Unity.Profiling.Core`.
- Step 11: Pinpoint `HanScriptTests` + `UiFallbackFontsTests` 53/53; Pinpoint assemblies
  `Shared.Tests` + `Services.Root.Tests` (no `5_extreme`) 1244/1244; `AsyncDisciplineTests` 2/2.
- Step 12, Editor, observation 1 only (English, Asset Database): `CJK fallbacks loaded: 4/4 in 424 ms`
  after `Show StartMenuView`, order SC, TC, JP, KR, each Regular's slot 700 its Bold; after exiting
  Play mode the asset's list is 0 and `PanelTextSettings.asset` has no new diff.
