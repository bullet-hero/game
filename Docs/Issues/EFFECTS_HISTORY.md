# EFFECTS_FIXES

> **Status:** investigated 2026-08-13 and mostly built; the items still outstanding are named
> inside. Device-scoped - every number here is one Adreno 618 phone.

Record of the 2026-08-13 investigation into a device-level GPU failure caused by the VFX effect
pipeline, written so the remaining items can be picked up without redoing the diagnosis. Companion
to `SHADER_HISTORY.md`, which covers the shape/render side of the same performance work.

Device under test: Xiaomi sweet (Redmi Note 10 Pro), Adreno 618, Android, Vulkan, Unity 6.
Everything below was measured on that device unless stated otherwise.

## 1. The failure

Reproduced by opening the game and starting any level (menu Play or the in-editor Play - the editor
was not involved). A few frames after the player avatar appeared, the log went:

```
IOCTL_KGSL_GPU_COMMAND failed  errno 71 (EPROTO)      <- the driver refuses a submission
IOCTL_KGSL_GPU_COMMAND failed  errno 35 (EDEADLK)     <- recovery loop it never leaves
kgsl_sharedmem_gpumem_alloc    errno 12 (ENOMEM)      <- allocations start failing
std::bad_alloc                                        <- process dies
```

The visible crash was a null-ish dereference inside `vk::OnscreenSwapChain::AcquireNextImage`. That
is **not** the bug: register state proved it indexes a `fixed_array<VkSemaphore_T*, 2>` with
`0xFFFFFFFF` (fault address − x8 = 0x7FFFFFFF8 = 0xFFFFFFFF × 8, x2 = 0xFFFFFFFF), i.e. Unity's own
error handling after `AcquireNextImage` already failed. Chasing the swapchain is a dead end - the
first `errno 71` is where the failure actually starts.

## 2. Root cause

`EffectCoreState.render` was pushed into the graph as an exposed bool. In
`UniversalVFX_World.vfx` / `UniversalVFX_Local.vfx` that parameter is wired into
`m_InputSlots[0]` of a `SetAttribute` block with `attribute: alive`, inside `VFXBasicInitialize` -
so the graph literally computes `alive = Render`. Pushing `false` makes every particle spawn dead
while `VFXSpawnerConstantRate` keeps spawning them, and this driver answers that with the sequence
above.

Only one effect in the whole avatar pushed it: the Damage effect (`render: 0` in
`Assets/Settings/Game/AvatarSettings.asset`), plus `AvatarData` marking `Index_Render` dirty every
frame. That is how a single bool killed the device.

**Do not re-read this as an activation-slot problem** - that was an intermediate misreading. The
block's `m_ActivationSlot` is a separate slot and is unconnected. Only `Loop` sits in a real
activation slot (see Open risks).

## 3. Fixes that landed

| Where | What |
|---|---|
| `GamePlayer/Utils/EffectMath.cs` (`GetEffectCore`) | `Render` and `IsLocal` removed from the override mask - neither is a graph property. Long comment there records why. |
| `GamePlayer/Providers/EffectsProvider.cs` | `SyncRender` mirrors the authored flag onto the pool slot's enabled bit instead of into the graph; hidden slots are skipped by the push and simulate paths. Originally routed through the pool's own `Enable`/`Disable`, which turned out to be a distinct operation - see section 8, item 1. |
| `Services/Shared/Avatars/AvatarData.cs` | Both `Index_Render` dirty bits dropped; `SetRun` still writes the flag per frame and `SyncRender` reads it. |
| `GamePlayer/Tests/EffectCoreOverrideMaskTests.cs` (new) | Pins the invariant: `Render`/`IsLocal` never enter the mask, `Loop` still does. |

Not rendering is now a state of the **pool slot**, which costs no spawn, no simulation, no property
push and no draw - strictly cheaper than the flag ever was. `Disable` clears the slot's `ObjectId`,
so a slot coming back takes the identity branch and re-pushes everything.

Verified on device: level start plus movement/dash/damage, no `errno`, effects play.

## 4. Real bugs found along the way (all fixed, all independent of the hang)

These were each a genuine defect that the investigation surfaced. They are listed so nobody
"rediscovers" them.

1. **`_effectIndexes` was never assigned** (`EffectsProvider`). Allocated, resized, disposed and
   read - never written. Both halves were wrong in opposite directions: a slot wanting asset index 1
   re-assigned `visualEffectAsset` on *every* identity/version change (each assignment tears the
   graph down and reallocates its GPU buffers, so it never converged), while a slot wanting index 0
   compared 0 against 0 and never got an asset at all. Fixed with an `AssetIndexUnknown = -1`
   sentinel written at creation and a real write on swap.
2. **`VelocitySpeed` declared as `Vector2` against a 4-byte `float` field.** `EffectProperties
   .GetData<Vector2>` reinterprets raw bytes at a registered offset, so it read the float plus
   whatever followed it (`Angle_A`). Fixed in `Core/Utils/EffectGameStatic.cs`; pinned by
   `GamePlayer/Tests/EffectPropertyLayoutTests.cs`, which cross-checks the declared type against the
   actual field size at the registered offset. That test must use `UnsafeUtility.SizeOf`, not
   `Marshal.SizeOf` - the latter reports 4 for `bool`.
3. **Curves, gradients and textures were re-pushed every frame.** `EffectUpdateMasks` means "which
   properties are OVERRIDDEN", not "which CHANGED", so a static effect re-pushed them forever, and
   `SetAnimationCurve`/`SetGradient` bake their argument into GPU memory on *every* call. Fixed with
   `IsGpuResource`, which excludes the three from the per-frame path only - content can only change
   through `EffectControlData.StateVersion`, which already re-pushes everything via the identity
   branch. This one alone was measured to exhaust GPU memory in ~4 seconds and is the likeliest
   cause of some earlier, differently-shaped device failures.
4. **Backward scrub cost grew with the playhead, not with the distance moved.** Every move backwards
   replays from zero, so a catch-up could queue thousands of `Simulate` steps. `EffectTimeData
   .MaxStepsPerSegment` (10) now bounds it. **The cap shortens the EXACT ZONE, never the step
   size** - the first attempt coarsened the tail's `StepDeltaTime` and broke
   `Backward_TailIsAlwaysExactStep` / `Backward_LongDistance_TailStillExact`. It is **not** a no-op
   at the shipped defaults, which is what the first version of this note and the comment in the file
   both claimed: `EffectsGraphicsSettings` ships `Fixed 50` + `MaxScrubTime 0.5`, so the budget it
   replaced was 25, not 10, and the exact zone of a backward scrub goes from 0.5s down to 0.2s. A
   knowing visual trade, corrected in both places rather than argued away.
5. **`GraphicsSettings.Effects.Render` was a dead setting** - nothing applied it. `SettingsApplier
   .UpdateGraphics` now drives `LevelPlayer.EffectsActive` → `EffectsProvider.Render`.
6. **Undrawable shape data reached the draw call.** `RenderShapeInstancesChunkJob.IsDrawable` skips
   slots with a non-finite matrix or an unresolved material/mesh id - same class of device kill on
   the shape path, kept as a guard even though shapes turned out innocent here.

## 5. Hypotheses ruled out by measurement - do not re-test these

**Scope:** everything below was measured on the device named at the top of this file - Xiaomi sweet
(Redmi Note 10 Pro), Adreno 618, Android, Vulkan, Unity 6 - and every bullet is ruled out AGAINST
THE HANG, which is the failure they were tested on. None of them says anything about steady-state
GPU cost; section 5a is what happens when the scope moves. Where a bullet's own scope differs, it
says so on its own line.

- **Swappy / frame pacing, Graphics Jobs.** Disabling them removed the *crash* but not the hang.
- **`#if DEBUG` avatar re-apply** (`EditorAvatarService`). A release build behaved identically.
- **Particle capacity.** 32768 → 512 changed nothing. **Ruled out AGAINST THE HANG, and only that** -
  it did not stop the driver dying, because what killed it was the `alive` wiring above. It says
  nothing about steady-state GPU cost, which nothing here was measuring, and on 2026-09-03 lowering
  capacity is what **fixed** a saturated-GPU problem on the same subsystem (§5a). The bullet stands;
  its scope is the point.
- **Number of `Simulate` dispatches.** Collapsing a whole frame into one dispatch killed the device
  exactly the same as the real ~45.
- **Manual stepping vs. Unity's own clock.** Lifting `pause` and letting the native update drive the
  graphs failed too, so it was never about `Simulate` as a mechanism.
- **Type mismatches between the property table and the graph.** A YAML audit of the `.vfx` against
  `EffectGameStatic` found 51 exposed parameters, 50 declared, **0 mismatches** (the extra is
  `GravityConstant`, which nothing pushes). `Color`/`SetVector4` specifically was clean.
- **NaN/Inf values, or out-of-range curve/gradient lengths.** Instrumented every push; none found.
- **Shapes / the renderer refactor.** A per-frame validator stayed silent, and launching from the
  menu (no editor involved) failed identically.
- **The in-game editor.** Same failure from a plain Play session.

One run on an intermediate rung came out clean where an identical rerun failed, so **single clean
runs prove nothing here** - repeat 3-4 times before concluding.

## 5a. 2026-09-03 - a different failure on the same subsystem

Not a crash this time: the game runs, and a heavy weathergirl scene simply pins the GPU. Recorded
here because it reuses section 5's list and one line of it was nearly read as a refutation.

**Measured** (Snapdragon realtime capture, 63 477 samples): GPU utilization **99.96%**, `% Shaders
Busy` **94.19%**, and the shader time splits **86.86% compute** against 5.88% fragment and 7.27%
vertex. Bandwidth idle (`GPU % Bus Busy` 6.63%, `% Stalled on System Memory` 0.28%), overdraw ~2x,
and the CPU side almost absent (`PostLateUpdate.VFXUpdate` 1.04 ms, simulation 3.72 ms) while the
main thread sat 102 ms in `Gfx.WaitForPresentOnGfxThread`. So: neither fill, nor draw, nor CPU.

**The author's observation is what located it**: the load is identical WHILE PAUSED. `Construct`
sets `effect.pause = true`, so pause stops the update pass - but not the automatic bounds pass
(`boundsMode: 2`) nor the sort (`needsOwnSort: 1`), both of which run per frame per instance over
capacity. With `m_CullingFlags: 0` (`CullNone`, "always recompute bounds and simulate") nothing was
ever skipped, visible or not. The graph editor had raised exactly that warning and it had been
silenced - `m_UIIgnoredErrors` still carries `CullingFlagAlwaysSimulate`.

**Changed**: `m_CullingFlags` 0 → 3 (`CullDefault`) and `capacity` 32 768 → 1024 in both graphs,
`EffectRules.Core.ParticleCount_Max` 32 768 → 1024 to match. Corpus never came close to either
ceiling (weathergirl's heaviest effect asks 500, volcano's 130, the default is 10).

**Status: CONFIRMED on device - capacity is what fixed it.** The lag is gone. Credit it to
`capacity`, which is the number the author verified; culling shipped in the same build and its own
contribution was never separated out, so treat that one as still unmeasured rather than as proven
alongside.

**The lesson is about section 5, not about effects.** "Particle capacity - 32 768 → 512 changed
nothing" was true, and it still is, and it very nearly stopped the change that worked. A hypothesis
is only ever ruled out against the FAILURE IT WAS TESTED ON: capacity did not stop a driver being
killed by the `alive` wiring, and that says nothing whatever about steady-state throughput. When a
line in this section is about to veto a change, check what section 1 of the investigation that wrote
it was actually describing.

## 5b. 2026-09-09 - every graph imported EMPTY, and no particle was drawn anywhere

Not a device failure and not content: the game simply drew no particles at all, in the Editor and in
every build made from that Library, avatar effects included.

**Measured.** `VisualEffectAsset.GetExposedProperties` answered **0** and `GetEvents` **0** for
`UniversalVFX_Local.vfx` and `UniversalVFX_World.vfx` - and for the four `Art/VisualEffects/Test`
graphs and the VFX Graph package's OWN templates, which is what proved it was the import artifact
rather than anything the author wrote. `LoadAllAssetsAtPath` returned **one** sub-asset per file
where a compiled graph carries six. The `.vfx` on disk were untouched and perfect: 51
`m_ExposedName` entries, `m_Exposed: 1` on every one of them, the two files differing only in
`m_Space` and node positions.

**The symptom in the console is `EffectMath.GetSupportedMask`** - exactly 51 warnings, one per
property, "not exposed by graph UniversalVFX_World under that type - skipped, and never applied".
That message was written for a table/graph mismatch and it named a real one, so it reads as a
content bug; here every property was missing, which no edit can produce. **51 of 51 means the
artifact, not the table.** `EffectsProvider` then cached that empty mask per asset
(`_assetSupportBuilt`), so nothing was pushed for the rest of the session, and with no `OnPlay`
event on the asset at all nothing spawned either.

**The fix is a reimport** - `AssetDatabase.ImportAsset(path, ForceUpdate)` restored 51 properties,
2 events and 6 sub-assets on both graphs, with no source change and no setting touched. A plain
`ForceUpdate` is enough; `ForceSynchronousImport` makes no difference, so **the import-worker
process is NOT the culprit** (tested on `Test/SimpleVFX.vfx`, which came back with its events and
sub-assets under both).

**What produced the empty artifacts in the first place is not recoverable from the logs** - the
Editor log for this project had already been taken over by a second Unity instance. Both known
candidates stay open: the 6000.6 upgrade (2026-09-03) reimporting everything before the VFX editor
half could compile, and a build/platform round trip on 2026-09-08. It cost a day precisely because
nothing reports it - no import error, no console entry, and both `EffectGraphCapacityTests` and
`EffectGraphDefaultTextureTests` read the `.vfx` as TEXT and therefore pass against a perfect file
while the game loads an empty asset.

**`EffectGraphCompiledTests` is the canary** (`GamePlayer.Tests`): it asks the COMPILED asset what
it exposes and fails when that set is empty or misses anything `EffectGameStatic` pushes. It is the
only test in the project that can see this class of failure. **If particles vanish everywhere at
once, run it before reading a single line of effect code.**

## 6. Method that actually worked (rebuild it if this recurs)

Two throwaway mechanisms, both since removed, both cheap to reinstate:

1. **A stage ladder** read once per session from `<persistentDataPath>/vfx_debug.txt`, gating
   `EffectsProvider.Apply`: 0 = effects never enabled, 1 = enabled + transforms only, 2 = + property
   pushes, 3 = + one collapsed `Simulate`, 4 = full, 5 = native update instead of manual stepping.
   One build answers five questions.
2. **A push limit** - a second number in the same file, stopping `EffectMath.SetEffect` above a
   property index, which makes the pushed set bisectable. Six runs narrow 50 properties to one; here
   it took two (limit 0 clean, limit 1 broken → property index 0).

Both were static and read once, so **force-stop the app between runs**
(`adb shell am force-stop com.vertoker.BulletHero`) and confirm the echoed values in the log -
editing the file under a live process changes nothing.

A per-frame counter dump (asset swaps, identity refreshes, reinits, simulate steps, curve/gradient/
texture sets, active slot count) was what proved items 1 and 3 of section 4. Report per frame with a
budget, not aggregated: the device died ~25 frames in, and a 60-frame window printed nothing.

## 7. Open risks and follow-ups

- **`Loop` was the same shape of bomb. Defused, never fired.** It drove `VFXSpawnerConstantRate`'s
  real `m_ActivationSlot`, which is more invasive than the `SetBool` that caused section 1, and the
  repeat was never reproduced on device - the avatar leaves `Loop` at its default, so nothing ever
  authored `false` where it could. It is now gated by NUMBERS instead: both activations are constant
  `true` and the branch is on the rate and the count. See `ONESHOT_SPAWN_FIXES` below.
- **`IsLocal` is a dead parameter inside the graphs.** It selects *which asset* the slot runs
  (`EffectsProvider.GetAssetIndex`, world vs local are two files); the exposed parameter of that name
  is connected to nothing in either. Harmless now that it is not pushed, but it should probably stop
  being exposed at all.
- **The WORLD graph is out of scope for levels, and that closes an old defect by scoping rather
  than by fixing it** (author's call, restated 2026-09-06). `EffectObjectCore` carries no
  world/local field at all, so `EffectCoreState.isLocal` never leaves its default and no authored
  content can reach `UniversalVFX_World.vfx`; that asset is for debug work and the game's own
  in-world effects. What it cannot do is survive a REPLAY: `RenderEffectTransformsJob` writes a
  slot's transform once per frame and `Playback` runs every `Simulate` step of the window under it,
  so a moving world-space effect emits its whole history from its current position. That is what
  `Assets/Code/TODO.md`'s "transform compatibility, I think in backward it brokes" always was. It
  applies to every replay path, not only a backward scrub, and the fix would be a historical
  transform per step - which the frame state does not carry. Not owed by anybody while the path
  stays the game's own.
  **The scoping did NOT close it for levels, which is section 9's subject**: the LOCAL graph had two
  World-marked input slots, and a mismatched slot is converted against the same once-per-frame
  transform, so the replay defect reached authored content through the local asset. Fixed 2026-09-22
  in the graph.
- **`EffectUpdateMasks` still means "overridden", not "changed".** After the fix it re-pushes a
  handful of plain floats per frame for nothing (`StartVelocityMin`/`Max`, GPU resources excluded by
  `GpuResourceMask`). Cheap, but it is the wrong semantics and it is what made item 3 above fatal.
- **The `.vfx`-vs-table type audit should become an editor check.** It was a one-off script; the
  layout test covers the C# side only, and nothing checks the C# table against the graph.
  `EffectMath.GetSupportedMask` now logs every mismatch once per asset at runtime, which narrows the
  gap but is not the same as catching it at author time.
- **Unrelated but surfaced here:** the settings dropdowns reset on load (`Services/Shared/Utils/
  SettingsValues.cs`), which then writes the reset values back into `settings.json`.

## 8. The efficiency pass that followed

The fixes above were about survival; this pass was about the 100-200 simultaneous effects the engine
targets. Measured shape of the per-frame cost at 200 slots before it: ~0.03-0.08 ms of pure
bookkeeping (0.2-0.5% of a 16.6 ms frame) - i.e. the survival fixes were already a net win, and the
only real regression they introduced was the first item here.

1. **An authored `Render` flag cost two `Reinit`s, a full property re-push and a replay from zero,
   every frame it changed.** `Disable` cleared the slot's `ObjectId` and `Enable` called `Reinit`, so
   hiding a slot and handing it to another object were the same operation - and a strobe is ordinary
   authored content. Split into `AcquireSlot`/`ReleaseSlot` (identity + clock reset, the pool's own
   count changing) versus `SetSlotVisible` (the enabled bit and nothing else). A paused, disabled
   graph stands exactly where it was left, so a returning slot needs no rewind; the frames it missed
   are caught up by the ordinary forward walk. `RenderEffectSimulateJob` now leaves a hidden slot's
   `TimeData` alone, which is what keeps the graph and `CurrentTime` in step across the gap.
2. **Nothing bounded a frame's total `Simulate` count.** `MaxStepsPerSegment` bounds one segment and
   `MaxSegments` bounds the segments, but a slot still queues up to ~42 steps and the pool multiplies
   that by the active count - ~8400 compute dispatches in one frame at 200 effects on a level start
   or a backward scrub. Skipping the excess is not available (`CurrentTime` has already moved, so an
   unplayed command desyncs the graph permanently), so `EffectCommandBuffer` **compresses** instead:
   one factor for the whole frame, each segment keeping its DURATION and losing only step count.
   `MaxStepsPerFrame` is 256; the real floor is `MaxSegments` per slot, since a segment cannot go
   below one step and merging across a segment boundary would move a stop event.
3. **`EffectProperties` is ~800 bytes and `NativeArray`'s indexer returns it by value.** Reading
   `Core_Render` per slot copied the whole struct - 160 KB a frame at 200 effects for 200 bits. It is
   mirrored into its own `EffectInstancesFrameGroup.EffectRenders` array, and the remaining reads go
   through a `ref` (`GetPropertiesRef`).
4. **`HasEffect` was asked per property per push.** The answer depends on the ASSET alone and the
   game ships two, so `EffectMath.GetSupportedMask` builds one mask per asset, cached in
   `EffectsProvider`, and every push path intersects with it. `SetEffect`/`ResetEffect` are now pure
   writes. `_masks` stores the EFFECTIVE mask (what was really pushed), so the curve/gradient pool
   can never see a return without a matching get.
5. **`IsGpuResource` was a table lookup per dirty bit** - replaced by the constant `GpuResourceMask`,
   applied to the whole mask before it is tested, so the common static effect skips the loop outright.
6. **`VisualEffect.enabled` was read three times per slot per frame** - the provider owns that state,
   so it keeps it (`_enabled`), and the jobs read the same array.
7. **`math.round` rounds half to EVEN, which is not what compression wanted.** `Compress` scaled the
   step count with it, so the result depended on the count's parity - 10 steps at 0.25 gave 2
   (x0.2) while 14 at the same factor gave 4 (x0.286). Replaced by an explicit
   `floor(x + 0.5f)`. Worth remembering beyond this file: `math.round` is `roundeven`, not the
   half-up rounding the name suggests, everywhere in `Unity.Mathematics`.
7. **`EffectTimeData.SetSettings` was dead code with consequences.** The effect framerate and scrub
   window reached the pool once, at construction, so changing either in the options screen did
   nothing until restart - and the SDK calls that pair the main lever for keeping heavy levels
   playable on phones. `EffectsProvider.SetSettings` → `LevelPlayer.ApplyGraphicsSettings` →
   `SettingsApplier.UpdateGraphics`. `ClearOverrides` was dead with no consequences and is gone.

Not attempted, and deliberately: **one graph driving every effect**. It is the only thing that would
lift the 200-draw-call/200-dispatch floor, and it is incompatible with what this engine asks of an
effect - arbitrary time scrubbing, per-instance parameters, two asset variants, graph-internal
predefined parameters, and backward simulation.

---

# CIRCLE_EMITTER_FIXES

Record of the 2026-08-19 pass over the circle emitter, found while comparing an imported Afterbeat
level (`weathergirl`, workshop `3781241588`, 71 emitters) against a screen capture of the source
game. The clouds in it are built out of wide flat half-discs of large particles; ours drew thin
round arcs turned roughly ninety degrees. Three independent defects, only one of them in the
converter.

## 1. The graph's arc started at +Y and swept clockwise

`PositionCircle.GetSource` (VFX Graph package) is
`float3 finalPos = float3(sinTheta, cosTheta, 0.0f) * rNorm;` - θ = 0 is **+Y** and rising θ moves
toward +X, i.e. clockwise. Every other convention in reach, this project's own included, measures an
angle counter-clockwise from **+X**; Afterbeat's editor draws its emitter arc that way too
(`EditorEmptyRendering.cs:444-449`, `cos/sin` from zero). So an authored 180° arc came out as the
right half-disc instead of the upper one.

The fix is a reflection, not a rotation - the sweep direction is mirrored, and no rotation alone
produces a mirror. Both graphs now hold `angles.z = -90` with a negated X scale on the circle's own
transform, which turns `(sinθ, cosθ)` into `(cosθ, sinθ)`:

```
S = (-A, 1, 1):   S·(R·sinθ, R·cosθ) = (-A·R·sinθ, R·cosθ)
Rz(-90): (u, v) → (v, -u)            = (R·cosθ, A·R·sinθ)
```

which is also where the ellipse comes from - `A` is the new `Aspect`.

## 2. `Thickness` was read as absolute while the model defines it as normalized

The circle's `PositionShape` block sat on `positionMode: ThicknessAbsolute`, and
`CalculateVolumeFactor` divides `thickness / radius` in that mode. `EffectShapeCircle.Thickness` is
documented and validated as `[0, 1]`, 0 an outline and 1 a full disc - so on any emitter with a
radius above 1, "full disc" drew a thin ring instead. Both graphs are on `ThicknessRelative` now.

Neither graph change is visible on content authored before them: the three effects in
`AvatarSettings.asset` all use `arc = 2π` (a full turn has no phase) and `radius = 0.5` with
`thickness = 1` (absolute `1` over radius `0.5` already saturated to a full disc).

## 3. A circle emitter can be an ellipse, and now says so

`EffectShapeCircle.Aspect` is the vertical semi-axis as a **multiple** of `Radius`. A ratio rather
than a second radius on purpose: the neutral value is 1, so a level written before the property
existed reads back as the circle it was, and the same holds for the Unity-serialized state that
shares this slot. An absolute second radius would default to 1 as well and quietly turn every
non-unit-radius ring into an ellipse.

**It costs no new property index.** `EffectShapeState` is a bag of generic slots reused per shape
variant, and `height` was Cone-only, so a Circle's `Aspect` and a Cone's `Height` now share it and
push the same exposed parameter - renamed `ConeHeight` → `ShapeHeight` to say so, exactly like
`ShapeArc` which three shapes already share. That matters beyond tidiness: `RandomTracks.Effect` is
computed from `EffectGameStatic.Index_*`, so inserting an index would reshuffle the random draws of
effect fields in every level authored before the change. The one thing the shared slot demands is
that both SDK defaults agree, since the override mask compares one float against one default -
pinned by `Core`'s `EffectShapeStateSlotTests` and `GamePlayer`'s `EffectShapeHeightSlotTests`.

## 4. The Afterbeat side

`shape.radius` is never assigned over there, so it keeps the particle prefab's own value (Unity's
default of one) and `shape.scale` multiplies it per axis - their gizmo restates it verbatim
(`EditorEmptyRendering.cs:423-425`). The authored scale IS the pair of semi-axes; the importer used
to write `max(x, y) / 2`, which was both round and half the size. It now writes `Radius = x`,
`Aspect = y / x`.

Found alongside: the effect signature that keys `ABIdMap.ToEffectId` named every emitter parameter
except **the spawn volume**, so two emitters differing only in the size particles spawn inside
collapsed onto one shared `EffectData`. The signature is now `"v2"` and describes the whole
`IEffectShape`.

## 5. The other emitter shapes, checked for the same phase

`ShapeArc` is shared by Circle, Cone and Torus (all three blocks link it), so the convention had to
hold for all three, not just the one the Afterbeat clouds used.

- **Torus - already right, nothing changed.** `PositionTorus` builds
  `finalDir = (cosφ·t.x, sinφ·t.x, t.z)`, and the graph's own transform flattens Z with
  `scale = (1, 1, 0)`. So φ = 0 is +X and rising φ walks toward +Y: counter-clockwise from +X,
  exactly the target.
- **Cone - wrong phase, and a Z-rotation cannot fix it.** `PositionCone` computes
  `pos = (sinθ, cosθ)` and then swizzles `finalPos.xzy`, so the arc's two components land in X and
  **Z** with the height in Y. The graph's `scale = (0-flattening on Z)` therefore destroys the
  `cos` half before any rotation runs - `Matrix4x4.SetTRS` is `T·R·S`, scale first - leaving
  `X = sinθ`. Consequences: θ = 0 sits in the MIDDLE of the fan rather than at its +X edge, and a
  sub-turn arc sweeps the right half and comes back, traversing the fan twice instead of once.
  The fix is to keep the other component alive instead of rotating: `scale = (0, 1, 1)` with
  `angles = (0, 90, 0)`, which zeroes `sinθ`, and `Ry(90)` then carries the surviving `cosθ` into X.
  Result `X = cosθ·r`, `Y = h`, `Z = 0` - +X at θ = 0, sweeping toward −X, the same rotational sense
  as the other two.
- **Box and Line have no angular convention at all.** The box is axis-aligned and its `Size` is read
  straight off `EffectShapeRectangle`; the line is two authored `Vector2`s, so its direction is the
  author's own and there is nothing to align it to.

**The circle's mirrored scale is safe.** `scale.x = -Aspect` gives the transform a negative
determinant, so the `direction` attribute `PositionShape` writes under `applyOrientation: Direction`
comes out flipped. Nothing consumes it: the only blocks in either graph are `SetAttribute`,
`AttributeFromCurve` and one `Orient` in mode 0 (face camera plane), and velocity comes from
authored `StartVelocity`/`velocity` rather than from the spawn normal. Worth re-checking if a
"velocity along direction" block is ever added.

---

# ONESHOT_SPAWN_FIXES

Record of the 2026-09-11 pass over non-looping effects. Reported as **"with `Loop` off the colour
gradient stops working"**. It did not: the gradient is an `AttributeFromCurve` in the output context
driven by a particle's own age against its own lifetime, and a one-shot's particles have a lifetime
like any other. What `Loop` changed was the POPULATION, by a factor of the average lifetime.

## 1. What the graph was wired to do

Both `Assets/Art/VisualEffects/UniversalVFX_Local.vfx` and `UniversalVFX_World.vfx` - the same graph
twice, so everything below is done twice.

```
             Loop ──────────────────────────► VFXSpawnerConstantRate.Activation
               └── LogicalNot ──────────────► VFXSpawnerBurst.Activation

     ParticleCount ──┬────────────────────► VFXSpawnerConstantRate.Rate      (particles / second)
                     └────────────────────► VFXSpawnerBurst.Count            (particles, once)
```

**One** spawner context (`Spawn system`, `loopCount: 0`, `loopDuration: 0`) holds **both** spawner
blocks and feeds **one** `VFXBasicInitialize`, which is where `SetAttribute lifetime` lives. So `Loop`
decided only WHICH spawner ran and reached nothing else. The burst is `repeat: 0`,
`spawnMode: Constant`, `delayMode: 0` - one batch, no delay.

## 2. `ParticleCount` meant two different things

As a burst `Count` it is a population: N particles, N alive. As a constant `Rate` it is not - the
population settles at `Rate × lifetime`. Turning `Loop` off therefore divided what was on screen by
the average lifetime in seconds. At the shipped defaults (`ParticleCount` 10, `LifetimeBounds` 3..3)
that is 30 particles becoming 10, which is most of the effect.

**The fix taken is (b): the burst was made to match the loop**, not the other way round. `Rate` stays
`ParticleCount`; `Count` became `ParticleCount × (LifetimeBounds.x + LifetimeBounds.y) × 0.5`. Both
modes now put the same number of particles on screen, no authored content moved, and the field's
documentation was corrected instead - **`EffectObjectCore.ParticleCount` is a spawn RATE**, which is
what the Afterbeat converter had already been assuming in both directions
(`ABObjectExporter` writes it into `ev[4] spawnRatePerSecond`, `ABObjectImporter.ToParticleCount`
reads it back).

The honest alternative (a) - make the loop obey the old wording, `Rate = ParticleCount / lifetime` -
was rejected because it gives every looping effect in every existing level `1/lifetime` as many
particles as it has today. It stays available while the game has no players; taking it means moving
the capacity hint in the same change.

**What nothing bounds is the PRODUCT.** `ParticleCount_Max` caps a rate, `LimitHints.Effects` counts
emitters rather than particles, and the graph's `capacity` (1024, equal to `ParticleCount_Max` by
decision rather than by arithmetic) clamps the population silently. A legal rate with a long lifetime
asks for more than the runtime holds.

## 3. The activation links were switched per frame

`Loop` drove a spawner ACTIVATION slot, which is structurally more invasive than the per-frame
`SetBool` that produced section 1's ENOMEM on an Adreno 618. It was never reproduced - nothing ever
authored `Loop = false` where it could fire - and it is now unreachable: **both activations are
constant `true`, and the gate is arithmetic.**

- `VFXSpawnerConstantRate.Rate` ← `Branch(Loop, ParticleCount, 0)`
- `VFXSpawnerBurst.Count` ← `Branch(Loop, 0, ParticleCount × LifetimeAverage)`

A rate of zero spawns nothing and a burst of zero spawns nothing, so this is equivalent to the
activation links without touching a slot VFX Graph treats as structural. The `LogicalNot` is gone.

## 4. Past its own lifetime a one-shot draws nothing, and that is correct

`EffectTimeData.GetReplayStart` returns `LocalTime` (not `LocalTime - window`) for a non-looping
effect older than `LifetimeMax`, so the replay covers nothing and the graph comes back empty. A
one-batch emitter really has nothing left. The consequence to know while scrubbing: an effect parked
more than `LifetimeBounds.y` seconds after its object's start is invisible, with nothing saying why.
Behaviour deliberately unchanged.

## 5. A burst crosses its gradient as one cloud

Every particle in a batch is born on the same frame, so they all cross the colour and alpha curves
together and the whole cloud goes out at once. That is inherent to one batch, not a defect -
`LifetimeBounds` is the only control over it, and the shipped default `3..3` has **zero** spread. A
one-shot that should fade rather than blink needs a real range (`1.5..3`).

## 6. The trap that this pass walked into

**Copy-pasting nodes from one graph into the other renames the parameters.** The rewiring was built
in `UniversalVFX_Local.vfx` and pasted into `UniversalVFX_World.vfx`; VFX Graph refused the name
collision by suffixing, so the World asset gained exposed `Loop 1`, `ParticleCount 1` and
`LifetimeBounds 1`, the branches were wired to THOSE, and the originals were left driving nothing
(`m_Nodes: []`). The game pushes by name through `Shader.PropertyToID`, so in that state `Loop` and
`ParticleCount` never reached the spawners at all and sat at the graph's own defaults.

Nothing reported it. `EffectGraphCompiledTests` asked only that every pushed property IS exposed,
which a graph with three extra parameters still satisfies - it passed on the broken asset. Found by
reading the YAML, fixed in the graph by rewiring the branches onto the originals and deleting the
three copies; both assets now link the same `Loop`/`ParticleCount`/`LifetimeBounds` nodes they always
had. Two checks were added for exactly this shape: `CompiledGraph_ExposesNothingElse` (the exposed
set carries nothing the game does not push, `IsLocal` and `GravityConstant` named as the whole
exception) and `EveryExposedParameter_DrivesSomething` (no pushed parameter is left driving nothing).

## 7. What is pinned so it cannot regress silently

`EffectGraphSpawnerTests` reads both `.vfx` as text - like `EffectGraphCapacityTests`, it is about
what the author wired rather than what the importer produced - and asserts:

- exactly one spawner context, holding exactly one `VFXSpawnerConstantRate` and one `VFXSpawnerBurst`;
- that context feeds the Initialize carrying `SetAttribute lifetime` (what makes "a one-shot has a
  lifetime" true, and the invariant a future graph edit could break with no code changing);
- neither spawner's activation slot is linked to anything (the ENOMEM guard);
- no exposed parameter is orphaned, and none is exposed that the game does not push.

---

# EFFECT_SPACE_FIXES

> **Status:** diagnosed and fixed 2026-09-22. Measured in the Editor (Windows, Unity 6000.6.0f1),
> not on a device - nothing here is performance.

The defect section 7 above said could not reach a level. It could, through the LOCAL graph, and the
symptom was the one the author reported: an effect whose object animates its rotation drew a curved
trail while playing and a straight jet after a step backwards, on the same frame.

## 1. What was wrong

`UniversalVFX_Local.vfx` carried **two input slots marked World** (`m_Space: 1`) while its particle
system is Local (`VFXDataParticle.m_Space: 0`):

| Slot | Block | Context |
|---|---|---|
| `_Velocity` | `SetAttribute velocity`, composition Overwrite | `VFXBasicUpdate` |
| `arcTorus` | `PositionShape` | `VFXBasicInitialize` |

VFX Graph converts a spaceable input whose space differs from the system's
(`VFXModel.ConvertSpace`, package 17.6.0), and for a Local system that conversion is a
multiplication by the component's **live `worldToLocal`**. Both operands are CPU-evaluable, so the
product is folded into one uniform in `graphValues` - it never appears in the Init kernel at all -
and it is resampled **once per `VisualEffect` update, not once per `Simulate` step**
(`Documentation~/ComponentAPI.md` states every queued command is processed in the next update, which
happens after `LateUpdate`).

That is the whole bug. The pool writes a slot's transform once per frame
(`RenderEffectTransformsJob`) and then issues every step of a replay window under it
(`EffectCommandBuffer.Playback`), so the same span of history came out differently depending only on
how its steps were spread across frames.

## 2. The measurement that isolated it

Two probes, one particle each (`ParticleCount` 2/s at a 0.5 s step), velocity pinned to `(4, 0)`,
one `Simulate` step, differing only in the rotation the step ran under:

| Probe | Local position | World position |
|---|---|---|
| emitted at rot 0 | (2.000, 0.000) | (2.000, 0.000) |
| emitted at rot 90 | (0.000, -2.000) | **(2.000, 0.000)** |

The jet ignored the object's rotation entirely: both particles flew the same WORLD direction, and
the local coordinate counter-rotated to match. What looked like "the rotation animates the effect"
was only already-emitted particles being dragged by their own object's transform - which is why
rotating the object by hand, with no simulation running, looked correct and "fixed" the picture (a
manual edit also triggers `ForceResimulate`, so what the author saw after it was the replay path).

**Two things about the instrument, both of which produced a wrong answer first.** A probe that
rewrites the transform between `Simulate` calls inside ONE managed call measures nothing - the matrix
uploads once per frame, so every step runs under the last transform and the two paths agree by
construction; each step needs its own `execute_code` call, i.e. its own frame. And
`VFXParticleSystemInfo.bounds` is in the system's own space, not the world's: it does not move when
the transform is rewritten without simulating, which is what proves local STORAGE (the particles ride
the object) and what makes the numbers below comparable across rotations at all.

The contract test, same graph, four cohorts, 0.5 s steps, rotations 0/90/180/270:

| | Local bounds center | Local bounds size |
|---|---|---|
| one step per Unity frame | (-1.000, 1.000) | (2.173, 2.173) |
| all four steps in one frame | (0.000, 5.000) | (0.173, 6.173) |

Two shapes from identical inputs. With both slots space-less the same pair reads (5.000, 0.000) /
(6.173, 0.173) **on both paths, to the digit**.

## 3. The fix

Both slots' space set to `None` (`m_Space: -1`). A `None` slot is used as-is in the system's own
space (`VFXModel.ConvertSpace` returns the input untouched), so no transform enters the simulation
and the graph's only remaining use of the matrix is bounds reduction in the Update kernel.

What changed in behaviour, and both halves are the point:

- **Emission now follows the object.** A rotated effect emits in its own rotated direction; before,
  the direction was world-fixed. Content that rotates a non-Point emitter shape (Circle, Line, Cone,
  Torus) will therefore look different - and correct.
- **Replay equals playback.** Verified in the real pipeline on a one-effect level (frame 309,
  rotation 234 degrees): continuous playback gave local bounds (4.67, 4.01) / (9.39, 8.10) at
  `LocalTime` 4.323, a backward scrub to the same frame gave (4.63, 4.14) / (9.31, 8.38) at 4.317.
  The residual is the replay's coarse cohorts, not the transform.

`EffectGraphSpaceTests` pins it: the local graph may carry **no** World-marked slot. The world graph
is deliberately not checked - it has Local-marked slots of its own, that mirror conversion is
allowed there, and nothing replays it.

## 4. What this leaves standing

- **The local graph still has 10 Local-marked slots.** In a Local system they convert to nothing
  (`srcSpace == dstSpace`), so they are inert - but flipping that system to World would turn every
  one of them into a live conversion. The system's space and its slots' spaces are one decision.
- **`ParticleCount` is a rate and capacity clamps silently.** The level that surfaced this asks for
  `1000/s x 3 s = 3000` live particles from a graph holding `capacity: 1024`, so its cloud is not
  what was authored. Predictable rather than wrong (author's call, 2026-09-22), and unrelated to the
  space defect: it affects both paths identically.
- **No Unity issue covers the timing half.** That a World-marked slot resolves against the live
  transform is documented (`Documentation~/Systems.md`, `Properties.md`); that the matrix is sampled
  once per update rather than once per `Simulate` step is documented nowhere, and
  `VisualEffect.Simulate`'s own page does not mention the transform at all.

## 5. The linear force was applied per STEP, not per second

Same asset, same week, same class of defect - found 2026-09-22 right after the one above, on a test
level whose effect animates nothing and only sets `lfrc`.

The Update context accumulates the particle's velocity in `StartVelocity`, and the expression it
overwrote it with was:

```
StartVelocity = LinearForce + (StartVelocity + deltaTime * (GravityConstant * StartGravityModifier))
```

Gravity is integrated; **`LinearForce` is not**. It was added once per `Simulate` step with no
`deltaTime`, so the authored vector was an acceleration per STEP rather than per second, and three
things followed from that one missing multiply:

- **The number meant 50x what it says.** At the shipped effect rate (`eff.fps_fixed` 50) a force of
  `(0.19, 0.29)` accelerated like `(9.5, 14.5)` per second.
- **It moved with a graphics setting.** Changing the effect rate 50 -> 60 Hz changed the force by
  20%, in a value the level format calls constant.
- **It broke replay the same way the space defect did.** A replay's head step is coarse (0.08 s
  against the real 0.02 s), so the same span of history took a quarter of the steps and got a
  quarter of the force.

Measured with one particle, zero start velocity, `LinearForce = (1, 0)`, the same 1.0 s of simulated
time at four step sizes. `F * dt * n(n+1)/2` is what "added once per step" predicts; `0.5 * a * t^2`
is what an acceleration would give:

| steps | before | per-step model | after | Euler expectation `0.5*a*t^2*(1+1/n)` |
|---|---|---|---|---|
| 4 x 0.25 | 2.500 | 2.500 | 0.6250 | 0.6250 |
| 8 x 0.125 | 4.500 | 4.500 | 0.5625 | 0.5625 |
| 10 x 0.10 | 5.500 | 5.500 | 0.5500 | 0.5500 |
| 50 x 0.02 | (bounds unreadable) | 25.500 | 0.5100 | 0.5100 |

**The fix moved the force inside the existing deltaTime multiply** - three links, no new nodes:

```
StartVelocity = StartVelocity + deltaTime * (LinearForce + GravityConstant * StartGravityModifier)
```

Step-size independent for a constant force, because the sum of `deltaTime` over a window is the
window, whatever the steps were. Verified in the real pipeline on the one-effect test level, frame
236: continuous playback `LocalTime` 3.117, alive 48, bounds center (10.698, 0.809), size (20.628,
1.863); a backward jump from frame 260 and one from frame 520 both give `LocalTime` 3.100, alive 45,
center (10.624, 0.818), size (20.497, 1.823). The residual is the `LocalTime` difference itself
(position goes as `t^2`) and the cohort granularity, and it no longer depends on how far the jump was.

**Authored content changes meaning**: a `lfrc` written before this is ~50x too strong now, so the
levels that used one have to be re-tuned. No migration (rule 11), and the field's own documentation
already called it an acceleration - the graph was the thing that disagreed.

**Nothing pins this yet.** The check that would catch it is a runtime one - simulate the same span at
two step sizes and compare - and that needs a PlayMode test assembly, which is the author's to create
(rule 5). `EffectGraphSpaceTests` only covers the space half.

**What was checked and is correct:** `StartGravityModifier` (integrated with `deltaTime`),
`LinearVelocity` and `VelocitySpeed` (velocities, added rather than integrated), `OrbitalVelocity`
(analytic in `age`). `LinearForce` was the only field integrating without time.

## 6. An effect the camera could not see never simulated

Reported as "the effect works in the editor but is missing in the game, while the avatar's own
effects are fine" - a shape of report that points at the level and is not about the level at all.

`UniversalVFX_Local.vfx` shipped with `m_CullingFlags: 3` (`VFXCullingFlags.CullDefault` =
`CullSimulation | CullBoundsUpdate`), so Unity skips both the simulation and the bounds update of an
instance no camera sees. The pool drives every instance by hand, so those `Simulate` calls are simply
dropped, and the effect does not merely stop drawing - it never has a particle at all. The bounds
make it self-sustaining: they are computed FROM the particles, so an emitter that has spawned nothing
stays a point, and a point off screen stays culled.

Measured in the game on the reporting level, frame 10750: camera at y 39.95 with orthographic size 10
(visible band y 30 to 50), emitter at (-0.80, 23.55), viewport y **-0.320**,
`GeometryUtility.TestPlanesAABB` false, `VisualEffect.culled` true. 50 `Simulate` steps issued in that
state left `aliveParticleCount` at 0; moving the same instance to the camera's own position flipped
`culled` to false and the particles appeared. The editor never showed it because the editor's viewport
camera was looking straight at the emitter.

**The content was not wrong.** That effect emits upward-right at 2.7-3.2 units per second with a 3 s
lifetime, so its particles cross into the visible band on their own - which is what it looks like in
the editor. With `m_CullingFlags: 0` (`CullNone`) the same frame now reports `culled` false and 16
particles alive, and by frame 10820 the cloud spans y 25.66 to 47.07 with `isVisible` true.

**The trade is GPU work for determinism**, and it is taken knowingly: an in-frame effect now
simulates while off screen. The pool already hides every slot the FRAME does not carry
(`SetEffectsActive`), so what is paid for is effects alive on the timeline and outside the camera -
and what is bought is that a level plays the same wherever it is watched from, which is the same
promise sections 4 and 5 are about. A device that cannot afford it lowers `FrameStepBudget`, which is
a setting; this is not. **Only the LOCAL graph changed** - `UniversalVFX_World.vfx` keeps
`CullDefault`, since nothing replays it and it is the game's own.

`EffectGraphSpaceTests.Graph_NeverCullsItsSimulation` pins the flag.

**Later (2026-10-02) `UniversalVFX_World.vfx` went to `CullNone` too**, by the author's decision: the
game already decides visibility itself (`SetEffectsActive`), so VFX Graph's own camera cull on the
World graph was a second, uncoordinated cull with nothing to add. The same test now covers both
graphs.
