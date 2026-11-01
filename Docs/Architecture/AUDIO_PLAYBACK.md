# Audio playback: the `AudioSource` pool and its sync loop

Split out of `Assets/Code/GamePlayer/Providers/AGENTS.md`, which keeps the summary and links here.

The frame state this reads, and the second (real-time) clock the editor's video export drives the
audio half with, are `FRAME_SIMULATION.md`, "Per-frame pipeline". Why a managed decoder was not built
is `Docs/Issues/AUDIO_DECODER_HISTORY.md`.

## A track's volume is a PRODUCT, resolved in `BuildAudioJob`

Its keyframed curve (`Audio.VolumeStates`, randomizable like any other value track) times the
track's own constant fader (`AudioInstance.Volume`, from the SDK's `LevelTrack.Volume`). Both live in
`[0, 1]`, so the result does too and nothing clamps afterwards. `AudioProvider` reads only the
product (`FrameAudio.Volumes`) and knows nothing about either half - its own `Muted` override is the
third, editor-only tier and deliberately bypasses the array rather than writing into it.

## `AudioProvider`: two-tier sync

`AudioProvider` mirrors `FrameAudio` onto a fixed pool of `AudioSource`s +
`AudioMixer`/`AudioMixerGroup`. Sync is **two-tier**, decided per track by
`Models/Audio/TrackTimeControl` (a pure struct, no `AudioSource` in it, covered by
`Tests/TrackTimeControlTests`).

- **`AudioSource.time` is never read** - it updates once per audio buffer (~21ms) and reports the
  START of that buffer, so per frame it is a staircase offset from the truth, and comparing it to a
  smooth game clock yields a sawtooth that periodically crosses any threshold and fires a hard seek
  (heard as the audio stuttering every few frames; two rewrites chased that number before the signal
  itself turned out to be the problem). Instead the source's position is INTEGRATED from
  `AudioSettings.dspTime` - the same clock playback advances on - by re-anchoring
  `(dspTime, clipTime, pitch)` every frame.
- **Drift is `predicted - estimate`**: past `AudioGraphicsSettings.ResyncJumpTime` on the RAW value it
  hard-seeks (a scrub or loop wrap must not be averaged away), and a smoothed value rides a
  `PitchCorrection` multiplier on the source's pitch otherwise - smoothed because `dspTime` is itself
  buffer-quantized, and feeding that jitter into the rate would wobble the pitch at frame rate. Those
  three (plus `SyncDeadZone`) reach the struct as one `TrackSyncSettings`; the loop's own gain
  (`DriftSmoothing`) stays a private const, since a wrong value there makes it oscillate rather than
  makes it tighter.
- **The dead zone defaults wide (20ms)**: any pitch other than exactly 1 puts Unity's resampler in the
  signal path, so under a healthy level clock the correction never engages and the resampler stays
  out of it - and `PitchCorrection = 0` disables it outright, leaving the hard reseek as the only
  correction. When it *did* engage continuously, the cause was never in this folder -
  `Services.GameEditor`'s timeline cursor was writing `PlayData.timeLevel` back snapped to the frame
  grid ~30×/s (see `TimeArrowDrawer.SetFrameWithoutNotify`), which made the level clock itself run
  ~15% slow.
- **While paused it compares against the last position IT applied**, not against the source - a
  paused source's `time` is buffer-quantized, so a one-frame scrub is invisible in it, and on the
  pause frame itself nothing moved, which is what keeps pausing from firing an audible scrub burst.
- **Effective pitch is `data.Speed * FrameAudio.Speeds[i] * correction`**, so it legitimately reaches
  past ±4 (Unity's own ±3 is an inspector slider, not an API bound).
- **`FrameAudio.AudioLocalTimes` is not a clip position** - it is how far the track has travelled
  into its clip from its own starting edge, and `ToClipTime` finishes the conversion in the provider
  because a reversed track (`LevelTrack.Speed < 0`) starts at the clip's END, which only the provider
  can know (`clip.length` is a resource property; a job never sees one).

## Four invariants, each fixing a real bug

1. **A position is only ever written AFTER `Play()`, and `Play()` is only called on a source that
   isn't already running** (`SeekPlaying`) - silently the worst of the four. `AudioSource.Play()`
   restarts a playing source from zero and throws away a `time` written just before it, so the
   write-then-play order left the source replaying its first audio buffer forever while the level
   clock ran off, which then read as an ever-growing desync and re-seeked it every single frame.
2. **Pool slots are keyed by `FrameIds.AudioIds[i]`** and not by `AudioResourceId` alone (the dense
   index is reassigned as tracks enter/leave a frame).
3. **`AudioSource.isPlaying` is only trusted as a self-stop signal when `_played[i]` says it should be
   running** (`isPlaying` is false for a PAUSED source too).
4. **`UnPause` is never used** - a start is always `time = predicted; Play()`.

Scrub bursts carry a version stamp plus the provider's `CancellationTokenSource`, so one can never
pause a track that has legitimately resumed or touch a destroyed source.
