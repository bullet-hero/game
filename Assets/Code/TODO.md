- [ ] add full runtime SVG support
- UniversalVFX: all three items here are closed, two by fixes and one by SCOPE. A WORLD-space effect
replays its whole window from ONE transform - the pool writes a slot's transform once per frame
(`RenderEffectTransformsJob`) and `EffectCommandBuffer.Playback` then issues every `Simulate` step
under it, so a backward scrub, an edit's resimulate or a long jump emits from where the effect is NOW
the particles that should trail behind where it was. That is not a level's problem and cannot become
one: `EffectObjectCore` has no world/local field, `EffectCoreState.isLocal` never leaves its default,
and `UniversalVFX_World.vfx` is the GAME's - debug work and the game's own in-world effects. Anything
that starts writing `isLocal = false` inherits the problem, and the fix it would need is a historical
transform per step, which the frame state does not carry.
  **"Local particles are unaffected" was WRONG and cost a day on 2026-09-22.** Local storage only
protects the POSITION. `UniversalVFX_Local.vfx` had two input slots marked World in a Local system
(`_Velocity` on the Update's `SetAttribute velocity`, `arcTorus` on the Initialize's `PositionShape`),
and a mismatched slot is multiplied by the component's live `worldToLocal` - sampled once per effect
update, not once per `Simulate` step. So a level effect whose object rotated emitted a world-fixed
jet, drew a curved trail while playing and a straight one after a scrub. Fixed in the graph (both
slots space-less), pinned by `EffectGraphSpaceTests`, measured in `Docs/Issues/EFFECTS_HISTORY.md`
section `EFFECT_SPACE_FIXES`.
  The other two items under this heading were checked on 2026-09-06 and are done. The seed is
written on an identity change alone (`EffectsProvider.UpdateProperties`, `resetSeedOnPlay` off) and
the replay's head step is quantized, so a backward scrub neither reseeds nor reshuffles - see
`Docs/Issues/EFFECTS_HISTORY.md` and `GamePlayer`'s CLAUDE.md on `EffectTimeData`. The
parameter-push cost was measured in that same efficiency pass: ~0.03-0.08 ms of per-frame
bookkeeping at 200 simultaneous effects, with the GPU-resource properties off the per-frame path.

- rendering is in an acceptable state. The quad era is over: level content is per-shape baked
geometry drawn through exactly two materials (`Unlit2D_Opaque`, `Unlit2D_Transparent`), the 2048
atlas and its 80 texture presets are gone, and the fillrate item that used to sit here - a shape
covering 29.4% of its own quad on average, the rest transparent padding thrown away by `clip()` -
was solved by that rework rather than by anything listed below.
  - [ ] profile on real device (Xcode GPU frame capture / Android GPU Inspector / RenderDoc) - still
not done, and still what any further rendering work has to start from.

- custom SRP: still not worth it - post-processing templates, VFX Graph and UniText integration would
all need reimplementing, and fragment cost is independent of the render path. Only reconsider if
profiling shows a pipeline-level bottleneck URP itself cannot address.

- Integrate useful packages
  - https://github.com/Cysharp/MemoryPack
  - https://github.com/Cysharp/ZLinq
  - https://github.com/Cysharp/ZString
  - https://github.com/Cysharp/MagicOnion
