# Test locks

Why particular fixtures are shaped as they are: what a test cannot see from inside EditMode, and
which defect a lock holds. Which tests to RUN is `Docs/TESTING.md`.

## Async EditMode tests

**A green async test may guard less than its name says.** `StatisticsStore.PrefetchAsync` once threw
`Collection was modified` from its own foreach (`LevelsView.PrefetchProgress` reuses one List field per
scan tick), four times per level-browser open. `StatisticsStorePrefetchTests` pins the snapshot
contract (ids are read as they were when asked) but cannot reproduce the crash: the race exists only
while the method is suspended, and in EditMode it never suspends (a missing statistics file is an
existence probe, a present one is a `UnityWebRequest` that completes inline). Reproducing it needs a
seam over `FileLoaderService`; a timing-based approximation would be a flaky test posing as a regression.

## `Services.Shared.Tests`: what the locks pin, and the harness limits behind them

The assembly is EditMode only. Facts that explain why a fixture is shaped as it is; the scenario of a
case is its name and body.

**Harness limits**
- An element on no panel dispatches no event: a `ClickEvent` goes nowhere and `slider.value = x`
  raises no `ChangeEvent`. Fixtures therefore call the decision (`Toggle`/`Refresh`) directly, assert
  no layout (no rect is ever computed) and assert STRUCTURE instead (a wrapped button is CHILDLESS,
  because a `TextElement` measures its text only while it has no children - `BusyButtonViewTests`).
  Where the defect IS an event (`SegmentedDropdownTests`), the Editor window is the cheapest live panel.
- `NavigationScan` reads two facts that answer correctly on a DETACHED tree: an inline `style.display`
  through `resolvedStyle`, and `enabledInHierarchy`; both were measured and are what the engine's
  `NavigateFocusRing.IsActive` tests. `NavigateFocusRing` itself is `internal`, a `NavigationMoveEvent`
  needs a panel and a device needs a device. `UIFocusUtils` is tested with NO focus (the ordinary
  case: a `VisualElement` is not focusable unless it asks): `IsEditingText`/`IsUsingSlider` false (a
  shortcut must fire), `IsFocusInside` false, `IsFocusOutside` false (the avatar keeps input; it is NOT
  the negation of `IsFocusInside`, or the avatar would be denied input until the author clicked
  something focusable). A real focused element needs the one runtime panel (`RootScope`).
- `UpdateAvatar` needs a live `LevelPlayer`, so avatar tests pin the decisions split off from it
  (`GetSpeedScale`, `ResolveHeading`, the i-frame window, the ring and eye maths).
- The device half of input is not covered (a real key edge needs the Input System test framework
  and pins Unity's behaviour): `DispatchCancel` and `DispatchPress` are `internal`/take a predicate
  so the fixture drives them. A build cannot vary a scripting symbol inside a run, so
  `BuildSpecService` has a constructor taking the symbol pair.
- A static hook is captured and restored in `TearDown` (`BuildSpecResolver`), or a leak reaches every
  later test, `BuildProfileAuditTests` included.
- Tests that read files rely on CWD: under the Unity Test Runner it is the project root, under
  `dotnet test` of `BH.SDK.Tests` it is `Tests/bin~/Debug/`. So `SdkVersionAgreementTests` (sv in
  `SdkVersion.cs`, `package.json`, `BH.SDK.csproj`; gv in `ProjectSettings` and at runtime) lives on the
  project side. Scene and markup locks read the FILE as text or instantiate the shipped tree; opening a
  scene would unload what the author has open.
- Every async test is `async Task` with the helper awaited, even where the fake completes
  synchronously (`AsyncDisciplineTests`; a fake that later grows one real await would hang the Editor).

**Locks and the defect each one holds**
- Build: `BuildProfileAuditTests` CALL the generator and assert the ASSETS ON DISK (a hand-built
  expectation would pass while the generator wrote something else); a platform whose Editor module is
  missing is skipped (a real, honest hole). `BH_PROFILING` must stay out of Release profiles (markers
  compile behind `UNITY_EDITOR || BH_PROFILING`; the failure is silent everywhere else). Debug symbols
  `Full` + Release `SymbolTable`, and the symbol format follows the container (`IncludeInBundle` for an
  app bundle, `Zip` for an APK), are both-halves-or-neither; on Windows `m_CopyPDBFiles` is the only
  symbol field. `BuildSpecAssignmentTests`: the spec field in the scene is EMPTY on purpose
  (`BuildSpecSceneProcessor` writes it at build time), and a scene without the field or with a
  committed value breaks silently. `SteamPluginPolicyTests`: the gate addresses the SDK through one
  folder constant, so a rename turns it into a no-op; whether the pipeline honours
  `SetIncludeInBuildDelegate` for a native plugin only a build answers (`SteamPluginBuildVerifier`).
- Localization (see `Assets/Addressables/AGENTS.md`): `LocalizationCoverageTests` reads FILES ONLY (what
  a person authored); its scope and skip lists are a COPY of `LocalizationKeyAudit.Scopes`/`IsSkipped`
  (this assembly cannot reference `Services.Editor`) and drifted once - change both. Skipped on
  purpose: test fixture keys, the tooling's quoted examples, `/BH.SDK/Interop/` (another format's wire
  names) and tilde folders (Unity hides `obj~`, `System.IO` does not). `LocalizationTableTests` CALL the
  Editor tools and never rescan; orphan entries are not asserted. `LocalizationParityTests` compare
  placeholders as a SET of names (Smart Format plurals repeat a value per form), tags as a set of kinds,
  and only the game's own link targets; an EMPTY value is skipped everywhere (untranslated falls back
  to English). `LocalizationGlossaryTests` check presence only, `strict` rows only.
  `StringsYamlParityTests`: a missing DocsPublic is a FAILURE. `HintSiteLinksTests` restate the site's
  route rule (language first; every other segment loses its `N_` prefix; a directory is its
  `index.md`) and fall back to the English page while a language has no folder.
- Settings screen: a dependent setting is said twice (`SettingsValues.PushEnabled` greys the row,
  `.settings-child` indents it) and the tests bridge them through `root.Q<T>("name")`. The three long
  tabs are SECTIONED (a plain `.header` is the flat-scroll habit); everyday sections open, tuning
  folded - the split flipped twice (`Docs/Plans/SETTINGS_UX_PLAN.md`). Five corner-glyph resets (a page of ordinary fields; text would be wrong on a 44px button, so the label is a tooltip), three red
  resets at the foot of the scroll for what a player cannot redo (controls, rebinds, everything). Nothing
  scrolls sideways (the `?` button's 54px comes back via `min-width: 0` on the control classes).
  `SettingsEnumOrdersTests`: enums are not in ladder order (`Side512` is 5, `Side8192` is 6; a stored
  number may only be appended), so a forgotten member vanishes from its dropdown silently.
- Interface sound: the editor's silence is enforced in `AppAudioService.PlayUi`, so it covers the
  shared modals and the busy slot; the transport's play/pause wears `.btn-check1` and resolved Switch,
  the one action role the editor allows - hence a second axis. A real toggle is answered by the press,
  not `ChangeEvent<bool>` (a value pushed from code clicked at boot). A disabled element's own
  handlers do not run but its enabled ancestors' do, and the router listens on the panel root. The
  throttle is per role (a click must not swallow the error after it). Hover is deliberately Null: assert
  "every role has an entry", not "every role makes a sound"; ids are frozen by hand in 1..121 against
  `GamePresetCatalog`.
- Views: `ViewDetachTests` - `IsVisible` must not be read off `Root.style.display` (a detached element
  keeps `Flex`; `ViewManager.ShowForce` returns on `IsVisible`, so the window never opened again).
  `ViewStackOrder`: a modal that detached while a screen was out remembered the screen's index and
  came back underneath it; both orders (`Front`, `Back`) need two screens. `ViewLayerTests`: unloading a
  screen takes down its views only (not `ViewManager.Clear()`), and views unregister while their
  subtree is still parented; the registry is keyed by TYPE, so each probe is its own class.
  `PanelCensusTests` count what attributes `UpdatePanels` (`Docs/PROFILING.md`).
- Navigation: a caret owns EVERY direction (the `UI/Navigate` keyboard scheme includes WASD, so `w`
  raised an Up move out of the field); nothing is trapped since `ExcludeTextEntry` keeps text fields
  out of directional navigation. Shapes are real screen shapes: a filter ROW where Down walked
  sideways, a settings COLUMN where Down found nothing and a ScrollView paged.
  `NavigationMarkupTests` read the SHIPPED trees (the answer moves when two buttons are reordered).
- Input and fields: the number parser is the only one a phone reaches - a comma is a decimal point
  (accepted in, never produced out), negation is a BUTTON (Android's numeric layouts have no minus),
  and an integer field rounds fractional text instead of refusing the key. A step rounds to its own
  magnitude, so up-then-down round-trips only for a value the step can express. `ScrubGesture`
  covers the diagonal tie and the finger that starts down and curves sideways. `PickedLocation`: a
  picker answer is a `string` and a real scheme test (not `Contains(":")`) is what keeps `C:\Levels`
  from reading as a uri. `LaunchArgsParser`: nothing it fails to understand may stop the boot.
- Keybindings: `KeybindingsDispatchTests` pin RE-ENTRANCY (a handler like F11 writes a setting, which
  `Rebuild`s the list the loop walks: `Collection was modified` every press, taking down Escape).
  `KeybindingsCancelTests`: only the topmost subscriber answers (a modal closed itself AND the screen
  under it). `ShortcutKeyCodesTests`: the alias list is CLOSED and MINIMAL; `KnownRedundant` keeps the
  left `LeftCommand` entry (both enums alias Meta/Command/Apple, so which name `ToString` answers is the
  runtime's, and the RIGHT pair does not line up); the owner map is keyed by VALUE since
  `Enum.GetValues` answers per field. The arrow family is pinned per key.
- Other: `LevelBrowserFlattenTests` - a line break in a card string is honoured despite
  `white-space: nowrap`, and the LENGTH is the contract (`SearchHighlight` marks by index).
  `LevelBrowserDuration`: a number past `int.MaxValue` is unknown, not a clock (cast lands on
  `int.MinValue`, "-35791394:-08"). `LevelCacheOrphansTests`: an empty scan is a refusal, not an
  answer (a missing folder, a cancelled walk or a thrown source must not delete a player's history).
  `LevelWritability`: attribution is scan state and may be absent. `LoadingScreenServiceTests`: nesting
  (an outer session from `ScopeManager`, `Reading`/`Validating` inside; ending at the first inner
  Dispose would drop the screen half a second into a load), progress and cancel opt-in. `RunAccumulator`:
  with default settings a death rewinds to the checkpoint, so progress is the furthest point reached.
  `SearchIndexReportTests`: one report per domain that landed (the shape picker is 497 unvirtualized
  cells). `GameCycleServiceTests`: Zen is HIT and never killed (a Zen run once had no collisions).
  `ArenaAttackTests`: four properties per preset (never over `MaxHazardsPerWave`, never over
  `FreeCapacity`, stops at the first refused spawn, reproducible from its seed); `ArenaAttackDirectorTests`
  pin the hard cap and the gap (a reactive bot - `MENU_BACKGROUND_HISTORY.md`). `ShatterGridMathTests`
  pin exactness at wholeness 0 and 1 (the first score-versus-wholeness version failed it: 0 cells left
  at 0.25, 63 at 0.75). `HitboxRingMathTests` sweep the whole 0..16 domain. `UiSoundCatalogTests`,
  `ShortcutCatalogTests` (an empty default must resolve to nothing; F11 is Global because the window
  is the same on every screen).

## `GameEditor.Tests`: what the locks pin

EditMode; summarised in `Assets/Code/GameEditor/Tests/AGENTS.md`. The operation-wide harness facts (a
`Prefab` as `TargetScope`, the round-trip sweep, the creation contract) are
`Docs/Architecture/LEVEL_OPERATIONS.md`, "Testing operations"; the Raw tree's fixtures are
`Docs/Editor/RAW_TAB.md`.

- `KeyframeOperationTests` - `KeyframeOperation<,,>`'s protected static sorted-list helpers
  (`FindIndexByFrame`/`FindInsertIndex`/`FindNearest`), exercised through a minimal
  `PosKey`/`Float2KeyState` stand-in subclass.
- `PlayerKeyDefaultsTests` - the first key of an empty player track plays as the empty track did (flags
  on, Size/Speed neutral), and a non-empty track still copies its nearest key.
- `AudioTrackSpanFitTests` - `OpLevelAudioTrackSpanFit.Fit`'s clip-seconds->level-frames math (Speed both
  ways, `OffsetTime`, round-up, the level-end cut, the degenerate one-frame cases).
- `OpGroupTests` - the composite's order guarantees (forward Redo, REVERSE Undo, nesting) and that `Reset`
  clears the group without touching the children themselves, through minimal journalling stand-in
  operations. The stand-in must stay constructible with no arguments: `OperationPool`'s static constructor
  `Activator.CreateInstance`s every non-abstract `LevelEditorOperation` in the AppDomain, this fixture's
  included.
- `OperationPoolCompositeTests` - that `Release` returns a group's children before resetting it, and
  recurses through nesting; the collaborators are constructed with null innards, since the pool only
  null-checks them.
- `MixedValueTests` - `TryGetCommon`/`AllEqual`/`Mask`, including the case the mask exists for: a shared X
  beside a differing Y.
- `OperationGraphTests` - the tree. The promise the ring buffers could not make is the one worth reading:
  an Add after an Undo KEEPS the abandoned branch and its operation. The rest pins what must NOT have
  changed (the undo/redo pointer, redo taking the branch most recently left), plus lane stability,
  `CountStepsTo`/`TryStepToward` in both directions, both eviction steps, and `IsDirty` across a branch
  switch that lands back at the save point's own depth.
- `OpLevelPasteObjectsTests` - the paste's model half, driven against a `Prefab` as `TargetScope` so the
  `LevelState` writes are skipped and no native collections are needed: fresh ids, internal parent remap,
  root-only frame alignment, an Undo that removes exactly what it added, and the one that the cache exists
  for - redo-after-undo reusing the same `ObjectId`s.
- `CreateObjectOperationTests` - `CreateObjectOperation`'s `FindFirstFreeLayer`, through a minimal
  `TestOp`/`TestScope` pair: an occupied layer under the same parent pushes the new object apart, two
  different parents can reuse the same *local* layer without colliding, and two different parents **can
  still** collide despite different local layers when their effective layers coincide.
- `CreationSpanTests` - where a new object lands on the TIME axis, the half `CreateObjectOperationTests`
  does not cover: with a parent object it spans that parent with both anchors ticked and the playhead is
  ignored (inside a template that is the root, even with the reference unset), without one it still starts
  at the frame handed in. Also pins the lane, since the root is not in `Objects` and must not read as free.
- `OpLevelObjectSplitTests` - the Scissors refusal (`CanCut`), both ends of it: an ordinary object and a
  placement are cuttable, a materialized child is not, and an id the scope does not hold answers no rather
  than yes, since the caller is about to run an operation against it.
- `OperationRefusalTests` - `WasRefused` on the refusing operations: the Redo writes nothing, says so, and
  `Reset` clears it (what `LevelEditor.Execute` retracts on).
- `ModificationRecorderTests` - `ModificationRecorder`'s `TryFind`/`Record`/`Revert` triad, including the
  scope-relative-id trap.
- `BeatSegmentOperationTests` - `OpLevelBeatSplit.SplitOffset` (`LEVEL_OPERATIONS.md`, "Beat operations").
