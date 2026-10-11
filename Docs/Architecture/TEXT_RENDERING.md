# Text rendering: the `UniTextWorld` pool and `TextComposeJob`

Split out of `Assets/Code/GamePlayer/Providers/CLAUDE.md`, which keeps the summary and links here.

Why the glyph atlas warm-up exists at all is `Docs/Other/GLYPH_WARM_JUSTIFICATION.md`; the frame
state the pool reads is `FRAME_SIMULATION.md`.

## `TextsProvider` vs `TextCharacterCache` - easy to conflate

- `TextsProvider` renders per-frame `TextObject` instances (pool sized `FrameCapacities.Texts`),
  driven every `Simulate`.
- `TextCharacterCache` is the font **glyph atlas warm-up cache** (keyed by `FontResourceId`), driven
  directly by `LevelPlayer` at construction/`ClearLevel` - not part of the per-frame pipeline. It
  reads the level's own `LevelHints.FontCharacters` and never computes anything: an absent or empty
  set means "warm nothing for this font", and text renders identically without it.

## The buffers

- **`TextsProvider` holds two `PagedBufferManaged<char>`** (`Shared.Collections`), one slot per pool
  index, slot length `ValueRules.MaxGameString`: `_source` is what the author typed, `_output` is what
  is drawn. They cannot be one buffer - the per-frame string operations are lossy, so composing in
  place would consume the source the next frame still reads. **Paged is load bearing**:
  `UniTextBase.SetText(char[], start, length)` *retains* the array, so a flat buffer reallocated on
  growth would leave every live `UniTextWorld` reading a dropped one.
- **A string is copied only when a slot changes hands or its text version changes**
  (`_slotOwners`/`_slotVersions` against `LevelState.Texts`, copied in at the top of every `Apply`) -
  a settled frame copies nothing, and so does retyping a string into the same characters, since a
  version is that entry's content hash. `BuildInstancesJob` writes only the owning `ObjectId` into
  `TextInstancesFrameGroup.TextObjectIds`; a job cannot touch a managed string.
- **A third buffer holds the appearing masks** (slot `TextRules.MaxAppearingMask`), refreshed by the
  same trigger - the mask is a string, so it cannot live on the unmanaged `TextInstance` and rides in
  `TextsGroup`'s entry beside the text.
- An inactive object's slot is blanked by `TextsProvider.Update` reading `GlobalActiveMasks` itself
  (`SHAPE_RENDERING.md`, "Visibility, orphans and the collider mapping"); Colliders Only hides level
  texts through `TextsProvider.HideLevelTexts`.

## `TextComposeJob`

`TextComposeJob` (`IJobParallelFor`, Burst) turns each `_source` slot into its `_output` slot and
reports the drawn length - an *output*, since a fill operation shortens the text. It applies
**appearing then fillment**, and both predicates are asked about the ORIGINAL index and length, so
moving the fill can never reshuffle which characters are masked.

- **It walks CHARACTERS while both counts count CODE UNITS**, and the split is deliberate: a
  surrogate pair is decided by its LEAD unit's index and written whole (`SurrogateUtils`), so no
  effect can emit half a character - but `keep`/`hidden` stay a fraction of the code-unit length,
  because re-basing them would change what an authored 0.5 shows. A new `TextFillDirection` or
  `TextAppearingMode` inherits that guarantee for free, since the predicates never see the
  continuation unit.
- **The same walk runs over the MASK**, so a hidden character costs one whole mask character and an
  astral mask works; that is also the one path that can make the output LONGER than the source, which
  is why the writes are bounded by `Output.SlotLength`. Combining marks are still split -
  `Docs/Issues/PRE_RELEASE_STRUCTURAL_ANALYSIS.md` §7 prices that out.
- **Its per-character random draws (`RandomTracks.Object_TextAppearingOrder`/`Glyph`) are keyed at
  `FrameRules.NoFrame`** - deliberately no frame at all, not the playhead - which is what makes the
  hidden set a property of the object, so raising the value resolves the text instead of reshuffling
  it every frame. `GetShake` is the engine's one deliberately frame-dependent draw; this is the
  opposite case. The `RandomSource` reaches the job through `TextFrameData`, because only
  `BuildInstancesJob` can compute an effective layer.
- **Scheduled and completed inside `Apply`, and that placement is a requirement**: UniText retains
  the output pages and meshes them later in the frame, so the next frame's job must not start first.
  Never move it into `LateUpdate` or defer it past `Apply`.
