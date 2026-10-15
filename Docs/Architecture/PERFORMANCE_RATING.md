# PERFORMANCE_RATING

How the client computes, stores and shows how heavy a level is to run on this device. The design and
the argument for it are `Docs/Plans/LEVEL_PERFORMANCE_RATING_SPEC.md`; the SDK half (dimensions,
windows, the front, the formula, the stress levels) is the SDK's `Docs/PERFORMANCE_RATING.md`; the
measurements are `Docs/Issues/LEVEL_PERFORMANCE_HISTORY.md`.

## The pieces

| Type | Assembly | Does |
|---|---|---|
| `LevelDemandAnalyzer` | Services.Shared | SDK counts + sampled screen area, reduced to the Pareto front |
| `ScreenAreaMath` | Services.Shared | a shape's clipped share of the camera rect, pure |
| `DeviceProfileService` | Services.Shared | reads `device_profile.json`, picks the profile a score uses, maps settings to `ScoreSettings` |
| `PerformanceText` | Services.Shared | the band and score words every screen shows |
| `LevelDemandSessionService` | Services.Root | measures a level opened without a current demand, in memory |
| `DeviceBenchmarkService` | Services.Root | the stress test |
| `DevicePerformanceSection` | Services.Root (Settings) | the Graphics tab's button and result |

## The level's half

- **Measured at an explicit save only** (`EditorService.TryCaptureSave` with `refreshHints`), on the
  main thread inside the save freeze, into the LIVE meta - so autosave and `SaveMetaAs` carry the last
  measurement forward without measuring again. The time it took is logged
  (`Level demand measured in N ms`); the 20% budget against the save is the history's section 4.
- **The opaque verdicts are `LevelState.ShapeInstances.Shaders`**, the same map the capacity hint
  reads, so `Auto` shapes count where they render.
- **Area is sampled, never integrated**: `PerformanceRules.AreaSamplesPerSecond` frames are built the
  way `AgentFrameProbe` builds them (a second `LevelFrameStateBuilder` beside the live player, sound
  because every build finishes on the main thread). A shape counts when it is live in its pool,
  visible (`ShapeVisibles`, so a Null mesh costs no area) and globally active; inframe objects never
  count. 1 is the camera rect of the device that saved, so a different screen aspect moves the area
  dimensions a little - accepted, the score is advisory.
- **A shape fully inside the camera costs its unit area times `|size.x * size.y|`**; only a shape
  crossing the edge is clipped triangle by triangle. A mesh with no triangles is the unit quad.
- **A level with no current demand is measured on open** (`PlayerService.LevelInitialized`) and kept
  for the session, never written: a player's file is theirs. Only the editor's metadata view reads the
  session copy; the browser and the menu's level page read the file's own demand.

## The device's half

- **`device_profile.json` beside `settings.json`**, its own domain (`ModelDomains.DeviceProfile`), so no
  bump. `ProfileLayout`'s whitelist never names it, so profile transfer and cloud sync leave it behind
  by construction (`BenchmarkMathTests.DeviceProfile_IsNoPartOfAProfileTransfer`).
- **A profile is used only when it is trusted, current and taken on this device**
  (`DeviceProfileService.Choose`: model and GPU name). Otherwise the platform's reference stands in:
  mid Android on mobile, PC elsewhere. A reference not yet measured is null, and a null profile scores
  unknown - never a guess.

## The stress test

- **It needs the one level slot.** `IsRunning` makes the menu background yield
  (`MenuBackgroundService.Selected` reads `None`); any other open level (editor, game, sandbox) makes
  the run refuse with `LevelOpen`. It holds the busy slot for the whole run.
- **The world has to be seen**: the settings screen is `covers-world`, so `DevicePerformanceSection`
  hides it for the run and `WorldCoverService` turns the camera back on by itself.
- **Neutral ground**: native render scale, every pass on, effects every frame, vsync off, no frame cap,
  anti-aliasing off - written into the live settings, never saved, restored with `Pull` and
  `SettingsChanged` at the end.
- **Per point**: the stress level is loaded like the menu arena's (own meta, `MenuBackground` launch
  source, no bot, `noCollision`), warmed, then the median CPU-main (minus present wait) and GPU time
  over the sampled frames; the x value is the analyzer's own reading of that level, so the slope is in
  the units the demand is measured in. A point that overflowed the frame buffers ends its sweep.
- **The R² gate reads the side that rose**: the other side's slope is near zero and its R² is noise.
- **Thermal check**: the transparent-area sweep again, downwards, after everything else ran.
- **Area factors**: the area slope at 0 and `AreaFactorUnits` under each anti-aliasing mode, divided by
  the slope with none.
- **No GPU timing** (some GLES devices): every cost is fitted from the frame interval into the CPU
  side and `GpuTiming` is false.

## Where a score is shown

- Level browser: a dot (`SearchCell.SetMarker`, `browser-performance--*`) and the `Performance`
  filter group (`LevelPerformanceFilter`, Unknown its own bit).
- Menu level page: a row, hidden while unknown.
- Editor metadata: this device, every measured reference, and the three heaviest windows by their
  stored start time.
- Settings: what limits the device and the richest Quick Setup preset at which `new-zero-demo` scores
  below `PerformanceRules.ScoreWarning`; none until that level carries a demand (re-save it).
