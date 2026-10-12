# Video export

Design facts behind `Assets/Code/Services/GameEditor/VideoExport/` that the code cannot say by itself.
The folder map and a one-line summary of each trap are in that folder's `CLAUDE.md`; what the author sees is in
`DocsPublic/en/docs/2_editor/7_reference/18_video-export.md`. The closed plan is
`Docs/Plans/VIDEO_EXPORT_PLAN_COMPLETED.md`.

The editor renders the open level offline, one output frame per engine frame, and pipes raw RGBA into
the author's own ffmpeg. **ffmpeg is the only backend and is never shipped**: it is found on the
machine (`Ffmpeg/FfmpegLocator`), its version checked (`FfmpegVersion`, minimum
`FfmpegRules.MinMajor`.`MinMinor`), and an older or missing one blocks the export rather than
degrading it.

## The order of one run (`VideoExportService`)

One export at a time, and it is a WRITE: it takes the single busy slot for its whole length, so nothing
else can save, autosave or export underneath it.

1. Busy slot, ffmpeg probe, validation, range - all refusable with nothing touched yet.
2. Paths: the job's temp folder under `recordings/<level id>/.tmp`, crash leftovers swept.
3. Capture camera, ffmpeg pass 1, the session (which takes the editor over), the warm bot's bake if it
   plays (after the seed, which its route is keyed on), the audio envelopes (they need the session's
   seed too), the encoder thread.
4. `PostLateTick` steps the session one output frame per engine frame until every frame is armed, then
   readbacks are flushed until every frame has reached the encoder.
5. The editor is handed back, then the WAV is mixed and ffmpeg finishes, off the main thread.

Every exit - done, cancelled, failed, thrown - runs the same `finally`: session restored, capture
released, encoder aborted if it did not finish, temp folder removed. **Errors never leave the service as
exceptions**: `RunAsync` returns false, `Progress` carries the text, `UserLogger` shows it, `BHLogger`
keeps the stack. The probe ends in a status, the run in `false` plus a `Failed` progress, and
`PostLateTick` catches and cancels; a started process is always killed and disposed
(`FfmpegProcess.Run`, `FfmpegEncoder.Abort`). A sound-only format skips steps 3 and 4: no camera, no
session, nothing stepped, the mix is computed from the level's data alone.

## Overlays and the avatar during an export

- **Overlays are hidden by `EditorPreviewModeService.IsExporting`**, a second reason beside the
  preview key: every overlay answers `OverlaysHidden`, and `InframeCameraRectService` answers
  `IsExporting` alone (the preview keeps the bounds, an export must not).
- **The avatar is `EditorAvatarService.ExportOverride`**: none, the reflex bot (the default) or the
  warm bot, applied without arrival/departure animations; the author's toggle comes back when it is
  cleared. While it is set a hit refills the life count and does nothing else - no blink, no
  knockback.
- **The warm bot bakes inside the run**, as the `Baking` stage: after `Begin` (its route is keyed on
  the seed `Begin` applies), with the session HOLDING - level frozen, no avatar, since a warm bot
  without a route declines and hands the avatar to the author's controls. `Release` creates the
  avatar and seeks back. A bake that ends without a route fails the export rather than recording the
  author steering.

## Stepping (`VideoExportSession`)

- **Output frame k shows level time `TimeOf(k)`, reached exactly rather than by accumulation.**
  `Time.captureDeltaTime` fixes the engine's delta; at the end of every engine frame the session writes
  `PlayData.timeLevel` = time of the NEXT step minus delta, so the next `PlayerService.Tick`
  (`ProcessTime` adds one delta) lands on it. Each step's time is computed from its index, so a long
  level carries no float drift.
- **Substeps are not optional.** The engine's delta is also the avatar's and the bot's, so a 24 fps video
  stepped once per output frame would play the bot at a 1/24 s step where the game plays it near 1/60 -
  a different, coarser run. Below `VideoExportSettings.MinSimulationRate` every output frame is simulated
  in `SubstepsFor(fps)` equal engine frames and only the last is captured (the export camera renders
  nothing on the others - `VideoFrameCapture.Apply(render: false)` switches it off). Real time never enters it, so a slow machine renders the same video, later - which is why there is
  no lag compensation to speak of.
- **One engine frame, in order** (VContainer's `PlayerLoopHelper`: `PostLateTick` is inserted in
  `PreLateUpdate` right after `ScriptRunBehaviourLateUpdate`, i.e. after every Update and LateUpdate and
  before rendering in `PostLateUpdate`): `Update` - `PlayerService.Tick` simulates `TimeOf(k)`;
  `PostLateTick` - `Step()` places the export camera from this frame's `LevelFrameState`, arms the capture
  of index k, then writes the time of k + 1; render - the export camera renders and its end-of-render
  readback carries index k. If frame k of a test level does not show the level frame containing
  `TimeOf(k)`, this order is what is wrong - never add an offset by trial.
- **The simulation is never paused for the encoder**: backpressure blocks the main thread inside `Step`.
  Pausing would advance the avatar's inframe clock without the level, and the bot would see a different
  run than the one being recorded.
- **A hold is the one exception**, and it happens before anything counts: the warm bot bakes its route
  against the live level after the seed is applied (its key carries the seed), with the level frozen on
  the first pre-roll step and NO avatar yet - a warm bot without a route declines, and a declining bot
  hands the avatar to whoever holds the controls. The avatar is created when the hold is released and
  the warm-up frames start over.
- **Everything touched is captured first and restored in reverse, on every path.** Loop off, playing and
  speed 1 are re-asserted every step too: the editor's own panels write those on selection and tab
  changes. The audio mute comes back two frames late - the sources keep playing the last exported moment
  until `AudioProvider` sees the restored playhead, and unmuting sooner let a short burst out of the
  speakers after every export (both runs of the first IL2CPP build).

## Frame capture (`VideoFrameCapture`)

- **A camera of its own**, never the editor's: the editor camera is a free camera the author flies around
  and the level's camera is only an overlay there (`InframeCameraRectService`). It is placed where the
  level's camera is every frame, as `GameCameraService` places the game one, and renders into a texture
  the class owns at the export's size, so the video does not depend on the editor window. Its URP half
  lives in `GamePlayer`'s `ExportCameraUtils`, since this assembly has no URP reference; the readback is
  ordered `AsyncGPUReadback`.
- **It is `Camera.main` while it lives**: it takes the `MainCamera` tag and the editor camera gives it up
  until `Dispose` hands it back. `UniTextWorld` meshes a text only where `Camera.main` sees it
  (`ResolveDisplayBounds`), so with the editor camera zoomed elsewhere a capture or a video drew texts cut
  off or not at all. Nothing in this project reads `Camera.main`; UniText is the one reader.
- **It is excluded from the UI composite** (`OverlayUICompositeFeature.ExcludedCamera`): a camera with a
  target texture still resolves a final target, so otherwise the editor UI and the letterbox bars would
  be drawn into every frame.
- **The letterbox is `camera.rect` here**, unlike the game, which keeps the camera full-screen because a
  moving rect reallocates URP's intermediate targets every frame. An export is offline: a costlier frame
  costs time, not a dropped frame, and the rect keeps the picture undistorted without a second blit. The
  whole target is cleared black first, since a camera clears only its own rect.
- **Readback order.** The blit and the readback request ride ONE command buffer executed at the end of
  the camera's render, so the readback cannot overtake the frame it reads. Callbacks arrive out of order
  across frames, so a small reorder buffer hands frames to the encoder strictly by index (ffmpeg's stdin
  has no notion of which frame it is given).
- **`VideoExportTimeline` computes in double**, floats only where written into `PlayData`. Frame k sits at
  `T0 + k / outFps`, derived from k each time. The level's `Settings.Fps` is not a rendering rate (it
  only says how the timeline is cut into frames), so the two meet only in `StartTime` and `EndTime`. The
  frame-to-time formula is `FrameUtils.ToTime`'s restated in double, because `ToTime` asserts a valid
  FRAME and the end boundary of a full-length timeline is one past the last.

## Sound

Two sources, chosen per export.

- **The offline mix** (`AudioCapture` + `OfflineAudioMixer`): fast, exact in time, without track effects.
  `AudioCapture` is the main-thread half: `AudioClip.GetData` (main thread only; it works because an
  editor session always decodes audio on load, `AudioLoadPlanner`) and the game's own `FrameMath` over
  the volume and pan keys (the same evaluation `BuildAudioJob` runs, random keys and easing included),
  once at the start. A track whose clip is missing or undecodable is silent, as in the game. The mixer
  runs on the encoder thread and reproduces `BuildAudioJob` + `AudioProvider` per output sample:

  ```
  travelled = OffsetTime + clamp(t - Start, 0, End - Start) * |Speed|     (BuildAudioJob)
  clipTime  = Speed < 0 ? clipLength - travelled : travelled               (AudioProvider.ToClipTime)
  silent outside [Start, End), outside [0, clipLength), and at Speed 0     (IsValidLocalTime, pitch 0)
  gain      = Volumes keyframes x Volume                                   (job; GameVolume is 1 here)
  ```

  Volume and pan are evaluated by the caller once per envelope step (an output video frame) and
  interpolated linearly between steps; the game applies them once per rendered frame too. It was chosen
  over recording the engine because an `AudioSource` does not follow `Time.captureDeltaTime`. **Not
  reproduced**, and said so in the export window: DSP effects (`LevelTrackEffects` slots behind
  `Effects.Active`). **The pan law is an approximation, unverified against Unity**: `panStereo` is
  applied as a linear BALANCE on a stereo clip (the opposite channel fades to zero at full pan) and as
  constant-power panning on a mono one; Unity's documentation does not state its law, so a stereo export
  that sounds wider or narrower than the game points here (flagged in the mixer's header). This
  fallback is branch 6B of the plan - re-mixed offline, not recorded; it is always the source for
  sound-only formats. When the plan was executed, `AudioRenderer` (branch 6A) was not tried for it: it
  needed an IL2CPP spike the author chose to skip (the engine pass below did try it later).
- **The engine pass** (`EngineAudioPass`), when the level HAS active track effects and `EngineAudio` is on
  (the default): the level's sound plays at real speed on GamePlayer's audio clock
  (`LevelPlayer.StartAudioClock`) WHILE the frames render, and a `ListenerTap` copies the listener's final
  mix, keeping the speakers silent - every effect exactly as the game plays it. Effects run in Unity's
  `AudioMixer` (FMOD DSP), which pure C# cannot reproduce, and `AudioRenderer` (the capture Unity Recorder
  uses) gave no samples in an IL2CPP player (`GetSampleCountForCaptureFrame` was 0 on 11237 of 11237
  frames, 2026-10-03; the run's log read `empty 11237` of `pumped 11237`) - do not go back to it
  without a new measurement. The audio half of every built frame - which tracks are alive, their keys,
  effects and sources - is resolved at real time read off `dspTime`, while the visuals follow the
  stepped time; sound depends on no simulated state, which is what makes the split sound. The pass taps
  the listener with `OnAudioFilterRead` (copy, then clear: the speakers stay silent) and logs
  `engine sound pass: ...`. The run takes the longer of the render and the range's length, never their
  sum. Costs: keyframed volume/pan/effect parameters move at the engine's frame rate, a track entering
  its span starts up to one engine frame late, and interface sounds made during the export land in the
  recording. `SoundAfterFrames` (off by default) records after the last frame instead (the level
  frozen, the sound alone on the clock) for a level whose render is heavy enough to make the parallel
  sound stutter; it costs the range's length on top. The window draws the two as separate timelines
  (`VideoExportProgress.Sound`), and keeps the last frame frozen after the run. A pass that records
  nothing falls back to the offline mix with a warning.
- **Alignment is by construction.** The clock pins a level time to a DSP time when it starts and the
  sound follows `dspTime` from there, so level time t is DSP time t - offset with one exact offset; the
  tap knows the DSP time of its first sample, which turns that into a sample index. The output latency
  of a source starting is not corrected (the log line carries the start; a sequential pass measured it
  at 17 ms on 2026-10-03). A sequential pass - the level played again after the frames - works but costs
  the range's whole length on top of the render, which the clock avoids.

## ffmpeg arguments (`FfmpegArguments`, `FfmpegEncoder`)

- **Every frame arrives as raw RGBA, bottom-up, on stdin**: a GPU readback's first row is the image's
  bottom one, hence `vflip` at the head of every filter chain.
- **The colour path is pass-through** (Gamma project, `Docs/Issues/COLOR_SPACE_HISTORY.md`): the bytes
  are the authored colours, so the one conversion - RGB to YUV - is pinned to BT.709 in the filter AND
  tagged on the stream. Untagged, a player guesses BT.601 for anything at or below 576 lines and every
  red shifts.
- **A format is a container plus a codec**, offered as two choices; underneath is one flat table of
  definitions with stable ids (the id is what `local.json` remembers; the first seven are the ids the
  first build wrote). Four kinds take different paths: *Video* - pass 1 pipes the frames into a
  video-only temp file, pass 2 muxes it with the WAV and copies the video untouched (without a WAV the
  temp file is moved into place); *Animated* (GIF, animated WebP, APNG) - no sound, WebP and APNG encode
  straight from the pipe, GIF goes through a lossless temp file and a palette, because one global palette
  over the whole clip is what keeps a GIF from shimmering and computing it in the same pass would buffer
  every raw frame in memory (two more passes: palette, then applied); *Sequence* - numbered images in a
  folder, the WAV copied beside them as `audio.wav` (one pass); *AudioOnly* - nothing is rendered, the
  WAV is converted in `Finish`. A format with sound is offered only if its AUDIO encoder exists too.
- **Nothing half-written is left behind.** The video goes to the temp folder first and only a finished
  mux or rename puts a file at the output path; `Abort` kills whatever runs and deletes what the encoder
  created. A sequence folder cannot be staged (it is the output), so `Abort` deletes it whole, which is
  safe because `Begin` created it fresh.
- **Quality is per encoder family, not per preset** - an x264 CRF means nothing to NVENC. NVENC's
  `-cq 0` means "automatic", not lossless, so Lossless there is `-tune lossless`; SVT-AV1 has no lossless
  mode at all, so its Lossless is High. **AV1 on NVENC is its own case** (ffmpeg 8.0, 2026-10-03):
  `-rc vbr -cq N -b:v 0` produced a stream the libaom decoder rejects frame by frame ("No sequence
  header") in every container, and `-tune lossless` is refused by the GPU outright; constant QP decodes
  cleanly, and Lossless is High as on SVT-AV1.

## Finding and probing ffmpeg (`Ffmpeg/`)

- **`FfmpegLocator` searches fixed places because `PATH` is not enough**: a GUI app on macOS does not
  inherit the shell's `PATH` (Homebrew's `/opt/homebrew/bin` is on it only inside a terminal), and winget
  puts its shim in a folder on `PATH` only for processes started after the install. **A manual path is
  the whole answer when set**: quietly using another ffmpeg found on `PATH` would make "it does not
  work" undiagnosable.
- **One probe per app session**, so the result is STATIC while `FfmpegProbe` is an editor-scope
  singleton: leaving the editor and coming back must not start ffmpeg a dozen more times. `Refresh` is
  the explicit "Check again", and setting or clearing the manual path refreshes too. `FfmpegProbeRunner`
  is Unity-free (the main-thread-only values arrive in `Inputs`), so it runs against a real ffmpeg
  outside the engine; `FfmpegProbe` owns the cache, the manual path in `local.json` and the event.
- **The probe ends in a result, never an exception**: it runs on the thread pool, and anything that goes
  wrong (a process that will not start, an unreadable file, an IL2CPP marshalling surprise) is caught at
  the top of `Run`, logged, and becomes `Status = Failed` with the message the window shows.
- **A listed hardware encoder is not a working one.** `-encoders` lists what the build contains, so a
  build with NVENC, AMF and QSV lists all three on a machine with one GPU. Every hardware candidate a
  preset would reach is test-encoded (`FfmpegArguments.BuildEncoderTest`) before `Resolve` may pick it;
  software encoders are trusted from the listing.
- **`FfmpegProcess` is the one way to run ffmpeg to completion**, so "a started process is always killed
  and disposed on every exit path" is true in one place. Every outcome that is not an exit code becomes
  `FfmpegProcessException`; nothing returns with a child still alive.
- **`FfmpegVersion` parses every shape a real build prints**: `ffmpeg version 7.1.1-full_build-www.gyan.dev`
  (release, Windows), `n7.1` (release from its git tag), `6.1.1-3ubuntu5` (distribution package),
  `N-118215-g1234abcd-20250101` (git master: BtbN, Homebrew `--HEAD`) and
  `2025-01-01-git-1234abcd-full_build` (git master: gyan.dev). A git build has no release number, so it
  cannot be compared - and it is newer than any release the minimum could name, which is why it is
  ACCEPTED as a dev build rather than refused for having no number.

## Starting a process (`Native/`)

- **`System.Diagnostics.Process` does not work in an IL2CPP player** under this project's
  `NET_Standard_2_0` profile (recorded in Core's `PathUtils.OpenFolder`, `Core/Utils/PathUtils.cs`): it fails in a PLAYER while
  working in the Editor, so the Editor is not allowed its own path either - the code that ships is the
  code every Editor session exercises. `NativeProcess` is P/Invoke.
- **Both platform halves compile everywhere**; only the dispatch is conditional. A `DllImport` binds
  lazily on the first call, so a kernel32 declaration costs nothing on Linux and a libc one nothing on
  Windows, while a half hidden behind its own `#if` would be code nobody on the author's machine
  compiles until a Mac build breaks on it. The numbers that differ between macOS and Linux (open flags,
  the libc name) are chosen at runtime by `RuntimeInformation`. The Windows IL2CPP gate passed on
  2026-10-02; the POSIX half has not been run on macOS or Linux by anyone yet.
- **stdout and stderr go to files, never pipes**; only stdin is a pipe. A child that writes more than a
  pipe buffer to an unread stdout blocks forever, and ffmpeg's stderr grows without bound on a long
  encode; a file has neither failure and the caller reads it after the exit.
- **Windows: the child inherits exactly its three handles**, through `PROC_THREAD_ATTRIBUTE_HANDLE_LIST`.
  Plain `bInheritHandles` hands it EVERY inheritable handle the process owns, and the Unity Editor owns
  plenty. The pipe is created non-inheritable and only its READ end is switched on afterwards, so the
  write end is never inheritable for even an instant and no process this one starts can hold a copy; a
  copy is what keeps the child's stdin open, and ffmpeg would wait forever for an end of input.
- **Windows: stdin is written through `WriteFile`, not a `FileStream`.** Measured under Unity's Mono
  (2026-10-02, the Editor's `MonoBleedingEdge`): disposing `new FileStream(new SafeFileHandle(pipe, true),
  ...)` left the pipe open - the child never saw end of input - while the identical code under .NET 8
  closed it. `PipeWriter` owns the handle and `CloseHandle()`s it itself, so no runtime's `FileStream`
  has a say in when the child's input ends.
- **POSIX: every descriptor is close-on-exec**, the child's three included. `posix_spawn`'s `dup2` action
  clears the flag on the TARGET descriptor (0, 1, 2) only, so the child gets exactly its three streams
  and never a copy of the pipe's write end. **`SIGPIPE` is ignored for the process's lifetime**: writing
  to a pipe whose reader died raises it and its default action kills the writer - the whole game.
  Ignored, the write fails with `EPIPE`, which `StandardInput` turns into an `IOException` ("the child
  exited"), an ordinary failure.

## Where files go (`RecordingPaths`)

`recordings/<level id>/` is a sibling of `levels/`, never inside a level folder: a level folder is
zipped, shared and deleted as a unit and nobody shares a level to send gigabytes of video along with it.
Deleting a level does not touch its recordings - a video is the author's result and outlives the level it
was rendered from. `.tmp/` holds one folder per running job; anything else in there is a crash's
leftover, which is why an export starting clears every sibling but its own. The SDK owns the name,
because the profile archive leaves it out (`ProfileLayout.IsTransient`). `recordings/` itself is a
profile-transfer category (`Recordings`, off by default).

**`local.json`** (`Services.Shared`'s `LocalSettingsService`) holds the manual ffmpeg path (`ffmpeg`
section) and the last parameters (`video-export` section, range excluded). It is machine-local, not an
SDK model, never part of a profile.
