# Builtin levels

> **Status:** built and shipped; recorded 2026-09-08. The code is
> `Assets/Code/Core/Editor/Builtin/`.

Levels the game itself ships, playable but not editable, and copyable into the player's own folder.
`LevelSourceIds.Builtin` has named the source since `ILevelSource` was written and nothing
implemented it. This is the design record for what does.

## What a builtin level is

- **Read-only.** It plays like any other level and the editor cannot open it.
- **Copyable.** The player can turn one into a level of their own, which is then ordinary and
  editable. This constrains everything below.
- **Updated only with the game.** No remote catalog, no download, no patching - which takes Play
  Asset Delivery, remote hosting and version skew off the table entirely.
- **Never staged to `persistentData`.** Not unpacked, not cached, not extracted before it plays.
- **It loads no faster than a player's own level, and that is the accepted floor.** Parity with what
  the game already does for ordinary content is the bar; beating it was not worth what it cost.

## The trilemma, and which corner was given up

A builtin level's images cannot be all three of these at once:

1. **one copy in the build**
2. **offline-quality compression** (BC/ASTC produced by the importer on a build machine)
3. **the original file recoverable** (so a copy is exact rather than approximate)

(2) is the one given up. (1) and (3) hold on every platform, always.

That single decision is what collapses the rest of the design, because **offline compression is only
available to an asset Unity imported, and an imported asset cannot give its original file back** - a
`Texture2D` in ASTC with `isReadable = false` yields no PNG, an `AudioClip` yields PCM and neither
Unity nor the BCL ships a Vorbis encoder. Keeping (2) therefore meant shipping every binary resource
twice: once imported to play from, once raw to copy from. Giving it up means nothing is imported,
nothing is duplicated, and a builtin level is simply a folder of the author's own files - the same
thing a player's level already is.

What it costs is exactly what a player's level already pays: `ImageConversion.LoadImage` and, where
the plan asks for it, `Texture2D.Compress` at load, both on the main thread, and audio decoded by
Unity's own decoder rather than pre-encoded. `Core`'s `TextureDecoder` and `TextureLoadPlanner` are
that path and are unchanged by any of this.

## Why StreamingAssets, and why the container was not a free choice

Once nothing is imported, every resource ships as raw bytes - and there the two containers are not
equivalent. One asymmetry decides it:

- **StreamingAssets hands over a URI**, which is what `UnityWebRequestMultimedia.GetAudioClip`
  requires and the only thing it accepts.
- **Addressables hands over bytes**, and there is no Unity API that turns bytes into an `AudioClip`.

Documents, textures and fonts read from bytes either way (`SerializationService`,
`ImageConversion.LoadImage`, `UniTextFont.CreateFontAsset`). Audio does not, so audio decides for
everything, and a single container can only be StreamingAssets.

With nothing imported, Addressables also buys nothing it could trade against that: LZ4 over PNG and
OGG that are already compressed is close to a no-op, per-platform asset variants are moot when there
are no assets, and per-platform group exclusion is moot when there is no duplication to exclude. Its
runtime cost, meanwhile, is already paid - `com.unity.localization` runs on Addressables, so the
catalog loads every launch regardless.

### Measured on device

Unity 6000.5.3f1, Xiaomi 2209116AG, Android 13 / API-33, walking the production path
(`PathUtils.GetPath` -> `ResourceUtils.ToFileUri` -> `ResourceUtils.CreateAudioClipRequest`), on a
**clean release APK install** - `streamingAssetsPath` is
`jar:file:///data/app/~~<hash>/<pkg>-<hash>/base.apk!/assets`, i.e. zip entries inside the package
rather than a folder anywhere.

- **Audio loads and plays out of the APK.** A 4.2 MB / 106.84 s stereo MP3: 26 ms to transfer, 4 ms
  to build the clip, and it plays. Ogg Vorbis and WAV likewise. `UnityWebRequest` handles the `jar:`
  scheme, so `ResourceUtils.ToFileUri` passing it through unprefixed is exactly right.
- **There is no directory, and that is why the index exists.** `File.Exists`, `Directory.Exists` and
  `Directory.GetFiles` all fail - `GetFiles` throws `DirectoryNotFoundException`. **No API lists
  StreamingAssets on Android**, so without a shipped list nothing is discoverable at all. An earlier
  development build deployed by Patch reported a real extracted folder
  (`/data/data/<pkg>/pram-shadow-files/assets`) where enumeration did work; that is an artifact of
  patching, never of a shipped build, and nothing may be designed against it.
- **`DownloadHandlerAudioClip.compressed` is honoured, and `AudioClip.loadType` lies.** The same MP3
  loaded twice, differing only in that flag: `getContent` took **4 ms** with it on and **385 ms** with
  it off - a factor of ~96, and the slow figure matches `ResourceUtils.CreateAudioClipRequest`'s own
  ~316 ms measurement of a real decompress-on-load. Yet `loadType` reported `DecompressOnLoad` in
  BOTH runs. So the flag works and the property is simply not meaningful for a clip Unity did not
  import - it reports an importer default. The concern that every level's music was silently decoding
  whole on Android is **refuted**; nothing in `ResourceUtils` needs changing.
- **The decode is where the cost is, not the transfer.** Timing `GetContent` separately is what shows
  it: the clip is built lazily on first access to the handler's `audioClip`, so a decompress-on-load
  lands there and nowhere else.

## Addressables leaves the level format entirely

`ResourceUriType.AddressableKey` is **removed**, not merely unused. It was added speculatively for
this feature ("for build-in levels", says its own comment) and this feature is what decided it is the
wrong shape: **a level is always a folder of files**, and a key into a Unity content catalog is the
one location a level can name that no other tool can open. That contradicts what the open SDK exists
for, so it goes for good rather than sitting in the enum as an option nobody should take.

**`StreamingAssets` WAS renumbered, 5 to 4.** An earlier draft of this file said the opposite, on
the grounds that leaving a hole costs nothing; the enum was written the other way and this records
what shipped. It is safe for one reason only - no level exists carrying either value. The feature
`AddressableKey` was reserved for never shipped, and `StreamingAssets` had no producer until the
baker written here became one. Had either been authored anywhere, the hole would have been the right
call: a value read back under a different name is data silently changing meaning, which no migration
can detect after the fact.

No model generation moved.

What it touches, and the list is short because nothing was ever built on it:

- the SDK enum, `PublishProfile.CreateStandard`/`CreateStrict` (two list entries), and one case in
  `LevelPackageBuilder`;
- `ResourceManager` - two cases and the `_addressableLoader` field, construction and disposal;
- `Core`'s `AddressableResourceLoader`, deleted, and with it `IBytesDataProvider`/`ITextDataProvider`,
  which are its only consumers and have **zero implementors** anywhere - a `TextAsset` implements
  neither, so those two branches of that loader never worked in the first place;
- two comments, and the dropdown in `BaseLevelResourceView` that currently skips the value.

**Nothing else in the game loses anything**: `AddressableResourceLoader` is reachable only from that
one `ResourceManager` case, and Addressables itself stays in the project for localization, which does
not go through this path.

While the case is being removed, `ResourceManager`'s `default:` branch should stop throwing
`ArgumentOutOfRangeException` and instead log and return `ResourceId.Null`. A level carrying a value
this build does not know is a missing resource, not an exception thrown across a loading screen -
the stance `LevelLoaderService` and `KeyBindingMask` already take, degrade toward the default rather
than toward a crash.

## Layout

A builtin level is a level folder, verbatim - the same shape as one in `persistentData/levels/`.

```
Assets/StreamingAssets/levels/
  index.json                    ["tutorial", "rush", ...]
  tutorial/
    level.json
    metadata.json
    logo.png
    music.ogg
```

- **`index.json` lists slugs, and it is the catalogue rather than an optimisation.** On a shipped
  Android build there is no directory to walk - measured above - so without this file not one builtin
  level is discoverable. It also records each level's document formats, which removes the extension
  probing `PathUtils.FindDataFile` does with `File.Exists`: that probe cannot work here, and the
  alternative is a wasted request per level to find out which of the two is present.
- **TWO formats per level, not one** (`{"slug": "volcano", "meta": "json", "level": "json"}`).
  `LevelMetaInfo` has always distinguished `MetaFormat` from `LevelFormat`, and a `metadata.json`
  beside a `level.bson` is ordinary authored data. They are words rather than the enum's numbers: the
  file is written by a baker and read by a person in a diff.
- **The catalogue is read PLAINLY, not through `SerializationService`.** That path is for versioned
  documents and refuses a type carrying no `[ModelGeneration]` outright - which this deliberately has
  none of, an envelope being the wrong shape for a hand-readable list. `BuiltinLevelIndex.Parse`
  owns it, so a catalogue that is not JSON at all costs the builtin levels and nothing else.
- **A slug names a level, never its `LevelId`.** A `SerializableGuid` is unreadable in a build, in a
  report and to a person; the id stays inside `metadata.json`, where identity belongs.
- **The index may later carry every level's metadata inline**, so the browser draws the whole
  catalogue from one request instead of one per level. It is not done now, and the reason is worth
  keeping: it saves N small reads and **cannot save the logos**, which are separate image files read
  per level whatever the index says. A catalogue the game ships is small, so that trade is not
  currently worth the metadata living in two places. Should it be done, `metadata.json` stays in each folder: a builtin
  level's folder must remain a real level folder, which is what makes copying a copy.

**Nothing rewrites URIs.** A builtin level's `level.json` is byte-identical to a player's: its
resources use `ResourceUriType.LevelPath`, resolved against the folder they live in. That falls out
of the `ResourceContext` fix below and is the largest single simplification here - no
`AddressableKey` rewriting, no requirement that the mapping be invertible, no inversion in the
unbaker.

## Baker and unbaker

An Editor-only ScriptableObject, following `Core/Editor`'s `ShapeGeneratorSettingsScriptable`
exactly - Editor-only assembly inside a runtime layer, `#if UNITY_EDITOR`, `[CreateAssetMenu]`.
Buttons are NaughtyAttributes `[Button]`, as on `StyleGenerator` and `AudioResourceGeneratorScriptable`.

**There is nothing to build, so there is no Build.** Both directions are a folder copy plus
validation, and `index.json` is rewritten as part of the copy rather than by a button of its own -
a separate Build would only ever be a button that has to be remembered after the one that mattered.

- **Sync** - `persistentData/levels/<SourceLevelId>/` into `Assets/StreamingAssets/levels/<slug>/`,
  then `index.json`.
- **Restore** - the same copy the other way, into `persistentData/levels/<SourceLevelId>/`.

### Two ids per entry, and Restore swaps their roles

An entry is a `Slug`, an `Include` flag, and **two** `LevelId`s:

- **`SourceLevelId`** - the author's working copy, the folder Sync reads
  (`PathUtils.GetLevelDirectoryInfo(levelId)` already resolves it, since level folders in
  `persistentData` are named by that GUID, so nothing has to be scanned).
- **`BuiltinLevelId`** - the identity the level ships under, and therefore the one every player's
  statistics and story progress attach to.

They must differ, because otherwise the author's own working copy and the shipped level are the same
level to the game: one `stats/<levelId>.json` for both, on the machine of the person most likely to
have both installed.

A builtin id is also STABLE ACROSS BAKES: it comes from the git-tracked `metadata.json` and is never
regenerated, because a rebake that changed it would wipe every player's progress on update.

So the copy is **not quite byte-for-byte**: exactly one field moves, `LevelMeta.LevelId` in
`metadata.json`. Sync writes `BuiltinLevelId` into it, Restore writes `SourceLevelId` back. That is
what "the ids swap roles" means, and it is the only edit either direction makes to the bytes it
carries - which the round-trip test has to allow for and must otherwise forbid.

**Only `metadata.*` goes through the model; `level.*`, the music and the images are copied byte for
byte** - measured on volcano, whose 16.5 MB `level.json`, 9.5 MB `audio.ogg` and `logo.jpg` are
identical across source, shipped and restored copies. That split is deliberate: a level document is
never re-serialized, so it cannot be normalised, reordered or lossily upgraded on its way into a
build.

**Metadata, being read as a model, is also NORMALISED to the current `LevelMeta`** - volcano's own
file gained `tags` and `duration`, 616 bytes to 641, because it was written before those fields
existed. That is an upgrade rather than a loss and it is idempotent, so "one field changed and
nothing else" is true of the SECOND Sync onward, not of the first. A round-trip test comparing
against a file written by an older build has to expect it.

A **third** id exists and belongs to neither: a player-facing copy mints a fresh one. Minting stays a
parameter of the unbaker rather than its behaviour - the shape the SDK's
`LevelPackageGenerator.Parameters.NewLevelId` already has, for the same reason.

### Both directions

**Overwrite in place, never delete-then-recreate.** A `.meta` is keyed by path, so overwriting a
file's bytes keeps its GUID; recreating loses it. A resource genuinely gone from the level is removed
with `AssetDatabase.DeleteAsset`.

**Validate rather than proceed quietly**: slug unique and latin, the two ids both present and
different from each other, `SourceLevelId` actually a folder in `persistentData`, and the id in the
copied `metadata.json` equal to whichever of the two that direction should have written.

## Copying a builtin level

Read each file with `UnityWebRequest` and write it with `File`. **Never `File.Copy` from
StreamingAssets** - the probe showed the files are physically reachable there once the scheme is
stripped, but what puts them there is not known, while `UnityWebRequest` works on every platform and
in every packaging.

Which files to copy comes from the level's own model plus its metadata, never from a directory
listing - the rule `Docs/Issues/ARCHIVE_HISTORY.md` already states for packaging, for the same
reason.

## Statistics and story progress

Per-level statistics (`stats/<levelId>.json`, `StatisticsStore`) are independent of all of this and
load in parallel. Three things about `LevelId` are not:

- **A player-facing copy must mint a new `LevelId`.** Sharing the original's id points both at one
  `stats/<levelId>.json`; the copy is editable, so a player could strip one bare, clear it in
  seconds, and have it counted against the builtin level - and, once there is a story, against story
  progress.
- **A builtin `LevelId` must be stable across bakes.** It comes from the git-tracked `metadata.json`
  and so is stable by construction, but the baker must never regenerate it and a test should pin
  that: a rebake that changes it wipes every player's statistics and story progress on update.
- **Story progress must survive a dangling `LevelId`.** Builtin levels change with the game, so one
  can be removed or replaced; an unknown step is skipped, never fatal and never a reset. The stance
  `LevelHints` already takes about itself.

Builtin cards show progress badges automatically, since `LevelsView` hands
`_browser.SetProgressSource(_statistics)` every source. Probably right, but a decision rather than a
discovery.

## Work list

0. **Remove `ResourceUriType.AddressableKey`** and everything reachable only from it - see
   "Addressables leaves the level format entirely". Independent of the rest and worth doing first,
   since it deletes code the later steps would otherwise have to keep working.
1. **`ResourceContext` carries the level's base location**, and `ResourceManager` resolves
   `LevelPath` against it instead of the hard-coded `persistentData/levels/<folder name>`. Purely
   runtime: `ResourceKey.Uri` is untouched, no format change, no
   migration, no generation move. It also fixes the workshop source, which is broken today for
   exactly this reason - such a level finds `level.json` and none of its images. **This is what makes
   a builtin `level.json` identical to a player's.**
2. **`ResourceManager`'s `StreamingAssets` branch must stop consuming `context.IdentifierDirectory`**
   as a subfolder. After (1) that field is a full path, and the two meanings must not mix.
3. **Reading a document must not need a `DirectoryInfo`.** `FileLoaderService`'s envelope methods
   probe extensions with `File.Exists` and read with `File.ReadAllBytesAsync`; neither works here.
   The format comes from `index.json`, so the probing disappears rather than being ported, and the
   read becomes one `UnityWebRequest`.
4. **`StreamingAssetsLevelSource`** - reads `index.json`, yields entries.
4b. **`LevelLocation`** carries where a level's files are - a `DirectoryInfo` or a base URI plus the
   two formats - and is what the loader takes instead of a directory. Deliberately not
   `LevelSourceEntry`: that one carries a `SourceId`, which is a fact about the SCAN and a concept
   belonging to the browser, and handing it down would make `Core` take a parameter it must not read.
5. **`LevelMetaInfo` learns to live without `DirectoryInfo`.** `IsValid()` stops meaning
   "`LevelDirectory != null`". Directory-backed levels keep a non-null `LevelDirectory`, so the 52
   read sites across 19 files are unaffected and only the few construction sites change. A builtin
   level's `LevelDirectory` is null, **and that null is what makes "the editor cannot open a builtin
   level" structural** - `EditorService`, `AutosaveService`, `LevelResourcesService` and
   `LevelPackageService` all reach for it.
6. **`LevelsCache` keys on `LevelDirectory.FullName`** and needs a key that covers a builtin level
   too - the resolved base, which both kinds answer. The same change fixes a dedup that never
   worked: a folder reached through two sources was loaded once and listed twice, since a cache hit
   fell through to the same `_list.Add` a miss did.
7. **`LevelsExplorer.Fetch` drops `if (!entry.IsDirectory) continue;`.**
8. **The baker/unbaker ScriptableObject**, and an Addressables-free `Core.Editor` (no new asmdef
   reference needed under this design).
9. **`LevelLoaderService.LoadMetaInfo` splits metadata from logo.** It loads the logo inside itself
   today, so card text cannot appear before art - for local levels as much as builtin ones.
   `LevelsView` is also not virtualised (no `ListView`), so logos are worth loading lazily.

`IContentStore` (SDK `Services/Content`) is **not required by this design** and should not block it.
It stays the right abstraction for packages and for the future server, and is worth doing on its own.

## Rejected

- **Addressables with imported assets plus raw twins.** Keeps corner (2) of the trilemma at the cost
  of corner (1): every binary resource ships twice. Rejected when the duplication was judged not
  worth offline compression.
- **Addressables with raw `.bytes` and no import.** Buys nothing over StreamingAssets and cannot load
  audio at all, since a clip needs a URI and a `TextAsset` is bytes.
- **A temp file in `Application.temporaryCachePath`** to feed `GetAudioClip` from bytes: write the
  track out, load it, delete on completion. It works, and the deletion is safe - a clip built by
  `DownloadHandlerAudioClip` outlives the handler, which `FileResourceLoader` already relies on. Not
  needed once audio is a file already, and it is a moving part that can fail (no space, permissions,
  a process killed mid-write). Recorded because it is the fallback if a container without URIs is
  ever forced.
- **A hand-written MP3/Vorbis decoder** producing an `AudioClip` from bytes. It would make every
  container equivalent and is genuinely valuable elsewhere - packages playable without unpacking, the
  future server, `MemoryContentStore` as a real runtime path. It is not a prerequisite here, and the
  hard part is not decoding to PCM but decoding *lazily* in `PCMReaderCallback` on the audio thread,
  with seeking, which is exactly what the editor's scrubbing stresses. Deferred as its own capability.
- **One `.tar.gz` per level.** Audio inside an archive is bytes again - the same dead end.
- **AssetBundles in StreamingAssets** (`AssetBundle.LoadFromFile`). Imported assets without
  Addressables, at the cost of a hand-rolled bundle and dependency manager - which is what
  Addressables is, and which this project already pays for.
- **Unpacking to a cache folder on first run.** Would let the whole existing filesystem stack serve
  builtin levels untouched, and is ruled out by "never staged to `persistentData`".
- **Reconstructing a PNG from an imported texture** by blit and readback when copying. It works
  regardless of `isReadable` - the generators already do it - but returns the block-compressed image
  decoded again, so a copy would be silently degraded and its PNG would re-compress worse. A copy has
  to be exact.

## Tests

- **Round trip** - a level folder synced in and restored out is byte-identical **except**
  `LevelMeta.LevelId`, which must read `BuiltinLevelId` in the project copy and `SourceLevelId` after
  Restore. The test asserts both halves: that one field moved, and that nothing else did. Pure file
  work; `AssetDatabase` only for the asset side.
- **`index.json` agrees with what is on disk** - every listed slug has a folder, every folder is
  listed, every recorded format matches the file present.
- **A copy mints a new `LevelId`** and leaves the original's statistics alone.
- Disk-touching cases write to `Application.temporaryCachePath`, as `LevelBackupServiceTests` does.
- The asset-side cases need an Editor test assembly; `Services.Editor` has none, so per Rule 5 the
  file is written and the `.asmdef` is the author's to add.

## Open

- **iOS is untested.** StreamingAssets there is a real folder in the app bundle and `UnityWebRequest`
  over `file://` is the documented way in, but nothing here has been run on a device.
- **Probe scaffolding must be deleted** before this ships: `Assets/StreamingAssets/probe/`
  (including `track.mp3`, a copy of licensed test music), `Assets/Code/Test/TestStreamingAssetsAudio.cs`
  and `Assets/Scenes/Tests/TestStreamingAssetsAudio.unity`.

## Related

- `Docs/Issues/TEXTURES_HISTORY.md` - the runtime decode path builtin levels now share with player
  levels.
- `Docs/Issues/ARCHIVE_HISTORY.md` - `IContentStore`, and composition computed from the model.
- `Docs/Issues/STATISTICS_HISTORY.md` - the per-level statistics files.
