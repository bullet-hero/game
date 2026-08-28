# Builtin levels

Levels the game itself ships, playable but not editable, and copyable into the player's own folder.
`LevelSourceIds.Builtin` has named the source since `ILevelSource` was written; nothing implemented
it. This is the design record for what does.

## What a builtin level is

- **Read-only.** It plays exactly like any other level and the editor cannot open it.
- **Copyable.** The player can turn one into a level of their own, which is then ordinary and
  editable. This is the feature that constrains everything below.
- **Updated only with the game.** No remote catalog, no download, no patching. Deliberate: it takes
  Play Asset Delivery, remote hosting and version skew off the table entirely.
- **Never written to `persistentData`.** A builtin level is not unpacked, staged or cached to disk
  before it plays. Also deliberate, and it is what rules out the "unpack once into a cache folder"
  design that would otherwise have let the whole existing filesystem stack serve builtin levels
  untouched.

## Two axes, and conflating them is the mistake

Every option here is a point on two independent axes, and the argument only becomes tractable once
they are separated:

- **The container** — Addressables, or StreamingAssets.
- **The asset form** — resources as assets Unity imported at build time (a `Texture2D` already in
  BC/ASTC, an `AudioClip` already encoded), or resources as the author's own files decoded at
  runtime the way a player's own level's are.

They are not independent in practice, and that is the finding that decides the container:
**StreamingAssets cannot hold imported assets.** Files under `Assets/StreamingAssets` are copied into
the build verbatim; Unity does not import them and there is no importer output to ship. Choosing
StreamingAssets is therefore choosing the runtime decode path, whatever else is said about it.

## Container comparison

The hypothesis this section exists to answer: *StreamingAssets, used correctly, gives better memory
and speed.* It does not, on either of those two axes. It does win elsewhere.

### Memory and load speed favour Addressables, and by a lot

Read off this project's own decode path (`Core`'s `TextureDecoder`, `TextureLoadPlanner`,
`ResourceUtils`), not from general reasoning:

- **`TextureLoadPlanner.ResolveCompression` maps `Auto` to `device.IsMobile`.** On desktop that is
  `false` - a runtime-decoded texture stays **RGBA32**. A 2048x2048 image is 16 MB of VRAM that way
  against 2 MB as BC1 or 4 MB as BC3. The importer decides this at build time and always compresses;
  the runtime planner deliberately does not, because a player's own image is theirs and the desktop
  default is to keep it whole.
- **Runtime `Texture2D.Compress` is not the importer's encoder.** It produces DXT/ETC-class formats,
  not ASTC, and it is a fast low-quality encoder by construction. The importer can emit ASTC at a
  chosen block size, which on the mobile targets is both smaller and better at equal size.
- **The decode allocates before it compresses.** `TextureDecoder` builds a full RGBA32 texture from
  `ImageConversion.LoadImage`, may `Repack` it into a second full texture, and only then calls
  `Compress`. The transient peak is up to twice the uncompressed image. Its own header records this,
  and the size cap exists to bound it.
- **All of it is main thread.** `LoadImage`, the repack blits and `Compress` are; an imported asset
  needs none of them, because the encode already happened on a build machine.
- **Audio load type is an import setting, and only an imported asset has one.** The runtime path is
  pinned to `CompressedInMemory` by `ResourceUtils.CreateAudioClipRequest` (`compressed = true`).
  That header rejects `Streaming` for the editor's scrubbing, which is the right call *there* - but a
  builtin level in play is exactly the case where streaming a long track is cheapest, and only an
  imported `AudioClip` can express it. StreamingAssets cannot say it at all.

### StreamingAssets wins on build size and simplicity

Honestly, and the first of these is significant:

- **No duplication.** With imported assets, copying a level to the player's folder needs the ORIGINAL
  files as well - see "The duplication" below - so every binary resource ships twice. Under
  StreamingAssets the file *is* the original, so a copy is a file copy and the second copy never
  exists. This is the single strongest argument for StreamingAssets and it is a real one.
- **No groups, no bundles, no catalog entries.** The baker becomes a folder copy.
- **Bundle compression buys little here anyway.** PNG and OGG are already compressed; LZ4 over them
  is close to a no-op.

### Two costs the hypothesis expects to avoid, which are not actually available

- **Addressables' runtime cost is already paid.** `Packages/manifest.json` carries
  `com.unity.localization` 1.5.12, and Unity Localization runs on Addressables - the catalog is
  loaded on every launch whether or not any level touches it. Moving levels to StreamingAssets
  removes no startup cost, because the startup cost is not theirs.
- **Android enumeration is a wash.** StreamingAssets is a `jar:` URI on Android, so
  `Directory.EnumerateDirectories` cannot list it and a manifest file is required; Addressables has
  labels. Neither is hard. Note that everything else about Android already works either way, because
  every resource read in this project goes through `UnityWebRequest` (`WebRequestUtils`,
  `ResourceUtils.ToFileUri`, which passes a `jar:` URI through unprefixed).

### Rejected: AssetBundles in StreamingAssets

`AssetBundle.LoadFromFile` over hand-built bundles would give imported assets without Addressables.
Rejected because it buys nothing here: the Addressables runtime is already loaded for localization,
`Core`'s `AddressableResourceLoader` is already written against it, and
`com.unity.addressables.android` is already in the manifest. What it costs is a hand-rolled bundle
and dependency manager - which is the thing Addressables is.

### Verdict

**Addressables**, for memory and load time, accepting the duplication as its price. The hypothesis is
right that StreamingAssets is smaller and simpler and wrong that it is faster or lighter at runtime.

This is reasoned from the decode path and from documented importer behaviour, not measured on this
project's content. `Services.Game.Tests`' `CorpusLoadTimeTests` already reports wall-clock load and
start/peak/end memory through the real composition - baking one real level both ways and running it
is what would settle it beyond argument, and it is cheap enough to be worth doing before the design
is built out.

## The duplication

A copy of a builtin level must produce a folder of real files: the player then edits it and may
share it. Reconstructing those files from imported assets fails, per type:

- **Textures - possible, lossy, rejected.** A blit to a RenderTexture plus a readback works
  regardless of `isReadable` (the generators already do exactly this). But what comes back is the
  block-compressed image decoded again, so the copy is silently degraded, and a PNG over block
  artifacts re-compresses worse than the original. The size cap may also already have changed the
  dimensions.
- **Audio - blocked.** `AudioClip.GetData` yields PCM and neither Unity nor the BCL ships a Vorbis
  encoder, so the copy could only be WAV: `ResourceUtils`' own measurement puts an 8.6 MB Vorbis
  track at roughly 90 MB of PCM. A level built on that is unshareable. With a `Streaming` import
  type - the right setting for a long track - `GetData` does not work at all.
- **Fonts - blocked.** There is no API returning the original `.ttf` from a `UniTextFont`.

So the original bytes ship alongside the imported assets, in a group that is never loaded during
play. **In practice the duplication is the music twice** - a few megabytes per level. Excluding only
textures from it would save little and degrade quality without saying so, and is not done.

The one way to remove the duplication entirely is to stop importing audio and write a temp file at
load time to feed `UnityWebRequest` - which reintroduces the on-disk staging this design rules out.
Recorded as the trade, not taken.

If the size becomes a problem on mobile, the raw group can be dropped from mobile builds through the
existing `BuildSpec` mechanism, at the cost of "copy this level" being desktop-only.

## Layout

Sources live in the project, under git, and are the source of truth. The bundle is never that.

```
Assets/Addressables/Levels/<slug>/
  level.json        Sync writes it verbatim. Git source of truth. NOT addressable, never shipped.
  metadata.json     Same.
  Assets/           Sync writes them verbatim. Unity imports them; import settings are hand-tuned
                    and live in the .meta beside each file. This is what plays.
  Raw/*.bytes       Sync writes them byte-identical, renamed so Unity keeps them opaque. Ships, and
                    is loaded only when a level is copied.
  Baked/*.bytes     Build Groups generates them. Derived, regenerable, need not be in git.
```

**`Raw/` is a separate folder because it has a different fate from the two documents at the root, not
because both are unused.** `Raw/` ships and is the only reason copying works in a build; `level.json`
and `metadata.json` do not ship at all. Group assignment by folder, one LFS rule per folder, and not
mixing `logo.png` with `logo.png.bytes` in the imported-assets folder are secondary reasons.

**The extension is kept inside the raw name** (`music.ogg.bytes`), and that is load-bearing:
`ResourceUtils.GetAudioTypeFromFileExtension` and `GetFontTypeFromFileExtension` resolve the type
from the extension, and the unbaker has to write the file back under its original name. The same
discipline as `level.json.gpg`, whose inner extension answers "which `SerializationType`".

## Groups and keys

- `builtin_index` - every level's `Baked/metadata.bytes` plus every logo. **One group for all
  levels**, not one per level: the browser opens the whole list at once, so N micro-bundles would be
  N catalog entries and N opens where one does. `PackTogether`.
- `builtin_<slug>` - that level's `Baked/level.bytes` and its imported resources. `PackTogether`.
- `builtin_<slug>_raw` - that level's `Raw/`. Never loaded during play. **Not split** the way the
  index is: it is read only while copying, and then entirely, so the split that serves browser
  responsiveness would serve nothing here.

Keys are invertible by construction, which is what makes the unbaker a string operation:

- `levels/<slug>/metadata`, `levels/<slug>/level`
- a resource: `levels/<slug>/<its original LevelPath uri>`
- a raw twin: `levels/<slug>/raw/<its original LevelPath uri>`

## The baker

An Editor-only ScriptableObject, following `Core/Editor`'s `ShapeGeneratorSettingsScriptable`
exactly - Editor-only assembly inside a runtime layer, `#if UNITY_EDITOR`, `[CreateAssetMenu]`, an
emitter beside it. Buttons are NaughtyAttributes `[Button]`, as on `StyleGenerator`,
`AudioResourceGeneratorScriptable` and `EasePresetScriptable`.

It holds a list of entries - a `Slug` (the folder name in the project, human-readable), a `LevelId`,
and an `Include` flag. A `LevelId` is enough to find the source with no scanning:
`PathUtils.GetLevelDirectoryInfo(levelId)` already exists and level folders in `persistentData` are
named by that GUID.

**A `LevelId` never appears in a group or bundle name.** It is a `SerializableGuid` and unreadable in
a build report or in Addressables Analyze; the slug is what names things, the id is what identifies
them.

Three buttons:

- **Sync** - pulls the level folder out of `persistentData` into the project. Does not touch
  `Baked/`.
- **Build Groups** - reads the two documents, rewrites every `ResourceKey.UriType` from `LevelPath`
  to `AddressableKey`, writes `Baked/*.bytes` as BSON, then creates or refreshes the groups and
  assigns addresses. `Include == false` keeps a level out of every group.
- **Restore** - the unbaker aimed at the project folder instead of `persistentData`. Reconstructs
  sources from what is baked, and is the natural harness for the round-trip test.

**Sync and Restore overwrite in place and never delete-then-recreate.** A `.meta` is keyed by path,
so overwriting a file's bytes keeps its GUID and its import settings; recreating the file loses both,
and with them the hand-tuned compression that is the entire point of importing. A resource genuinely
gone from the level is removed with `AssetDatabase.DeleteAsset`, which takes the `.meta` with it
deliberately.

**Restore does not mint a new `LevelId`; a player-facing copy does.** Minting is a parameter of the
unbaker rather than its behaviour - the same shape as the SDK's
`LevelPackageGenerator.Parameters.NewLevelId`, which exists for the same reason.

Both buttons validate rather than proceed quietly: slug unique and latin, the `LevelId` actually
present in `persistentData`, and the id in the baked metadata equal to the one in the asset.

## What has to change in existing code

- **`ResourceContext.IdentifierDirectory` holds only the folder NAME, and `ResourceManager` resolves
  `LevelPath` against a hard-coded `persistentData/levels/<name>/`.** Every non-local source is
  therefore broken today, workshop included: such a level finds `level.json` and none of its images.
  It becomes a full path. **Purely runtime** - `ResourceUriType` is untouched, `ResourceKey.Uri` is
  untouched, no format change, no migration, no `DataVersion` move.
- **`AddressableResourceLoader`'s `Bytes` and `Text` branches do not work.** They resolve
  `IBytesDataProvider` / `ITextDataProvider`, which are this project's own interfaces
  (`Core/Services/Loaders/`) with **zero implementors** - a `TextAsset` implements neither. A
  `TextAsset` branch is needed, and `Bytes` is exactly what `Baked/` and `Raw/` load through. The
  `Texture`, `Audio` and `Font` branches are complete and need nothing.
- **The envelope layer moves from `DirectoryInfo` to `IContentStore`** (SDK `Services/Content`).
  `FileLoaderService`'s four envelope methods and `LevelLoaderService`'s seven; the internals
  (`SerializePayload`, `DeserializePayload`, the crypto, the `SerializerGate`) already work on
  `byte[]` and do not move. `PathUtils.FindDataFile` / `FindProtectedDataFile` / `IsLevelProtected` /
  `DeleteOtherFormats` map onto `ExistsAsync` / `ListAsync` / `DeleteAsync` with no interface change.
  One seam to remember: `IContentStore` is `ValueTask` (the SDK is BCL-only, a future server DLL),
  `Core` is `UniTask`.
- **`LevelMetaInfo` gains a `Store` and keeps `LevelDirectory`.** `IsValid()` becomes
  `Store != null && Meta != null`. Directory-backed levels keep a non-null `LevelDirectory`, so the
  52 read sites across 19 files are unaffected; only the few construction sites change. A builtin
  level has a null `LevelDirectory`, **and that null is what makes "the editor cannot open a builtin
  level" structural** - `EditorService`, `AutosaveService`, `LevelResourcesService` and
  `LevelPackageService` all reach for it.
- **`LevelsCache` keys on `LevelDirectory.FullName`** and needs a key that covers an address too.
  `IContentStore.Name` is not it - by its own contract that is a label for a log line, not identity.
- **`LevelsExplorer.Fetch` drops `if (!entry.IsDirectory) continue;`**, and `ILevelSource` gains
  `IContentStore Open(LevelSourceEntry)` - a source knows how to open its own entries.
- **`LevelLoaderService.LoadMetaInfo` loads the logo inside itself.** Splitting metadata from logo is
  what actually makes card text appear before art, and it is not an Addressables question at all -
  local levels have the same stall today. Bundle layout does not help here: a local Addressables
  bundle is opened, not read whole, and `LoadAssetAsync<T>` reads only the requested asset, so
  splitting the index into text and logo bundles would buy nothing that ordering already gives.
  `LevelsView` is also not virtualised (no `ListView`), so logos are worth loading lazily.
- **`Core.Editor` needs an Addressables Editor reference**, added through the AssemblyBuilder asset
  in `Assets/Code/Architecture/`.

## Statistics and story progress

Per-level statistics (`stats/<levelId>.json`, `StatisticsStore`) are independent of all of this and
load in parallel. Three things about `LevelId` are not:

- **A player-facing copy must mint a new `LevelId`.** Sharing the original's id points both at one
  `stats/<levelId>.json`; since the copy is editable, a player could strip a copy bare, clear it in
  seconds, and have it counted against the builtin level - and, once there is a story, against story
  progress. The SDK already decided this the same way for the same reason
  (`LevelPackageGenerator.ReadMeta`).
- **A builtin `LevelId` must be stable across bakes.** It comes from the git-tracked
  `metadata.json`, so it is stable by construction, but the baker must never regenerate it and a test
  should pin that: a rebake that changes it wipes every player's statistics and story progress on
  update.
- **Story progress must survive a dangling `LevelId`.** Builtin levels change with the game, so a
  level can be removed or replaced; an unknown step is skipped, never fatal and never a reset. The
  same stance `LevelHints` already takes about itself.

Builtin cards will show progress badges automatically, since `LevelsView` hands
`_browser.SetProgressSource(_statistics)` every source. Probably right - but a decision, not a
discovery.

## Tests

- **Document round trip** - `Level` baked to `AddressableKey` form and unbaked back to `LevelPath`
  equals the original. Pure model work, no `AssetDatabase`, so it belongs in `Core.Tests`. A full
  level round trip is `Extreme` by the project's own scale.
- **`LevelId` stability** - a rebake does not change it.
- **Asset side** - the groups exist, every key resolves, `Raw/` holds exactly the level's binary
  resources. Needs `AssetDatabase`, so an EditMode test in an Editor assembly; `Services.Editor` has
  no test assembly yet, so per Rule 5 the file is written and the `.asmdef` is the author's to add.
- Disk-touching cases write to `Application.temporaryCachePath`, as `LevelBackupServiceTests` does.
- Moving the envelope layer onto `IContentStore` lets several existing `Core.Tests` cases run against
  a `MemoryContentStore` instead of the disk, which moves them off `Hard`.

## Related

- `docs/issues/TEXTURES_HISTORY.md` - the runtime decode path this design routes around.
- `docs/issues/PACKAGE_HISTORY.md` - `IContentStore` and why the SDK's "reads no files" rule was
  lifted.
- `docs/issues/STATISTICS_HISTORY.md` - the per-level statistics files.
