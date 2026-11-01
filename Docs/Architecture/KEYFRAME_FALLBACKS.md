# Keyframe fallbacks - empty collections and the zero size

Split out of the project's root `AGENTS.md`, which keeps the summary and links here.
`Docs/Issues/OBJECT_SIZE_DEFAULTS_HISTORY.md` is the record of making `defaults.size` zero.

## An empty keyframe collection is valid, not missing data

An object's `Positions`/`Rotations`/`Scales`/`Sizes`/`AnchorsMin`/`AnchorsMax`/`Pivots` (each a
`NativeListedHashMap<int, ...KeyState>` slice, one per field, on `RectInstancesGroup` etc.) can
legitimately have zero keyframes - that just means the object uses the fallback in
`BH.SDK.defaults` (`defaults.position`, `defaults.size`, …) for that field.

`FrameMath.GetGlobalFloat2`/`GetGlobalFloat`/etc. already implement this
(`if (slice.Length == 0) return fallbackValue;`). **Any other code that reads one of these slices
directly (`TryGetSlice` + `slice[0]`) must apply the same `defaults.xxx` fallback explicitly** instead
of assuming at least one keyframe exists, skipping the object, or throwing on an empty slice.

## `defaults.size` is zero

**It is the one fallback that is not a value an author would recognise.** An object with no size
keyframes has no extent of its own - that is what a `RectObject`, an `EffectObject` and a
`PrefabObject` placement ARE, group nodes with nothing drawn. A type that wants the size it draws at
is given an explicit keyframe at CREATION instead (`GameEditor`'s `SizeSeed` over
`UserSettings.GameEditor.Creation`), because a seed can be deleted by the author and a fallback never
can.

`BH.SDK.TransformDefaults.Size` stays `(1, 1)` and is a different question - the zero state of a
TRANSFORM, which is what the gizmo handles, the collider overlays and `RectTransform2D.Default` ask
for; reading the two as one question is the defect class that split them.

Three consequences, all of them by design:

- a group node **cannot be clicked** in the viewport - its rect is what a click tests, and
  `PickInvisibleAABB` does not rescue it; an effect answers with its particles' bounds instead, see
  `PickObjectsJob`;
- a child anchor-stretched across such a parent gets **no rect either**, since
  `RectTransform2D.Apply` adds `parent.size * (anchorMax - anchorMin)`;
- an effect's particles are **not** scaled by its rect at all (`RectTransform2D.ApplyToNoSize`),
  which is what keeps a zero-sized effect visible.
