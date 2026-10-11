# CLAUDE.md - Assets/Code/Services/GameEditor/InspectorAudio

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder index and the assembly-wide conventions. This file is folder-local.


## InspectorAudio/

same shape as `InspectorEffect/`, for `AudioEffects` on a `LevelTrack`:
  `InspectorAudioView` (tab root, `inspector-audio-tab`) + `InspectorAudioEffectGroupView` (generic
  per-effect-type row) + `InspectorAudio/Groups/*` (one per effect: Chorus/Compressor/Distortion/Echo/
  Flange/Highpass/Lowpass/Normalize/ParamEQ/PitchShifter/Reverb). Its own core fields are the usual
  five-touch-point pattern (`inspector-audio-speed` and `inspector-audio-volume` are `Slider`s bounded
  by `AudioRules.Min/MaxSpeed` and `Min/MaxVolume` rather than bare `FloatField`s, so the range is
  visible). **The Volume slider is the track's own fader, NOT its keyframed volume** - that one is
  authored on the Local timeline's Volume track and animates inside whatever this leaves it; the two
  multiply at playback (see the SDK's `LevelTrack.Volume`). Plus two buttons that are not field edits:
  `inspector-audio-span-fit` runs `OpLevelAudioTrackSpanFit` with the clip's length and nothing else,
  and `inspector-audio-span-fit-level` grows the level's `FrameDuration` first (it never shrinks it)
  and then runs the same fit in one undo group; both are disabled without a resolvable clip or at
  `Speed == 0` (a frozen track has no length to fit). Both ask `DangerousActionView` first.
  **Every row here carries a `?` and a reset, and which of the two hint kinds it is decides where
  its key is WRITTEN.** A field's is a `HintTooltipButton` built in C#, so its key is a whole
  literal in the `FieldSpec` beside the field's own min/max/default - `LocalizationKeyAudit` scans
  source for whole literals, and a key composed out of pieces is invisible to it. An effect's is a
  `HintWindowButton` and is authored in `EditorScreen.uxml` instead, because a window resolves
  `_header`/`_body` and never the bare key, and only the UXML scan knows to ask for the pair. **That
  row is authored in the content and REPARENTED onto the Foldout itself**
  (`MoveActionsIntoHeader` + `Style.uss`' `.foldout-actions`), which is the only way to get it
  into the header: a uxml child of `<ui:Foldout>` lands in the CONTENT, and a button placed inside
  the header `Toggle` is fired by that Toggle and would fold the effect instead of opening the hint
  (`HintTooltipButton`'s own header states the rule). Laid over the right end of the 54px header
  band it costs no row, so the fields below keep their full width - and being a sibling of the
  content, both buttons stay reachable while the effect is collapsed. A field's reset writes
  `AudioRules.<Effect>.<Field>_Default`; the effect's writes `new TValue()`, which necessarily
  switches the effect OFF, since `MixLevel_Default` IS `MixLevel_Disabled`.
  `Tests/InspectorAudioSpecsTests` is what keeps each declared default equal to what the SDK
  constructor builds - the arrays are `public static` for exactly that, the views themselves being
  out of EditMode's reach.
