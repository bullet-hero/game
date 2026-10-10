# Resources: registries, loaders and the level-open flow

What `Core.Services` does between a level naming an image, a font or a track and a job drawing or playing
it. How an image is decoded is `TEXTURE_LOADING.md`; this file is the lifecycle around it.

## Level open and close

- `RegistryManager.RegisterGameDefined` registers what ships with the game once per app session
  (`GameResources` presets, the null texture, the shape meshes); it bypasses Addressables.
  `LoadUserDefined` / `UnloadUserDefined` handle a level's whole `LevelResources` on open and close.
- `AddUser*` / `RemoveUser*` / `ReloadUserTexture` are the incremental single-resource counterparts the in-game
  editor uses on an open level. They manage runtime registration only: the caller keeps the level
  model's `LevelResources` lists (the persisted source of truth) in sync.
- **A declared resource is not necessarily a loaded one.** The three `Load*Async` passes skip whatever
  failed and keep the level open, so an id read out of `LevelResources` may have no registry entry. Code
  walking a level's own resource dictionaries takes the `Try` variants (`TryGetResourceId_*`,
  `TextureRegistry.TryGetTexture`), never the indexers.
- **Reloading is not remove-then-add.** A removal drops the registration first, and a load that then
  fails (file deleted under the editor, decode returned nothing, base location unresolved) leaves the
  id registered nowhere: nothing throws, `BuildInstancesJob.GetMaterialId` falls back to the Null
  texture's material and every object with that image draws untextured white for good. So the new file is
  decoded FIRST and the old registration dropped once the replacement is in hand; the cost is both
  images in memory for one swap.
- The author's half of an image's load options travels with the resource and is spliced into the
  level-wide `ResourceContext` per resource at load; everything else in the context is level-wide.
- **Progress** is reported only when the level has resources, counted per resource (not per byte)
  and over the three families together, since they load in parallel and the player waits for all of
  them. A level with none leaves the screen untouched instead of flashing 0%. Weighting by size would
  need every length before the first read.

### Parallel load limit

The player owns the count (`UserSettings.General.ResourceParallelLoadCount`), read live. A
`SemaphoreSlim` cannot be resized, so the live value is honoured by REPLACING it, only when nothing
holds a permit (`_inFlight`) and nothing waits (`CurrentCount` back at capacity). In-flight work keeps
the instance it acquired from. The replaced semaphore is dropped, not disposed: nothing touches
`AvailableWaitHandle`, the only thing `Dispose` frees, and disposing one a waiter is parked on throws
irreproducibly.

## ResourceManager and the two loaders

- Two sources by design: the pool capacity is an engine reserve on the project asset
  (`ResourceSettings`); the web timeout (`ResourceWebTimeout`) is the player's and is read live from the
  `GeneralSettings` group the loaders hold, so a change reaches the next request. The timeout is rounded
  to whole seconds and floored at 1: `UnityWebRequest.timeout` is an int and 0 means "no timeout".
- `LevelBase` + uri compose through `ResourceUtils.CombineUri` only. `persistentDataPath` is not
  prefixed: `Path.Combine` drops it for an absolute base but not for a `jar:` base, which produced
  `/data/.../jar:file:///...` on Android alone. `CombineUri` refuses a rooted uri.
- A StreamingAssets uri is relative to StreamingAssets only; the context base is never folded in
  (it can already be a StreamingAssets uri for a builtin level).
- An unknown `ResourceUriType` is a missing resource, not an exception (reachable from authored data).
- `WebResourceLoader` fetches an image as bytes, not through `UnityWebRequestTexture`:
  `DownloadHandlerTexture` decodes itself, which is the decision `TextureLoadPlan` exists to make, and
  one decoder for both loaders keeps a level identical wherever its image came from.
- Web audio asks the extension first and falls back to a HEAD request only for a uri with no extension
  (a content server handing out ids). HEAD-first cost a whole round trip per track on mobile data.

## Registries

- **`TextureRegistry`** keys materials by TEXTURE, not by resource id: distinct textures need their own
  pair because a Texture cannot be set per instance in a DOTS-instanced batch. A PAIR (opaque and
  transparent) because render state comes from the material and an object picks its path per object
  (`ShaderType`). Both are refcounted against the texture, so unregistering one id never pulls a shared
  texture from under the others. The reverse map keeps only the LAST id registered on a shared pair; it
  serves editor lookups and nothing on the render path reads it.
- Unregistering a material id does not destroy the `new Material(...)` the registry created, so
  `_materials` is keyed by `BatchMaterialID` (not by texture) and `Clear` walks it: a pair built for a
  null texture never enters `_materialsByTexture` and would otherwise leak for the session.
- "No texture" is a real registrable resource (`RegisterNull`), not a downstream special case: editor
  overlays and most of the avatar draw a bare tinted shape.
- The texture UV rect is the one field of a texture resource that is not a load input, so it changes
  without a reimport (the registry is its single writer; the material pair is untouched and no
  `BatchMaterialID` moves; the caller re-syncs `ShapeInstancesGroup.SetTextureUV`). An unregistered
  resource is ignored silently, since a failed image's author may still edit the number.
- **`ShapeMeshRegistry`** resolves a SHAPE id to the `BatchMeshID` of its geometry (keyed by shape, so a
  triangle can carry its own image). One map, two tiers: a built-in shape is baked at edit time
  (`ShapePresetLibraryScriptable`), a level's `CompositeShape` is built at load and destroyed at unload.
  An unresolvable id draws nothing - never a quad, which would hide the bug behind plausible output.
- The shape registry also owns one degenerate-triangle mesh for VFX Graph: ECS says "draw nothing" by
  absence (`MeshIds[i] == 0`), but `VisualEffect.SetMesh` throws on null and leaving the property unset
  hands the slot back to the graph's own quad. Three coincident vertices shade no fragment while every
  bound buffer is real; an empty mesh is not guaranteed to survive binding. It outlives `Clear` because a
  pool slot can still hold it, and one mesh per session needs no id.
- `GameResourceMetaRegistry` (licensing lists): linear scan per family. The assets number in tens while
  the ids they cover run into hundreds, so a dictionary would be the bigger structure and need a rebuild
  on every range edit. A missing record is not an error: `TryGet == false` means "nothing to credit".

## Small services

- `LocalizationService` is the one place that knows the current language. It exposes no event on
  purpose: `GameData.OnSettingsChanged` is the channel and `Services.Root`'s `SettingsApplier` turns it
  into `SetLanguage`. Level text is resolved by `TextsGroup`, which holds the result and re-resolves on
  change. A `SystemLanguage` maps only to the codes the format names; anything else is the default.
- `InframeEffectIdPool` mints `EffectId.NewGuid()`: `new()` is `Guid.Empty == EffectId.Null` every time,
  and a second avatar effect then threw on a duplicate key in `EffectInstancesGroup`.

## Resource URIs and audio requests (`ResourceUtils`)

- **A local file needs a real scheme** (`ToFileUri`): `UnityWebRequest` fails a bare `/storage/...` on
  Android while Windows tolerates a bare drive path - which is what let every level-local audio file load
  on PC and silently fail on phones. Every filesystem read goes through it, and a path that already carries
  a scheme (Android's StreamingAssets is a `jar:` URI) passes untouched; prefixing one gives
  `file://jar:file://...`.
- **A resource is joined onto its level base without `Path.Combine`**, for three reasons: it DISCARDS its
  left argument when the right one is rooted (an authored `"/music.mp3"` would resolve outside the level
  folder, refused now); on Windows it joins with a backslash, illegal in a URI path, and `ToFileUri` passes
  a string that already has a scheme through untouched; and it cannot follow `PathUtils.GetPath`, since a
  rooted base drops the `persistentDataPath` prefix while a `jar:` base does not (`/data/.../jar:file:///...`),
  which fails on Android alone. A refusal returns null, which every caller already treats as a missing
  resource.
- **Every audio request is built in one place, but the mode is `AudioLoadPlanner`'s answer.**
  `DownloadHandlerAudioClip` defaults to `DecompressOnLoad`: the whole file is decoded to PCM on the MAIN
  thread when the request completes (it shows as `SoundManager.LoadFMODSound`, Unity's own backend, not the
  FMOD Studio integration). An 8.6 MB Vorbis track measured ~316 ms of that and ~90 MB resident; a 4.2 MB MP3
  measured 385 ms against 4 ms on a device (`BUILTIN_LEVELS_HISTORY.md`). `CompressedInMemory` keeps the
  compressed bytes and decodes while playing - no spike, an order of magnitude less memory - and moves the cost
  to READING samples (`AudioClip.GetData` answers nothing) and to seeking (nearest packet), which is exactly
  where the editor lives. **Streaming is deliberately not used**: it is cheaper again on memory, but a
  streamed clip cannot be played by two sources at once and seeking it is the most expensive of the three,
  the wrong trade for a timeline scrubbed by hand.
- **The audio format list is closed on purpose**: MP3, WAV and OGG Vorbis, the exact set every file picker
  filters to (`wav,mp3,ogg`) and `SafMimeTypes` knows. Alternative extensions of the same three (`.wave`,
  `.oga`) are not offered and `.mp2` is a different codec entirely. Supporting a format is a decoder, a
  corpus of awkward real files and a platform matrix, not a line in a switch.
