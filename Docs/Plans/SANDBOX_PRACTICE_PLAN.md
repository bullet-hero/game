# Sandbox practice tools

**Goal.** The sandbox becomes a place to PRACTISE a pattern, not only to see one: a wave can be
repeated exactly, each preset's count and speed can be tuned, attacks can be queued into a loop, the
arena can be frozen and stepped, the player sees their own input, an endless Survival mode ramps up
on its own, and what the player chose and achieved there survives a restart.

Written 2026-10-03 from a review of `Services.Sandbox` and `Services.Shared/Arena` at gv 1.1.0.
Nothing here has been started.

## Context

Read first: root `AGENTS.md`, `Assets/Code/Services/Sandbox/AGENTS.md`,
`Assets/Code/Services/Shared/Arena/AGENTS.md`, and the player-facing page
`DocsPublic/en/docs/1_game/13_sandbox.md`. The sandbox was built by
`Docs/Plans/TUTORIAL_SANDBOX_PLAN_COMPLETED.md`.

What exists today and what this plan leans on:

| What | Where | Fact this plan relies on |
|---|---|---|
| Firing a wave | `SandboxArenaService.Fire(kind, pace)` | Builds an `ArenaAttackContext(camera, avatarOffset, freeCount, NextSeed())` and calls `IArenaAttack.Emit`. A wave is fully determined by kind + seed + avatar offset + camera + pace. |
| Wave randomness | `ArenaAttackContext.Seed` / `CreateRandom()` | Each wave draws from `Unity.Mathematics.Random(seed)` - NOT the level's addressed hash. Re-emitting with the same context reproduces the same wave. |
| Pace | `SandboxArenaService.PacedSpawner` | Scales a hazard's velocity and angular velocity and divides its life by the same factor: same path, other speed. Works for every preset, so it IS a per-preset speed knob. |
| Pacing | `ArenaAttackDirector` (pure, tested by `ArenaAttackDirectorTests`) | Gap is fixed at construction; `SetWaveGap` rebuilds the director, and a fresh director is "born ready" (fires at once). |
| Hazard clock | `SandboxArenaService.Tick` | `deltaTime = PlayerTime.DeltaTime * TimeScale * rampModifier`; the avatar moves on unscaled `PlayerTime`. |
| Hits and deaths | `GameCycleService.GameDamage` / `GameDeath` (`Services.Shared`) | No `GameDamage` at all while `LifeCount == 0` (Immortal). |
| Input | `ControlService.ActiveDevice()`, `TryGetSample(device, out ControlSample)` | `ControlSample` has `Mode`, `Absolute`, `Delta`, `Direction`, `DashPressed`, `Valid`. |
| Panel | `SandboxView` + `Assets/UI Toolkit/UXML/Sandbox/SandboxScreen.uxml` + `SandboxStyle.uss` | Five tabs as elements; every control is found by name in the constructor and wired in `InitializeImpl`; sliders read back in `ShowImpl`. |
| Settings save | `SandboxView.SaveSettingsAsync` | `FileLoaderService.DebounceSave(PersistentData, FileNames.SettingsFileName, ...)` then `GameData.SettingsChanged()`. |
| Statistics | `StatisticsService.AddTutorialCompletion` (`Services.Root`) | Pattern for a global counter: mutate `Global.<group>`, `_store.MarkGlobalDirty()`, `FlushAsync().Forget()`. |

### Corrections to the review this plan came from

- **Persisting sandbox settings and adding statistics IS a model bump.** `UserSettings` and
  `GameStatistics` are versioned root domains (`[ModelGeneration(..., V2_SimplifyEntrance)]`), and
  gv 1.1.0, which carries V2, is tagged. Rule 11 applies: Phase B below is the whole procedure.
- **"Show the real hitbox" is dropped.** The avatar's ring already sits on the real hitbox
  (`Docs/Issues/AVATAR_HUD_HISTORY.md`), and Colliders Only is game-screen-only by the author's
  decision (`GameCollidersOnlyService` header).
- **Per-device tutorial hints are dropped** - they exist (`SandboxView.StepBodyKey`, keys
  `sandbox_tutorial_{move,dash}_body-{mouse,gamepad,gyro,touch}`).

### Order and independence

Phase A changes no file format and can ship in any build. Phase B is the one model bump and must
land in ONE generation for both domains. Phase C is three features too large for this file; each
gets its own plan before any code.

Every new UI string goes through the `localization-sync` skill and `Assets/Addressables/AGENTS.md`
(read it first): keys are added to `DocsPublic/game/en.yaml`, `ru.yaml` and `zh.yaml`
(`zh-glossary.md` for terms), then imported. Every user-visible change ends with the matching edit to
`DocsPublic/{en,ru,zh}/docs/1_game/13_sandbox.md` (`DocsPublic/AGENTS.md` governs those pages). No em
dash and no en dash anywhere, root Rule 3.

## Files

Modified:

- `Assets/Code/Services/Sandbox/Services/SandboxArenaService.cs`
- `Assets/Code/Services/Sandbox/Views/SandboxView.cs`
- `Assets/Code/Services/Sandbox/SandboxScope.cs` (only if a new service is registered)
- `Assets/Code/Services/Sandbox/AGENTS.md`
- `Assets/Code/Services/Shared/Arena/ArenaAttackDirector.cs`
- `Assets/Code/Services/Shared/Arena/AGENTS.md`
- `Assets/Code/Services/Shared/Tests/ArenaAttackDirectorTests.cs`
- `Assets/UI Toolkit/UXML/Sandbox/SandboxScreen.uxml`, `Assets/UI Toolkit/UXML/Sandbox/SandboxStyle.uss`
- `DocsPublic/game/{en,ru,zh}.yaml`, `DocsPublic/{en,ru,zh}/docs/1_game/13_sandbox.md`
- Phase B: `Assets/Plugins/BH.SDK/Models/UserSettings.cs`,
  `Assets/Plugins/BH.SDK/Models/Statistics/GameStatistics.cs`,
  `Assets/Plugins/BH.SDK/Models/Names.cs`, `Assets/Plugins/BH.SDK/Versions/ModelGenerations.cs`,
  `Assets/Code/Services/Root/Services/StatisticsService.cs`,
  `DocsPublic/{en,ru,zh}/docs/1_game/10_statistics.md`, `Assets/Plugins/BH.SDK/CHANGELOG.md` is NOT
  touched here (the `changelog` skill writes it at release).

Created:

- `Assets/Code/Services/Shared/Arena/ArenaWaveRecord.cs`
- `Assets/Code/Services/Shared/Arena/ArenaAttackQueue.cs`
- `Assets/Code/Services/Shared/Arena/SurvivalRamp.cs`
- `Assets/Code/Services/Shared/Tests/ArenaAttackQueueTests.cs`
- `Assets/Code/Services/Shared/Tests/SurvivalRampTests.cs`
- `Assets/Code/Services/Sandbox/Services/SandboxPracticeService.cs`
- Phase B: `Assets/Plugins/BH.SDK/Models/SettingGroups/SandboxSettings.cs`,
  `Assets/Plugins/BH.SDK/Models/Statistics/SandboxStatistics.cs`,
  `Assets/Plugins/BH.SDK/Versions/V2/UserSettingsV2.cs`,
  `Assets/Plugins/BH.SDK/Versions/V2/GameStatisticsV2.cs`,
  `Assets/Plugins/BH.SDK/Versions/V2/Migrations/UserSettingsV2ToV3.cs`,
  `Assets/Plugins/BH.SDK/Versions/V2/Migrations/GameStatisticsV2ToV3.cs`

New tests go into existing assemblies (`Services.Shared.Tests` via `Assets/Code/Services/Shared/Tests/`,
`BH.SDK.Tests`); no `.asmdef` is created (Rule 5). Every test carries `[Author]` and both `[Category]`s
(`Docs/AgentRules/tests.md`, Rule 8) - copy them from `ArenaAttackDirectorTests`.

## Phase A - no format change

### A1. Repeat the last wave

1. Create `ArenaWaveRecord` (`Services.Shared/Arena`, `readonly struct`): `ArenaAttackKind Kind`,
   `uint Seed`, `float2 AvatarOffset`, `float Pace`, plus `bool IsSet`. No `UnityEngine`.
2. In `SandboxArenaService.Fire`, after a wave is actually emitted (both branches), store
   `LastWave = new ArenaWaveRecord(kind, context.Seed, avatar, pace)`. Expose
   `public ArenaWaveRecord LastWave { get; private set; }`.
3. Add `public bool Repeat()`: returns false when `!LastWave.IsSet` or `!IsRunning`; otherwise runs
   the same body as `Fire` but with `LastWave.Seed` and `LastWave.AvatarOffset` instead of
   `NextSeed()` and the live avatar offset, and the CURRENT camera. Extract the shared body into a
   private `Emit(kind, seed, avatarOffset, pace)` so `Fire` and `Repeat` cannot drift; `Repeat` does
   not overwrite `LastWave`.
4. Auto-fired waves (director) and tutorial waves also go through `Fire`, so they are repeatable too.
   That is intended.
5. UI: a button `sandbox-attacks-repeat` on the Attacks page, after the attack grid; disabled
   (`SetEnabled(false)`) until `LastWave.IsSet`, refreshed after every fire and in `ShowImpl`.
   Keybinding: none in this plan.
6. Key `sandbox_attacks_repeat` ("Repeat last wave").

Check: fire Aimed, step aside, press Repeat - the shots fly at the spot the avatar stood at the
first time, with the identical spread.

### A2. Per-preset speed and count

1. Speed: a `float[] _presetPace` of `ArenaAttacks.Count` in `SandboxArenaService`, default 1.
   `Emit` multiplies the requested pace by `_presetPace[(int)kind]` before choosing between the
   direct and the paced spawner. Public `GetPresetPace(kind)` / `SetPresetPace(kind, value)`, value
   clamped to `[0.25, 2]` (the existing speed slider's range).
2. Count: only Volley, Rain and Aimed have a count (`ArenaSettings.volleyCount/rainCount/aimedCount`).
   Add `SetPresetCount(kind, int)` that copies `ArenaSettings` into a private session copy (add a
   `public ArenaSettings Clone() => (ArenaSettings)MemberwiseClone();` to `ArenaSettings` - every field
   is a value type or `Color`), writes the count, and rebuilds `_attacks = ArenaAttacks.Create(copy)`.
   Clamp so the rebuilt attack's `MaxHazardsPerWave <= _settings.maxHazards`; read it back from the
   rebuilt table and lower the count until it fits. The menu keeps calling `Create(settings)` with the
   serialized settings and never sees the copy.
3. UI: on the Attacks page, a foldout `sandbox-attacks-tuning` (closed by default) with one row per
   preset: label = the preset's existing button text key, a speed slider
   (`sandbox-tune-<slug>-speed`, 0.25-2), and for the three counted presets an int slider
   (`sandbox-tune-<slug>-count`, 1 to the clamp from step 2). A `sandbox-tune-reset` button restores
   paces to 1 and counts to the serialized values. Slugs as in the attack button names
   (`volley`, `rain`, `aimed`, `bloom`, `sweep`, `closing-ring`).
4. Placement per `Docs/AgentRules/ui-toolkit.md` (read before editing the `.uxml`); copy the existing gap slider's
   markup and classes (`slider1 sandbox-grow`, the readout label).
5. Keys: `sandbox_attacks_tuning`, `sandbox_attacks_tuning_speed`, `sandbox_attacks_tuning_count`,
   `sandbox_attacks_tuning_reset`.

Check: Rain count 12, fire Rain - twelve drops; Volley speed 0.5 - the volley crosses in twice the
time; the menu background afterwards is unchanged.

### A3. Attack queue (combo loop)

1. Create `ArenaAttackQueue` (`Services.Shared/Arena`, pure, no `UnityEngine`):
   `const int Capacity = 8`; `bool TryAdd(ArenaAttackKind)`; `void Clear()`; `int Count`;
   `ArenaAttackKind this[int]`; `bool Advance(float deltaTime, int liveHazards, int maxConcurrent,
   float gap, out ArenaAttackKind kind)` - same gating as `ArenaAttackDirector.Advance` (hard cap on
   live hazards, then the gap, born ready), but returns the entries in order and wraps to 0 after the
   last. Empty queue never fires. `Reset()` rewinds to entry 0 and makes it ready.
2. Tests `ArenaAttackQueueTests`: order and wrap; empty never fires; cap blocks; gap respected;
   `TryAdd` false past `Capacity`.
3. `SandboxArenaService`: own one `ArenaAttackQueue Queue`, and a `bool QueuePlaying`. In `Tick`,
   when `QueuePlaying` and not `Auto`, advance the queue with `deltaTime`, `_field.Live`,
   `_settings.maxConcurrentHazards`, `WaveGapSeconds` and `Fire` what it returns. `Auto` and
   `QueuePlaying` are mutually exclusive: setting one clears the other (the view mirrors it).
4. UI on the Attacks page: a toggle `sandbox-attacks-record` ("Add to queue"). While on, an attack
   button appends to the queue instead of firing. Below it a row `sandbox-attacks-queue` showing the
   entries as small chips (rebuilt on change, like `_stepList`), a `sandbox-attacks-queue-play` toggle
   and a `sandbox-attacks-queue-clear` button.
5. Keys: `sandbox_attacks_record`, `sandbox_attacks_queue_play`, `sandbox_attacks_queue_clear`,
   `sandbox_attacks_queue_empty`.

### A4. Freeze and step

The pause stops the avatar too, which is useless for studying a pattern; this freezes the HAZARDS
only, like `TimeScale` does.

1. `SandboxArenaService`: `public bool Frozen { get; set; }` and `public void StepFrame()` that adds
   `1f / Framerate` to a private `_pendingStep` while `Frozen`.
2. In `Tick`, when `Frozen`, the hazard delta is `_pendingStep` (then zeroed) instead of the scaled
   `PlayerTime` delta; the director, the queue and Survival (A6) are not advanced while frozen.
   `PlayerTime` and the avatar are untouched.
3. A death while frozen: `GameDeath` unfreezes (`Frozen = false`) before the ramp starts, or the
   respawn ramp would wait on a stopped arena forever. Verify by reading `StepRamp`: it measures real
   time, so it does run; the unfreeze is so the player is not left in a frozen arena after respawn.
4. UI on the Game page: toggle `sandbox-game-freeze`, button `sandbox-game-step` (enabled only while
   frozen). Keybinding: none in this plan.
5. Keys `sandbox_game_freeze`, `sandbox_game_step`.

### A5. Input visualizer

1. On the Controls page, under the device label, an element `sandbox-input` holding a circle
   `sandbox-input-pad` (fixed square, rounded) with a dot `sandbox-input-dot`, and a pill
   `sandbox-input-dash`. `picking-mode="Ignore"` on all of them.
2. In `SandboxView.Tick`, only when the Controls page is the shown page: read
   `_controls.ActiveDevice()`; if it has a value and `TryGetSample` returns a `Valid` sample, place
   the dot at `Direction` (clamped to the unit circle) as `style.left/top` percentages of the pad,
   and toggle class `sandbox-input-dash--on` from `DashPressed`. Otherwise centre the dot and hide the
   pill's on-state.
3. `Direction` is what every mode resolves to; if reading it shows a zero vector while steering in
   Absolute mode, STOP and report - the plan assumed `Direction` is filled for every mode.
4. Key `sandbox_controls_input` (section caption).

### A6. Survival mode

1. Create `SurvivalRamp` (`Services.Shared/Arena`, pure): constants `StepSeconds = 30f`,
   `GapFactorPerStep = 0.9f`, `MinGapFactor = 0.4f`, `SpeedPerStep = 0.1f`, `MaxSpeed = 1.6f`;
   `public void Reset()`, `public void Advance(float seconds)`, `public float Elapsed`,
   `public float GapFactor` (`max(MinGapFactor, pow(GapFactorPerStep, floor(Elapsed / StepSeconds)))`),
   `public float SpeedFactor` (`min(MaxSpeed, 1 + SpeedPerStep * floor(Elapsed / StepSeconds))`).
   Steps, not a curve, so the player feels each rise.
2. Tests `SurvivalRampTests`: factors at 0, 29.9, 30, 300 s; floors and ceilings hold.
3. `ArenaAttackDirector`: add `public void SetMinGap(float seconds)` that changes `_minGap` WITHOUT
   resetting `_sinceLast` (so a ramp step never fires an extra wave). Add a test for that to
   `ArenaAttackDirectorTests`.
4. Create `SandboxPracticeService` (`Services.Sandbox/Services`, `ITickable, IStartable, IDisposable`,
   registered in `SandboxScope` next to the other services): owns the session counters and Survival.
   - Counters, always on: `Hits` (from `GameDamage`), `SecondsSinceHit` (reset on a hit and on
     respawn), `BestSecondsWithoutHit`. Advanced by unscaled `PlayerTime.DeltaTime`, not while paused.
   - `StartSurvival()`: refuses when `Lives == 0` (Immortal raises no damage, so Survival could never
     end); otherwise `Clear()`s the arena, `SetLives(current)` to refill, turns `Auto` on, resets the
     ramp, `Running = true`.
   - While running: each tick advances the ramp, sets the director gap to
     `WaveGapSeconds * GapFactor` via `SetMinGap` (expose it through a new
     `SandboxArenaService.SetDirectorGap(float)` that does not touch `WaveGapSeconds`), and sets
     `TimeScale` to `SpeedFactor` - remember the player's own `TimeScale` and restore it on stop.
   - `GameDeath` ends the run: `Running = false`, `Auto` back to what it was, the result
     (`Elapsed`) becomes `LastSurvivalSeconds` and, if larger, `BestSurvivalSeconds` (session only
     until Phase B). Raise `SurvivalEnded` (UniRx `Subject<float>`, root conventions).
   - Survival and the tutorial are exclusive: `StartSurvival` calls `SandboxTutorialService.Stop()`
     when its `Running` is true, and `SandboxView.StartTutorial` / `SelectStep` stop Survival first.
5. UI on the Game page: a block `sandbox-survival` with a start/stop button
   `sandbox-survival-toggle`, labels `sandbox-survival-time`, `sandbox-survival-best`. While running,
   the panel folds (`SetPanelOpen(false, true)`) and a small top-centre readout
   `sandbox-practice-card` (same placement and `picking-mode` Ignore as `sandbox-tutorial-card`)
   shows the running time and hits. The counters (`Hits`, best without hit) are on the Game page at
   all times.
6. Keys: `sandbox_survival_title`, `sandbox_survival_start`, `sandbox_survival_stop`,
   `sandbox_survival_best`, `sandbox_survival_immortal` (why it is disabled),
   `sandbox_practice_hits`, `sandbox_practice_best-streak`. Times formatted as `m:ss`.

### A7. Docs for Phase A

1. `DocsPublic/{en,ru,zh}/docs/1_game/13_sandbox.md`: Repeat, tuning, queue, freeze/step, input
   view, Survival (including the Immortal note, beside the existing warning). Numbers that a constant
   owns (`SurvivalRamp.*`) go into `DocsPublic/values.yaml` and are referenced, not typed
   (`DocsPublic/AGENTS.md`, rule 5).
2. `Assets/Code/Services/Sandbox/AGENTS.md`: `SandboxPracticeService`, the freeze/pause difference,
   Survival vs tutorial exclusivity, why Repeat keeps the recorded avatar offset.
3. `Assets/Code/Services/Shared/Arena/AGENTS.md`: `ArenaWaveRecord`, `ArenaAttackQueue`,
   `SurvivalRamp`, `SetMinGap`.

## Phase B - one model bump: remember the sandbox

**Before starting:** read `Docs/VERSION-BUMP.md`, section "`mg` - the model format's generation",
and `Assets/Plugins/BH.SDK/Versions/README.md`. Check `ModelGenerations.Current`: if it is still
`V2_SimplifyEntrance` (shipped in gv 1.1.0), take 3. If another plan already took a newer generation,
check whether a release carrying it is tagged (`git tag`); if NOT, both domains may join that
generation (the "unshipped generation may take another domain" paragraph) - ask the author before
doing so, as was done for `LevelMeta`. If it IS shipped, take `Current + 1`.

Both domains go into the SAME generation in this phase.

### B1. `UserSettings.Sandbox`

1. `SettingGroups/SandboxSettings.cs`, `[GenerateModel]`, pattern of `InterfaceSettings`: `Lives`
   (int, default `SandboxArenaService.DefaultLives` value 3 - the SDK cannot reference the client,
   so add `SandboxRules.DefaultLives` in the SDK's rules and make the client constant point at it),
   `TimeScale` (float, 1), `WaveGapSeconds` (float, 1.3 - match `ArenaSettings.waveGapSeconds`),
   `Auto` (bool, false), `Bot` (bool, false), `PresetPaces` (float[6] of 1, or six named floats -
   read `Docs/NAMING.md`: SINGLE class, full words). Rule attributes clamping each to the UI ranges
   used in Phase A.
2. `UserSettings`: property `Sandbox` with `[RuleNotNull]`, `[JsonProperty(Names.Sandbox)]`; key
   constants in `Names.cs` (`"sandbox"` and the group's keys), Rule 10.
3. Bump per `VERSION-BUMP.md` steps 1-5: snapshot `Versions/V2/UserSettingsV2.cs` (copy the live
   type as it was, without `Sandbox`, carrying generation 2), migrator `UserSettingsV2ToV3` that
   copies every group across and sets `Sandbox = new SandboxSettings()`. Pattern:
   `Versions/V1/Migrations/UserSettingsV1ToV2.cs`.
4. Extend `UserSettingsMigrationTests` (in `BH.SDK.Tests`) with a V2 file migrating to V3.
5. `SandboxArenaService` / `SandboxAvatarService` / `SandboxView` read the group on start and write
   it on change through the existing `SaveSettingsAsync` path (debounced). Counts (A2) stay
   session-only - they live in `ArenaSettings`, which is scene-serialized tuning.

### B2. `GameStatistics.Sandbox`

1. `Statistics/SandboxStatistics.cs`, pattern of `TutorialStatistics` (its header already names "a
   practice mode" as the group that lands beside it): `SurvivalRuns` (int), `BestSurvivalSeconds`
   (float), `BestSurvivalUtc` (DateTime), `BestSecondsWithoutHit` (float).
2. `GameStatistics`: property `Sandbox`; snapshot `Versions/V2/GameStatisticsV2.cs`, migrator
   `GameStatisticsV2ToV3` (pattern: `GameStatisticsV1ToV2.cs`), same generation as B1.
3. `StatisticsService`: `AddSurvivalRun(float seconds)` and `ReportStreak(float seconds)`, both on
   the `AddTutorialCompletion` pattern. `SandboxPracticeService` calls them on `SurvivalEnded` and
   when a streak ends on a hit; it reads the stored best on start instead of starting from zero.
4. Statistics screen: if it lists `Tutorial`, add the sandbox rows the same way (find the consumer
   with a grep for `.Tutorial.Completions`). `DocsPublic/{en,ru,zh}/docs/1_game/10_statistics.md`.
5. Discord presence (`DiscordPresenceComposer`) is not touched.

### B3. Re-bake

`VERSION-BUMP.md` step 6: builtin levels are NOT affected (neither domain is inside a level), the bot
corpus is not affected. Nothing to re-bake; say so in the closing note.

## Phase C - separate plans, not code

Each of these is a system of its own; executing this plan does NOT include them. When this plan is
done, list them to the author as the next candidates. Known constraints, so the next planner starts
ahead:

1. **Attacks as data.** Today a preset is a class (`VolleyAttack` etc.) indexed by `ArenaAttackKind`,
   and the enum is the director's index. A data form (spawn ring/line/point, count, speed, aim,
   spread, size ramp, life) would make attacks moddable and let the menu play them. Constraints: an
   attack owns no motion (`ArenaHazard` entry only), `ArenaAttackTests` pins placement, and if the
   data lives on disk as a new file it is a new domain (no bump) - if it is referenced from
   `UserSettings` or a level, that domain bumps.
2. **A prefab from the level editor as an attack.** "Open in sandbox" from `GameEditor` on a
   `Prefab`, fired like a preset. Constraints: the sandbox level is built empty in code
   (`BuildEmptyLevel`); a prefab placement needs its resources loaded into that level and its
   inframe spawn path is not the hazard pool's; the editor-to-play handoff is
   `EditorPlaybackHandoff` / `Docs/Plans/EDITOR_GAME_ROUND_TRIP_PLAN_COMPLETED.md`.
3. **Replay of the last death.** A ring buffer of the last few seconds of hazard entries and avatar
   positions, replayed on demand. Constraints: hazards are inframe objects re-written every frame
   (`ShapeInstancesGroup.SetInframeColor`, the motion job), and "allocate once, never free" applies to
   the buffer.

## Verification

Tests (Pinpoint, then Pinpoint assemblies - `Docs/TESTING.md`; refresh and wait for the domain reload
before running):

```
run_tests(mode: "EditMode", test_names: ["BH.Services.Shared.Tests.ArenaAttackQueueTests",
  "BH.Services.Shared.Tests.SurvivalRampTests", "BH.Services.Shared.Tests.ArenaAttackDirectorTests",
  "BH.Services.Shared.Tests.ArenaAttackTests", "BH.Services.Shared.Tests.TutorialProgressTests"])
```

After Phase B, the
`VERSION-BUMP.md` "Verify" block in full, plus `UserSettingsMigrationTests`. A total that did not move
after adding tests means a stale assembly; a total of 0 means a compile error - read
`Library/Bee/tundra.log.json`.

By hand (the author), Sandbox screen from the main menu:

1. Fire Aimed, move, Repeat - same spread at the old spot.
2. Tuning: Rain count 12 and speed 0.5, fire - twelve slow drops; Reset - back to normal; leave to
   the menu - the background arena is unchanged.
3. Queue: record Volley, Ring, Aimed; Play - they loop in order with the gap; Auto turns Play off.
4. Freeze: hazards stop, avatar moves; Step moves hazards one frame; die while frozen - after the
   respawn the arena is not frozen.
5. Controls page: the dot follows mouse, stick, finger and tilt; the dash pill lights on a dash.
6. Survival with 3 lives: waves speed up every 30 s; death ends it, time and best shown; with
   Immortal the start button is disabled with the reason.
7. Phase B: change lives, speed, gap, Auto, Bot, paces; restart the game - they are back. An old
   `settings.json` and statistics file from gv 1.1.0 open without loss. Statistics screen shows the
   survival best.

## Out of scope

- A hitbox overlay or Colliders Only in the sandbox (see Corrections).
- Per-device tutorial texts (already exist).
- A checkpoint step in the tutorial: the sandbox runs with `useCheckpoints: false`; checkpoints are
  taught by the tutorial level, which the author authors.
- Per-preset hazard SIZE: size is shared through `ArenaAttackTuning.HazardSize` and changes the
  collider; not part of this plan.
- Hit attribution per attack kind: a hazard entry does not know its preset.
- Gyro calibration on the input view.
- Keybindings for Repeat / Step / Survival.
- Everything in Phase C.
