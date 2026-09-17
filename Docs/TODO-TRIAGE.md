# TODO triage

Every `// TODO` in `Assets/Code` and `Assets/Plugins/BulletHeroSDK`, plus the two free-form
`TODO.md` files, sorted by **how a session should approach it** rather than by where it lives.

- **Auto** — local, the shape of the fix is already decided, no design question. Just do it.
- **Plan** — cross-cutting, or the decision itself is the work. Enter plan mode first.
- **Post-alpha** — real features, deliberately not before the alpha. Do not start one uninvited.

## How to maintain this file

- Fixed an entry? Delete its bullet here **and** the `// TODO` it points at.
- An entry that turns out to be already done or no longer true: delete it, and delete the stale
  comment in the source too — a TODO that outlived its problem is worse than no TODO.
- Line numbers drift. The quoted comment text is the real anchor; grep for it.
- New TODO written in code? Add it here in the right bucket, in the same one-line-why shape.
- Do not restate design records here. `Docs/Issues/*_HISTORY.md` owns the reasoning; this file
  owns the queue.

Two source files stay as they are and are **not** replaced by this one: `Assets/Code/TODO.md`
(rendering/engine notes with measurements in them) and `Assets/Plugins/BulletHeroSDK/TODO.md`
(the SDK's own roadmap, shipped with the open-source repo). Their entries are mirrored here as
queue items; the prose stays there.

---

## 1. Auto mode

Empty. Every entry that was here was done on 2026-09-06 - see the sweep note at the bottom. New
small work goes here; a bucket being empty is the normal state for this one, not a sign it was
forgotten.

---

## 2. Plan mode

### Distribution

- **Steam workshop folder** — `LevelSourceKind.SteamWorkshop` in
  `Assets/Code/Services/Shared/Build/LevelSourceAsset.cs`. **Blocked on the Steamworks wrapper**,
  which this project does not have: `SteamApps.GetAppInstallDir` is the answer that is correct by
  construction, and both ways of guessing it without one (walking up to a `steamapps` folder, or
  reading the registry plus `libraryfolders.vdf`) were weighed and refused. The data half is done -
  the kind exists, `LevelSourceAsset.SteamAppId` carries the app id, and `BuildLevelSources` already
  skips an unresolvable kind with a warning - so what is left is the resolver and only it. Nothing
  about read-only-ness is part of it: `LevelsExplorer.IsWritable` already answers that off
  `ILevelSource`, which is why the note that used to sit in `LevelMetaInfo` is gone.

---

## 3. Post-alpha features

Not queue items. Listed so nobody rediscovers them as "missing".

### Recorded in code

- **Achievements** — `GameStatistics.cs:64`. An eighth statistics group, keyed by a stable id. The
  comment already says where it goes.
- **Velocity points** — `VelocityPoint.cs:14`. The format reserves a force keyframe that pushes/pulls
  the avatar; the player does not read it. Waits on the event/trigger system below.
- **Reverse track playback** — `LevelTrackEffects.cs:35`, an `Inverse` track effect.
- **An animatable track speed** — `LevelTrackEffects.cs:42`, `float` → `IFloat`. Moved here from the
  plan bucket on the author's call: it is a format change on a shipped model, and the track effect
  above it is the same kind of want.
- **Avatar damage effect** — `AvatarController.cs:230`: a "shattered" look for low health, via a
  future universal shader with a feature mask.
- **Emotes** — `AvatarEmote.cs:57`: unfinished, wants animations and a generic shape.
- **Avatar skins** — `AvatarSkin.cs`, already marked post-alpha in its own summary; nothing
  references the type.

### From `Assets/Code/TODO.md`

- Full runtime SVG support (level content, not the UI — the UI is already SVG).
- Integrating `MemoryPack` / `ZLinq` / `ZString` / `MagicOnion`.

### Platform verification (post-alpha on the author's call, 2026-09-06)

Both are checks rather than features, and both need something this machine does not have. Steam
stays in the plan bucket above, since the author is doing it in its own context.

- **BouncyCastle on Android** — no Android build since it was added; whether the linker keeps it is
  exactly what `Assets/link.xml` claims and nothing has tested. A stripped build fails at runtime,
  not at compile time, so only a build on a device answers it.
- **`LevelPackageReader` server-side** — meant to accept a package with no file system anywhere. The
  2026-09-06 interop run exercised it against real `FileStream`s and a `DirectoryContentStore`,
  which is the other axis; there is still no server, so its own case stays unrun.

### From `Assets/Plugins/BulletHeroSDK/TODO.md`

- **Licensing before release** (its own group there, and the closest of these to being blocking):
  notice-and-takedown mail address for UGC/DMCA, an "I confirm I have rights to all external
  resources in this level" checkbox, a formal ToS/EULA carrying `UGC-LICENSING-POLICY.md`, and a
  decision on iOS. See `Docs/LICENSING-STRATEGY.md`'s Status section.
- Difficulty metadata (osu!-style).
- A trigger/event system — the big one, modelled on GD more than PA.
- Timed custom sounds (the JSaB tutorial-level effect).
- JPG/PNG/SVG import wherever textures are used.
- Per-object tags as editor-only metadata.
- Free in-game skins, maybe custom ones.
- Kenney input-prompt assets.
- After full release: doxygen over the whole codebase, a TUI console window, and a second game mode
  (camera lerps to the avatar, direction always up).

---

## Not tasks

Recorded decisions that read like open work and are not. Do not reopen without new measurements.

- **Android's GPU stall above ~1k objects** and **the Android crash after the first render of the
  avatar** - both notes outlived what they described and were removed from the code on 2026-09-06.
- **Per-pixel ordering** between the transparent path, UniText and VFX - the order is correct as it
  stands, so the depth-only pass that block proposed is not work anybody owes.
- **World text ordering** - settled with UniText's author, and the defect was on the 2D renderer's
  side rather than in the batch key. The per-text `SortingGroup` that worked around it is gone from
  both text prefabs and from `TextsProvider`'s header, which now records why a per-text
  `SortingOrder` must not be reached for if it ever misbehaves again.

- **`UniversalVFX`'s three defects** — all closed on 2026-09-06, two by fixes and the third by
  SCOPE, on the author's call. The seed is written on an identity change alone and the replay's head
  step is quantized (so a backward scrub neither reseeds nor reshuffles), and the parameter-push cost
  was measured in the efficiency pass. The third - a world-space effect emitting its whole replay
  window from one transform - is real and unfixed, and is not owed by anybody: `EffectObjectCore`
  carries no world/local field, so no level can reach `UniversalVFX_World.vfx`; that asset is the
  GAME's, for debug work and its own in-world effects. Recorded in that model's header, in
  `EffectCoreState.isLocal`, in `GamePlayer`'s CLAUDE.md and in `Docs/Issues/EFFECTS_HISTORY.md` §7.
- **Custom SRP** (`Assets/Code/TODO.md`) — rejected. Post-processing templates, VFX Graph and UniText
  integration would all need reimplementing, and fragment cost does not depend on the render path.
- **Random access inside a package** (`Assets/Plugins/BulletHeroSDK/TODO.md`) — gone with ZIP and not
  coming back; documents are packed first so a listing reads the leading entries.
- **A pivot of a composite shape's own** — rejected in `CompositeShape.cs`'s own header while this
  file was being maintained: `RectObject.Pivot` is the one pivot, and a shape carrying a second one
  gives an object whose `ShapeId` and `ColliderId` differ two answers for one transform.
- **`ScreenAspect` orientation metadata** — rejected in `Docs/Issues/ORIENTATION_HISTORY.md`;
  `LevelSettings.Orientation` answers it once for the whole level, and `ScreenLimits` being a keyframe
  track would make the metadata animatable. The reason now sits in `ScreenAspect.cs` itself.

## Swept once, on 2026-09-06

Six entries were stale when this file was written and were removed the same session, comment and all:
`ScreenAspect`'s orientation TODO (reworded to the recorded refusal), `UserSettings`' "add tests for
IResetable" (`ModelResetContractTests` covers it), `ValidatorTests`' "add generators tests"
(`Tests/Generators/` covers it), `LayerMath`'s claim that parent cycles are unvalidated
(`GraphRule.ParentCycle` exists; the guard stays because the game's load path skips validation), the
legacy `BaseCompositeField`/`FloatCompositeField`/`IField` trio (dead code, deleted), and the
pre-shape-rework half of `Assets/Code/TODO.md` (atlas, 80-preset materials, the shader name collision,
the fillrate item). Kept here only so the next sweep does not re-derive them.

Six more were CARRIED OUT the same day rather than merely triaged, which is why section 1 is empty:
the audio group name is a localization key now, resolved per bind as the audio picker's subtitle for
built-in presets (`editor_audio-group_*`); the credits half of that TODO was stale, since licensing
lives on `GameResourceMetaScriptable` and both Kenney packs already have an asset there; the frame
hierarchy's camera row takes its name from the table (`editor_frame-hierarchy_camera`); `Vector2Rect`
already carried the rule its TODO asked for (`RulePropertyOrder`, twice); VSync shipped as
`DisplayGraphicsSettings.VSync` (`VSyncMode`, Off by default, written by `DisplayApplier`, with the
framerate rows greyed out while it is on); and `UserLogger`'s note became a statement of what the
1024-line buffer already is.

**The seven "HDR alpha" TODOs were a real defect rather than a missing rule.** The fourth component
of the six grading colours is URP's signed offset, not opacity, and the model stored it as an alpha
defaulting to 1 - so switching any of those ranges on with an untouched colour pushed +4 into every
channel of a tonal band. They are `IColor3` now, the offset is gone from the format, and the consumer
writes URP's neutral zero; the vignette's colour lost its fourth component too, for URP's own reason
(`hdr: false, showAlpha: false`). No version moved - the author's call, the project being in
development - and `PostProcessingColorTests` checks that an older payload still reads back.

**Three more went on the same day, and two of them were not what their TODO said.**
`ModificationUtils` did support interface-typed properties all along - `Apply` keys every lookup on
the runtime type - and what was actually broken was the hand-written list of implementations in its
static constructor, which had gone stale: three `Color3` variants and both keyframe families were
missing, so an override addressed at one of them was dropped without a word. It was generated after that
(`BH.SDK.Roslyn`'s third generator, `ModificationRegistryGenerator`), the list went, and
`ModificationRegistryTests` reflected over the real assembly to catch the table falling behind.
**Both are gone again**, and for a reason that outranks them: an override can no longer address a
field INSIDE a polymorphic value at all, so the walk that needed the table does not exist
(`Docs/Issues/MODIFICATION_FIELD_IDS_HISTORY.md`). That entry also records the real defect in this
area, which was elsewhere entirely - three recorded paths named a JSON key no model declared, and
an int override never applied under any circumstances.
`EditorService.OnTimeSimulated` held a second answer to "what happens at the end of the range" -
`PlayerService.ApplyLoop` runs immediately before that event and already owns it, following the
author's own `GlobalLoop`/`LocalLoop`; the branch was unreachable while the player was running and
is gone, leaving the floor guard nothing else owns. `SettingsValues`' "changes on loading" bug was
already fixed (`Push` before `Register`, plus every enum row going through `LocalizedEnumDropdown`),
so its TODO became the record of what keeps it fixed.

**`IdsGroup`'s "partially build" was done on 2026-09-06**, and it turned out to be a structure
question rather than a tuning one. `Frame2Id` and `Audio2Id` were `NativeQuickIntervalTree`, a
centered tree built by recursive median partitioning: every write marked it dirty and the next query
rebuilt all of it, while the timeline commits an operation per DRAGGED FRAME. Measured at 20 000
intervals, a rebuild cost ~28 ms against ~0.006 ms for the query it was for. They are
`BH.Shared.Collections`' `NativeIntervalIndex` now - entries sorted by start plus a max-end segment
tree, appended in bulk and sorted once on load, edited in place afterwards with only the moved range
of maxima refreshed. An edit went from ~23 ms to **0.041 ms** and a level load from 27.7 to 11.3 ms;
a query costs 0.051 ms instead of 0.006, and a removal 1.08 ms instead of 0.78 - both rare, both far
below anything a frame notices. The defect the frame-build tests caught on the way is worth knowing
before writing another one of these: the struct is COPIED into a job, so nothing derived may live in
an ordinary field of it.

**`FileLoaderService`'s five numbered TODOs were done on 2026-09-06 as one pass**, which is why
section 2 no longer opens with them. What shipped: one write primitive for every save in the class
(levels, metadata and backups used to go straight over themselves with no guarantee at all - only
statistics had one), a `WriteDurability` parameter so an fsync is paid where losing the write costs
authoring and skipped where the next write is seconds away, a random tag on the temporary name so
two writers can no longer fill one buffer, and a sweep of orphaned buffers on read - never a read of
one, since nothing about a temporary file says whether it was finished. `File.Replace` now falls
back to delete-then-move instead of losing the write where it refuses, which is the honest half of
the mobile TODO; the other half stays the author's, since only a device can answer it.

**The package interop check was RUN on 2026-09-06**, which is why it is no longer in the plan
bucket or in the SDK's own `TODO.md`. Both directions passed against GnuPG 2.4.8, GNU tar 1.35,
bsdtar 3.8.1 (Explorer's own) and 7-Zip 25.01, non-ASCII passphrase included, driven by a
throwaway console harness over the engine-free `dotnet` build of the SDK - the Editor suite
structurally cannot answer this, since a test that packs and unpacks with the same service only
proves it agrees with itself. Three things were learnt rather than merely confirmed: a bare
`gpg -c` already writes AES-256 SEIPD v1, so `--cipher-algo` is not something a player has to be
told; documents packed LAST still open, so the leading-entry order is a performance property and
not a requirement; and `gpg --force-ocb` is refused as `Unsupported` rather than as a wrong
passphrase. `Docs/Issues/ARCHIVE_HISTORY.md` carries the whole record.

Three more went stale **during** that same sweep, in uncommitted SDK work landing in parallel, and
were dropped from the lists above rather than re-listed: `ColorCurvesKey`'s "store the eight curves"
(now eight real `CurveValue`s), `CurveTangentMode.Broken` (member removed, with the reason a broken
tangent is a flag rather than an enum member recorded in its place), and the sound-reactive
`EffectAngleType`/`EffectColorType`/`EffectScaleType` TODOs. Re-grep before trusting any entry here
that is more than a few days old.

**`hint_settings_graphics-audio-render` describes a toggle that does not exist**, found in passing
on 2026-09-17 while the audio load mode was split. It promises "draw the audio waveform in the
editor's timeline", but nothing reads `Settings.Graphics.Audio.Render` for the waveform — that
flag is `BaseGraphicsSettings.Render` and mutes the audio outright, and the waveform is drawn
whenever an audio clip element exists. Either the hint is stale or the gate was never built; one
line of text or one `if`, and nobody has decided which
