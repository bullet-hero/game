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
