# Randomness - addressed, not drawn

Split out of the project's root `CLAUDE.md`, which keeps the summary and links here.

A `RandomMinMax[Step]`/`RandomRect[Step]`/`RandomCircle` value resolves to
`Hash(seed, keyframe frame, effective layer, span start frame, track, channel)` - no generator state,
so the same level plays the same on any device, in any job order (`Shared`'s `HashRandom`, `Core`'s
`RandomSource`/`RandomKey`/`RandomTracks`).

## Boxes and segments

**A value may be a SEGMENT instead of a box.** The `*Lerp` variants (`VectorType.RandomLerp`/
`RandomLerpStep`, `ColorType.RandomLerp`) hold two points, `From` and `To`, and roll ONE number that
every component is read at - so the value travels the straight line between them and never leaves it,
where the `Rect`/`MinMax` siblings roll each component independently and fill the whole box. They are
separate enum members rather than a flag on the box, which costs nothing on the wire and nothing in
the `*KeyState` structs, and they draw from `ChannelX` alone.

**A segment has no smaller end, so it carries no ordering rule**, unlike every box in the format:
ordering `From` against `To` would swap them and make a line that falls as it advances (x up, y down)
unrepresentable - exactly the case a correlated value exists for. That also makes a per-axis pin the
natural gesture: give one axis the same number in both ends and it holds still while the rest roll.
What no variant expresses is PARTIAL correlation - one axis independent while the others share a roll
- and that would need a channel per axis, i.e. a key per axis in the file.

## Channels are frozen

**The existing per-component forms keep the channels they have** (`ChannelX..W`, `ChannelRadius`,
`ChannelAngle`, `CornerStride`), or every level already authored rerolls - that is the one thing this
area may not change. `Color4X4` stays per-CORNER: four corners with one identical segment still draw
four colours, which is what `CornerStride` exists for. `RandomCircle` has no segment sibling (one roll
ties its radius to its angle), and neither does a float or an int - a single component already draws
exactly one number.

## The key and the seed

The key is built from numbers the **author edits in the editor**, never from an `ObjectId`, so a run
is reproduced by reproducing the layout. The layer is the effective one
(`LayerMath.GetGlobalLayer`, parent chain summed - so reparenting rerolls a subtree, same as it moves
it in draw order); two objects sharing an effective layer *and* a start frame therefore draw the same
numbers, which is a documented trade-off, not a bug.

The seed resolves in three tiers - launch override (`LevelPlayerInfo.Seed`), then
`Level.Settings.Seed`, then a freshly generated one; `LevelRules.NullSeed` (0) is "not set" and is the
default everywhere, so an ordinary level still rerolls on every load. VFX Graph effects are seeded the
same way through `VisualEffect.startSeed`.

## How `Core` resolves a value at runtime

Moved here from `Assets/Code/Core/Models/CLAUDE.md`, which keeps the summary.

Every `RandomMinMax[Step]`/`RandomRect[Step]`/`RandomCircle`/`Color*MinMax` in a level resolves to a
number **addressed by what the author typed**, not drawn from a stream. Nothing advances, so order,
threading and frame skipping change nothing:

```
value = HashRandom.Hash(seed, frame, layer, startFrame, track, channel)
```

- **`RandomSource`** (`Core/Models/RandomSource.cs`) is the constant half - `Seed` plus the object's
  **effective** `Layer` (its own plus every ancestor's) and its span's `StartFrame` (`ForObject`), an
  audio track's `AudioLayer` plus its span start (`ForTrack`), or neither for level-global event
  tracks (`Global`). Deliberately **not** `ObjectId`: an id is invisible in the editor and unstable
  across copy/paste, so an author could never reproduce a roll by reproducing the layout. The
  effective layer is what an author reads an object's depth as, so two children of different parents
  differ even when both carry the same local number - and reparenting a subtree rerolls it, which is
  consistent with a reparent moving the whole thing in draw order. The trade-off is real and
  intended - two objects sharing an effective layer *and* a start frame draw the same numbers, which
  one keystroke separates.
  - At runtime it comes from **`Utils/LayerMath.GetGlobalLayer(objectId, id2ParentId, layers)`**, the
    native twin of the managed `IObjectScope` overloads. It walks the **model** chain
    (`LevelState.Ids.Id2ParentId`), not the frame's `ParentFrameIndexes` the way
    `BuildInstancesParentingJob` does, so an ancestor that is not alive this frame still contributes
    and a value cannot change just because a parent scrolled out of frame.
- **`RandomKey`** (`Core/Models/RandomKey.cs`) adds the track and the **keyframe's** frame. A random
  value is drawn once per keyframe and then interpolated like any other keyframe pair, so it reads as
  a value the author placed rather than as per-frame noise. `GetShake` is the deliberate exception.
- **`Utils/RandomTracks.cs`** holds the track ids, banded per family (object / camera /
  post-processing / audio / effect). **Append, never renumber** - a track id is part of what a level
  looks like. The effect band is the one exception, and a deliberate one: it is computed from
  `EffectGameStatic.Index_*` rather than restated, and those constants are grouped for readability
  and may be renumbered by the author (`Index_ParticleMesh` was inserted at 3, next to
  `Index_ParticleCount`, shifting everything after it). That reshuffles the random values of effect
  resource fields - and only those - in levels authored before the change.
- **`StateValuesExtensions.Get*(in RandomKey)` is the only resolver** - there is no second way to
  turn a tagged value into a number (`RUNTIME_MODEL.md`, "Two parallel data shapes").

### The seed ladder in code

- **Seed resolution has three tiers**, highest first: the launch override (`LevelPlayerInfo.Seed`,
  threaded through `LevelStateBuilder.AddLevel(..., seedOverride)`), the level's own
  `LevelSettings.Seed`, then a freshly generated number. `LevelRules.NullSeed` (0) means "not set" at
  both authored tiers. `SettingsGroup.Set`/`ResolveSeed` own that ladder, and both authored tiers are
  `LevelRules.AssertSeedInput`ed rather than clamped - folding an out-of-range number to 0 would turn
  a pinned run into an unpinned one, which is the failure the ladder exists to prevent. The resolved
  `SettingsGroup.Seed` is never zero.
- **`SettingsGroup.GenerateSeed()` is the only place a seed is DRAWN.** Every "Randomize" button and
  the generated tier alike go through it, so the `[LevelRules.MinValidSeed, MaxValidSeed]` guarantee
  holds in one place instead of at each call site (a second `Random.Range` spelled out inline is how
  one of them ends up able to produce `NullSeed`). It is also the **only** `UnityEngine.Random` call
  left on the playback path, and it runs once per level load. `PlayerService.RegenerateSeed` is the
  editor-only extra caller: it rerolls `LevelState`'s seed **without** touching the model, so it is
  not undoable and a reload resolves the ladder from scratch again.

`Shared`'s `HashRandom` is the hash itself (xxHash32 mixing, stateless, Burst-friendly). It replaced
`FastNoise` white noise, which was a hash underneath but took float coordinates and forced callers to
separate channels by argument position - hence the deleted `Utils/NoiseUtils.cs`.
