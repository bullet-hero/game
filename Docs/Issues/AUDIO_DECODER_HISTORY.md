# Managed audio decoder

> **Status:** designed, NOT built, and superseded before a line of it was written - builtin levels
> ship as a `StreamingAssets` folder, which removes the problem entirely. Kept for the decoder
> decisions and the refutations.

A `byte[]` to `AudioClip` path written in C#, because Unity does not ship one. This is the design
record for what does it, and for the decisions that are already made.

## NOT BUILT - superseded before any of it was written

**Builtin levels ship as a read-only `StreamingAssets/levels/` folder, and that removes the problem
this whole document exists to solve.** A level there is a folder of ordinary files, so every
resource has a URI, so `UnityWebRequestMultimedia.GetAudioClip` reads it exactly as it reads a
player's own level - and `TestStreamingAssetsAudio` already proved on a device that the production
path (`PathUtils.GetPath` -> `ResourceUtils.ToFileUri` -> `CreateAudioClipRequest`) resolves and
plays out of `StreamingAssets` on Android.

**The decoder was only ever needed where no file exists**, and after that decision no such place is
left: packages import to `persistentData/levels/`, protected levels encrypt `level.*` only and keep
their media readable, player levels have always been files, and a server does not exist yet. The one
live case was builtin levels, and it is now a file too.

**The duplication disappears with it, which was the decoder's main prize.** Under
`BUILTIN_LEVELS_HISTORY.md`'s Addressables verdict the music had to ship twice - imported to play,
raw to copy - because PCM cannot be re-encoded to Vorbis. In a `StreamingAssets` folder the file
*is* the original: it plays as a file and it copies as a file copy. That record already named this
as the strongest argument for `StreamingAssets` and a real one.

**Do not build what is below.** It is kept because the measurements and the rejected alternatives in
it stay true and cost a session each to re-derive:

- **Ms-PL is FLAC-shaped** - every managed FLAC decoder in reach is a CSCore extraction, so none of
  them can go into anything published as MIT.
- **NVorbis' `netstandard2.0` target pulls `System.Memory` and friends**, the exact shape of the
  `CS0433` break SharpZipLib already caused here; its `netstandard2.1` target pulls nothing.
- **`IAudioGenerator` is rejected on maturity** - deprecated members inside its introducing release,
  and `BH_USE_BURST` is off in this project's own working configuration.
- **`TextAsset.bytes` copies on every access**; `TextAsset.GetData<byte>()` does not.
- **Open question 2 stands on its own** - whether `handler.compressed` is honoured on Android
  decides what every level costs in memory on a phone, decoder or no decoder, and
  `TestStreamingAssetsAudio` already carries the control run that answers it.

**`BUILTIN_LEVELS_HISTORY.md` still records the opposite container verdict** ("Addressables, for
memory and load time, accepting the duplication as its price"). That document is now the stale one
and needs the same treatment this got: the decision moved, its measurements did not.

## The missing function

**`UnityWebRequestMultimedia.GetAudioClip` reads a URI, never bytes.** Nothing in Unity decodes a
compressed audio buffer that is already in memory. Every compromise below descends from that single
absence, and they were all argued separately before the cause was named:

- **The duplication in `BUILTIN_LEVELS_HISTORY.md`** - a level's music shipping twice, once imported
  and once raw - exists because the raw bytes already in the bundle cannot be played. That record
  states the alternative and rejects it: *"stop importing audio and write a temp file at load time
  ... reintroduces the on-disk staging this design rules out."*
- **`Streaming` as an argument for Addressables over StreamingAssets** is only an argument because
  there is no streaming of our own.
- **A package** (`.tar.gz`, `level.json.gpg`, `ARCHIVE_HISTORY.md`) is unpacked into memory, and a
  level in memory cannot be heard.
- **A future server or web source** hits the same wall, one layer earlier.

Five compromises, one cause. **Adding the function does not choose between the containers - it makes
the choice stop mattering for audio**, which is why this is worth doing before the builtin-level
work is built out rather than after.

### How many of those five are live today - honestly, one

The list above is the shape of the problem, not the size of it. Counted case by case against what
the game actually does now, four of the five already have a file on disk:

- **A package** is imported through `gen_level_package` in the create-a-level flow and lands in
  `persistentData/levels/` as ordinary files. Nothing plays out of the archive.
- **A protected level** encrypts `level.*` only - `ARCHIVE_HISTORY.md` keeps the metadata, the cover
  and **the media readable** on purpose, so the music is a plain file.
- **A player's own level** has always been a folder of files.
- **A server or web source** is not built.
- **A builtin level** is the one live case, and the whole of the win there is removing the
  duplicated music - a few megabytes per level.

**A managed real-time decoder is an expensive way to save a few megabytes of build size**, and that
is the honest statement of the case as it stands. What changes it is open question 2 below: if
`handler.compressed` is not honoured on Android, then every player level already pays full PCM on
the most memory-constrained platform - 36 MB against 9 for the logged probe track - and the decoder
stops being about builtin levels at all. **Answer that question before planning this in depth**; it
decides whether this is two weeks of work or a design that should not be built.

The secondary gains stand either way but do not carry the decision on their own: formats Unity
cannot read (FLAC, Opus), one code path instead of two, and peaks built off the decoder rather than
read on the main thread.

**What it buys concretely: audio stops being imported at all.** The bytes ship once and serve three
purposes - played, copied, exported - so the duplication that `BUILTIN_LEVELS_HISTORY.md` accepts as
the price of Addressables mostly disappears. That record's own measure of the cost is *"in practice
the duplication is the music twice - a few megabytes per level"*. Textures and fonts keep being
imported, because a build-machine ASTC encode is a real win that no decoder replaces, and their raw
twins are small.

## Scope

**It is a standalone Unity library**, living in `Assets/Plugins/`, with no reference to `BH.*` - not
to `Core`, not to the SDK. It takes bytes and gives back an `AudioClip`, and that is its whole
surface. **It is intended to be published separately under MIT**, which is a constraint on what may
go into it, not an afterthought - see Licensing.

**It does not live in the SDK**, and the reason is the one the SDK's own rule states: the SDK is a
future server DLL and holds no `UnityEngine` type. A library whose output is an `AudioClip` is a
Unity library by definition. The decoders themselves would qualify; splitting them out to gain that
would put half a library in each repo to no end.

### What it decodes

| Format | Source | License | Status |
|---|---|---|---|
| **WAV** | written here | - | Core. PCM 8/16/24/32, IEEE float 32/64, `WAVE_FORMAT_EXTENSIBLE`, A-law/mu-law, MS/IMA ADPCM, RF64/W64 |
| **MP3** | **NLayer** (naudio/NLayer) | **MIT** | Core. MPEG 1/2/2.5, Layer I/II/III. `netstandard2.0` + `net8.0`, **no dependencies** |
| **OGG Vorbis** | **NVorbis** | **MIT** (c) Andrew Ward | Core. `netstandard2.0;netstandard2.1`, no P/Invoke, no `unsafe`. MDCT and Huffman codeword generator come from public-domain `stb_vorbis` |
| **AIFF/AIFC** | written here | - | Later. Same shape as WAV, big-endian, `COMM`/`SSND` |
| **Opus** | **Concentus** | BSD-style (Xiph/Skype/CSIRO et al.) | Later. Bit-exact with libopus 1.1.2 but **40-50% of its speed**, by its author's own measurement. Parses packets only - the Ogg container comes from NVorbis' page reader |
| **FLAC** | **see Licensing** | - | Later, and blocked on a license question |

**A format nobody can decode stays on the existing path.** Tracker modules (`.mod`/`.xm`/`.it`/
`.s3m`) play today only because FMOD inside Unity plays them; the managed ports are whole players
with their own mixers and do not fit this shape. AAC/M4A has no mature managed decoder and is
already platform-conditional today. Both keep going through `UnityWebRequest` where a file exists,
which is what `AudioLoadPlanner` is for.

## Licensing

**Ms-PL is the trap, and it is FLAC-shaped.** Every managed FLAC decoder in reach - `NAudio.Flac`,
`CSFlac`, and the rest - is an extraction from **CSCore**, which is **Microsoft Public License**.
Ms-PL is file-level copyleft: a file taken from it stays under it, so vendoring one into a library
published as MIT is not available. FLAC therefore needs either a decoder written here or a source
with a permissive license, and until one of those exists it is not in the library.

**MIT-vendored code keeps its notices.** NVorbis and NLayer are both MIT with named copyright
holders; the library carries their `LICENSE` files and a `NOTICE` naming them. This is the practice
the project already follows for `SimpleUITK`, `URPGlitch` and `StandaloneFileBrowser`.

**Concentus is BSD-style, not MIT**, with a long list of holders (Skype, Xiph, CSIRO, Microsoft,
individual authors). Compatible with distributing an MIT library, but those files stay under their
own terms - so Opus belongs in its own optional module rather than in the core, and the split is
worth making before the code exists rather than after.

## Vendored sources, not NuGet packages

Four reasons, and the first is measured rather than stylistic:

- **`NVorbis`'s `netstandard2.0` target pulls `System.Memory`, `System.ValueTuple` and
  `Microsoft.Bcl.Numerics`.** That is the exact shape of the `CS0433` duplicate-`ValueTask` break
  this project already took from SharpZipLib's `netstandard2.0` group (see the root `AGENTS.md`,
  NuGet deps). **The dependencies are conditional on that target only** - the project runs
  `apiCompatibilityLevel: 6` (.NET Standard 2.1), where `Span`/`Memory` are in the BCL, so compiling
  the sources against 2.1 pulls nothing. Consuming the package pulls everything.
  One exception to check: `System.Runtime.CompilerServices.Unsafe` is referenced unconditionally and
  is not present in this project (the only copy on disk lives inside Burst's runtime folder). The
  few uses map onto `MemoryMarshal`.
- **The code has to be forked anyway** - see the allocation rule below. A package cannot be forked.
- **MIT permits it**, and the notices travel with the files.
- **`allowUnsafeCode: 0` project-wide**, enabled per-assembly in `Core` and `GamePlayer`. Vendored
  sources are compiled under whatever this library's own `.asmdef` says; a package is not.

## How the samples reach Unity

`AudioClip.Create(name, lengthSamples, channels, frequency, stream, PCMReaderCallback,
PCMSetPositionCallback)`, in one of two modes chosen per load:

- **Streaming** (`stream: true`) - minimal memory, immediate start. `GetData` does not work on such
  a clip (Unity's own binding says so), the callback runs on the audio thread, and one clip serves
  one source.
- **Full decode** (`stream: false` plus `SetData`) - an ordinary clip: any number of sources,
  exact seeking, no CPU while playing, `GetData` works. Costs the full PCM - roughly 90 MB for a
  4-minute stereo track, measured on this project's own content.

**`AudioLoadPlanner` picks between them, and it is the shape `TextureLoadPlanner` already has**:
what the content is, times what the device is, resolves to a plan. Long track on a phone streams;
short track on a desktop decodes whole; a tracker module resolves to the existing `UnityWebRequest`
path. Nothing about this is a per-level authoring decision, exactly as the texture one is not.

**The decode runs on a background thread into a ring buffer; `PCMReaderCallback` only copies.** This
is a correctness requirement, not a tuning choice: the callback runs on the audio thread, where an
allocation is a click. The vendored decoders allocate as written, and making them reuse buffers is
the fork's main content.

### Rejected: `IAudioGenerator` (Unity 6.5 scriptable audio pipeline)

Unity 6.5 ships `UnityEngine.Audio.IAudioGenerator` - a custom sound source with a managed control
half and a `struct GeneratorInstance.IRealtime` processing half that takes `[BurstCompile]`. It is a
better shape than `PCMReaderCallback` on four counts: a Burst-compiled `Process` does not wait out a
stop-the-world GC pause, generators instantiate per `AudioSource`, seeking becomes a pipe message
instead of `source.time`, and `isRealtime = false` lets the engine render ahead.

**Rejected on maturity.** `GeneratorInstance.Process`, `.Update` and `.Configure` are already
`[Obsolete]` in the release that introduced them ("use `RealtimeContext.Process` instead"), which is
the same signal that kept DSPGraph out. Two project-specific facts weigh with it: `BH_USE_BURST` is
deliberately kept out of Player Settings for debugging, so the Burst advantage is absent in
exactly the configuration the work happens in; and it is unverified whether an `AudioSource` driven
by a generator still routes through `outputAudioMixerGroup`, which the 11 effects depend on
absolutely.

**Nothing here forecloses it.** The decoder knows nothing about the sink, so a generator sink is an
added file rather than a rewrite. Revisit when the API stops moving.

### Rejected: FMOD Core

`System.createSound(bytes, MODE.OPENMEMORY)` is the same function in one call, with every format and
no CPU risk. It costs native binaries on five platforms, a license, manual `Sound.release`, and -
decisively - rewriting `AudioProvider` and the whole 11-effect table, because FMOD channels do not
compose with Unity's `AudioMixer`. Two to four weeks against one, to keep less. **The managed path
leaves the entire sound stack untouched**: `AudioProvider`, the 16 mixers, `AudioGameStatic`,
`AudioProperties`, `AudioMath` and `BuildAudioJob` do not change.

### Rejected: temp file plus `GetAudioClip`

Writes the bytes to disk to read them straight back. Ruled out by `BUILTIN_LEVELS_HISTORY.md` on
design grounds (a builtin level is never staged to `persistentData`) before its costs are counted:
8.6 MB written and re-read, 100-300 ms of it on mobile flash, plus the temp file's whole lifecycle -
cleanup, races, disk space, wear.

## Memory and speed, against that rejected baseline

**Scope: estimates, not measurements.** Nothing in this file was ever built, so the table is derived
from the formats, the file sizes and the Unity APIs involved - not from a profile on a device. It is
good enough to compare the three shapes against each other and not good enough to quote as a number.

| | temp file + `GetAudioClip` | managed streaming | managed full decode |
|---|---|---|---|
| Disk I/O | 8.6 MB write + read | **none** | **none** |
| Time to first sample | write + open, ~150-400 ms | **headers + first packet, ~10-50 ms** | full decode, 1-4 s |
| Steady memory | ~9 MB compressed + engine ring | ~9 MB + ~200 KB ring + decoder state | **~90 MB** |
| CPU while playing | native, ~1-2% of a core per track | **managed, 2-2.5x that** | none |
| Seek | re-decode from nearest packet | same, managed | free |
| GC exposure on the audio thread | none | **real**, answered by the ring | none |

The multiplier is inferred, not measured here: Concentus - the only managed codec port that
publishes a figure - reports 40-50% of native speed, blaming managed array overhead and unported
vector instructions. NVorbis and NLayer are the same kind of code.

**So it is better on I/O, on time-to-first-sample, on lifecycle and on the thing it exists for, and
worse on steady CPU.** That trade is the honest summary, and the CPU side is what has to be measured
before any of this is built out.

**The bytes need not enter the GC heap.** `TextAsset.GetData<byte>()` returns a `NativeArray` over
the asset's own memory; `TextAsset.bytes` copies on every access.

## What has to change in existing code

**`AudioLoadPlanner` EXISTS NOW, and it is the cheap half of this.** `Core/Utils/AudioLoadPlanner`
resolves `(editor session, platform)` into an `AudioLoadMode` that rides on `ResourceContext`
alongside the texture pair, and `ResourceUtils.CreateAudioClipRequest` only executes it. It chooses
between the two modes Unity already ships - decode whole, or keep compressed - so it is not the
planner this document describes, which also has a streaming mode and a decoder under it. What forced
it was the cost of the compressed one, which this file already named and nobody had connected:
`AudioClip.GetData` answers nothing, so the editor's waveform stopped being built, and a seek lands
on the nearest packet, so scrubbing stopped landing where it was asked to. Both were silent for a
month. If the decoder is ever built, this is the seam it plugs into rather than a thing to replace.


- **`AudioRegistry` and the three loaders** (`FileResourceLoader`, `WebResourceLoader`,
  `AddressableResourceLoader`) gain a bytes path beside the URI one.
- **`ResourceUtils.CreateAudioClipRequest`** keeps its meaning for the URI path and stops being the
  only place the load type is decided - `AudioLoadPlanner` becomes that place.
- **`AudioWaveformCache` loses `GetData`** on a streamed clip and builds its peaks from the decoder
  instead. This is an improvement rather than a cost: today those peaks are read on the main thread.
- **`AudioDurationReader`** answers from the decoder's header parse instead of loading a clip.
- **`AudioProvider` does not change**, and that is the point of the design.

## Open questions - answer these before planning in depth

Ordered by how much a bad answer costs. All of them are hours, not days.

**Question 2 outranks the rest** - it is not about how to build this but about whether to. Question 1
is the most expensive architecturally, but only matters once 2 says the work is worth doing.

1. **Does a negative `pitch` play a `stream: true` clip backwards?** Reversed tracks are shipped
   behaviour (`AudioProvider.ToClipTime` plus the sign of `basePitch`). Unity documents nothing
   either way. If the engine simply does not call the reader backwards, reversal has to move inside
   the decoder, and that changes the streaming model - so this is first.
2. **Was `handler.compressed = true` honoured on Android?** `TestStreamingAssetsAudio`'s own header
   already records that `loadType` is not evidence for a runtime clip and adds a flag-off control
   run for exactly this; the logged run in `Assets/Code/LOG.md` shows `DecompressOnLoad` beside
   `requestedCompressed=True` but does not settle it. **It sets the baseline this whole design is
   measured against** - if the flag is ignored, today's path already costs the full PCM, and the
   comparison above understates the win.
3. **What does NVorbis cost on the weakest target Android device**, as a percentage of one core per
   track in real time? The number decides how many concurrent tracks the streaming mode can serve,
   and therefore whether `AudioLoadPlanner` needs a track-count input at all.
4. **Do the vendored sources compile in Unity against .NET Standard 2.1 with no NuGet packages?**
   Specifically: does removing the `System.Runtime.CompilerServices.Unsafe` reference cost more than
   a few `MemoryMarshal` substitutions.
5. **Does the sample rate match?** A 44.1 kHz file on a 48 kHz device - who resamples, at what
   quality, at what cost. `AudioClip.Create` takes a frequency, so the engine does; that needs
   confirming rather than assuming.
6. **How much does a seek cost, through `PCMSetPositionCallback`?** `TrackTimeControl` re-seeks
   whenever it measures drift, so this is a hot path, not a rare one.
7. **Does it survive IL2CPP and managed stripping** on Android and iOS - no `Reflection.Emit`, and
   nothing the linker removes.
8. **Does a decoder thread survive a domain reload** in the Editor without leaking or hanging.

Two more that are not blocking but shape the work: whether **VorbisPizza** (a maintained NVorbis
fork) compiles under Unity at all - it targets modern .NET - and what a **corpus of awkward real
files** looks like (VBR MP3 with no Xing header, ID3v2 with a large embedded cover, chained Ogg
streams, 24-bit and float WAV, odd sample rates), since "works with any form" is only as true as the
corpus that proves it.

## Tests

- **Decoder round trips** belong to the library itself and are plain data work: a known WAV decodes
  to known samples; the same audio as WAV, MP3 and OGG decodes to the same shape within tolerance.
- **Seek correctness**: decoding from sample N equals decoding from zero and skipping N.
- **The awkward corpus** above, one case per file.
- **`AudioLoadPlanner`** is a pure function of content and settings and gets the treatment
  `TextureLoadPlanner` has.
- **No allocation in the reader callback** - a run that fails if the callback allocates at all.
- Per Rule 5, the library's `.asmdef` and its test assembly's `.asmdef` are the author's to add.

## Related

- `Docs/Issues/BUILTIN_LEVELS_HISTORY.md` - the duplication this removes, and the container decision
  it does not overturn.
- `Docs/Issues/ARCHIVE_HISTORY.md` - the in-memory level that cannot currently be heard.
- `Docs/Issues/TEXTURES_HISTORY.md` - `TextureLoadPlanner`, the shape `AudioLoadPlanner` copies.
