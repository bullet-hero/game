# AGENTS.md - `Assets/Code/Services/Root/ViewsUnmanaged`

Read `Assets/Code/Services/Root/AGENTS.md` first - it carries the mental model, the folder index and
the layer-wide invariants. This file is folder-local.

Everything here is registered once in `RootScope`, in `Root.uxml`'s `overlay-host`, so every screen
inherits it and no Back press reaches it.

## Invariants and traps

- **Hints: the request BUBBLES, the service never queries the tree.** A `HintTooltipButton` /
  `HintWindowButton` (`Services.Shared`) registers on itself and `HintRequestEvent` reaches the panel
  root - pooled and cloned subtrees are invisible to a one-shot `Query`.
- **`GetTableEntry`, never `GetLocalizedString`** - a missing key comes back as
  `NoTranslationFoundMessage`, never null; `result.Entry == null` is the only honest miss. Missing keys
  show `root_hint_missing` / `root_hint_missing-tooltip`. Nothing is cached.
- **The hint containers are named `*-container`**: `<ui:Instance name="x">` names the
  TemplateContainer, and `Q("x")` would break every `evt.target == Root` dismissal. They sit BELOW
  `error-screen`.
- **The tooltip's backdrop does not pick; the window's does.** `HintRouter` watches the panel root in
  TrickleDown, consuming nothing.
- **UI Toolkit draws no tooltip in a player build** - `TooltipRouter` + `TooltipView` draw it. It PICKS
  rather than reading `evt.target` (a disabled element gets no pointer events); touch gets a long
  press unless the element carries `tooltip-press-taken`; the shortcut is appended AT SHOW TIME from
  `TooltipShortcutRegistry`, keyed by element NAME.
- **`AnchoredTextPopupView`** is the geometry both popups share: flip at a screen edge, never slide,
  then lift a vertical flip by the anchor's height.
- **Hint keys** follow `LocalizationKeyFormat`; body text follows `Assets/Addressables/TEXT-STYLE.md`
  (`<font>` does not work).
- **`StatsOverlayView`** has three cadences on purpose (sample every tick, text at 10 Hz, level walk
  once a second) - a per-frame rebuild shows up in its own numbers. `Docs/PROFILING.md`.
- **`BenchmarkOverlayView`** polls `DeviceBenchmarkService.Status` while a stress test runs; the stats
  overlay is forced on beside it. `Docs/Architecture/PERFORMANCE_RATING.md`.
- **`BenchmarkWindowView`** is the stress test's window: advice before the run, the result after; closed
  while the run plays. `DevicePerformanceSection` drives it. `Docs/Architecture/PERFORMANCE_RATING.md`.
- **`LoadingScreenView`** belongs to neither screen and reads `LoadingScreenService.IsActive` back on
  build - that is what covers the boot. `Docs/Architecture/COMPOSITION.md`.

## Docs

| Question | File |
|---|---|
| Hints and tooltips in full - pieces, link navigation, placement, keys | `Docs/Architecture/HINTS_AND_TOOLTIPS.md` |
| The shared element types and gestures (`LongHoverGesture`, `AnchoredPopupLayoutMath`) | `Docs/Architecture/SHARED_UI.md` |
| The stats overlay | `Docs/PROFILING.md` ("The overlay") |
| Profile transfer views, cache cleanup | `Docs/Architecture/PROFILE_TRANSFER.md`, `Docs/Architecture/LEVEL_BROWSER.md` |
