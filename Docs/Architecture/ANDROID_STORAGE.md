# Reaching the file system on Android

A file picker on Android 10+ answers with a `content://` document uri, **not a path**, so `System.IO`
cannot open what the player chose. That is why `FileSystemService` was a no-op on mobile for so long,
and with it the whole editor's ability to take a file in or hand one out.

The feature spans three assemblies, which is why it is recorded here rather than in any one of them:
`Specifics.Shared` / `Specifics.Android` own the SAF store and the JNI, `Services.Shared` owns the
seam and the consent screen, `Services.Root` owns the revocation screen.

## `MANAGE_EXTERNAL_STORAGE` is not the answer and never will be here

It would hand back real paths and every existing line would work, but Google Play allows it only to
file managers, backups, antivirus and document-management apps, and `Spec_ANDROID_GOOGLEPLAY` exists.
It stays available as a possible later addition for the FREE and RUSTORE specs; it is not the
foundation.

## `SafContentStore` is the THIRD `IContentStore`

After the SDK's directory and memory ones - which is exactly what that interface's own header
promised would be possible. Everything above it (`LevelArchiveBuilder`, `LevelArchiveWriter`,
`LevelArchiveReader`, `TarGzService`) reaches Android with no Android in it, and **the SDK gains
nothing at all**: it stays `noEngineReferences` and stays shippable as a server DLL.

The store lives in `Specifics.Shared`, written against `ISafNative`, so all of it is covered by
EditMode tests against a fake with no device attached.

## `Services.Shared`'s `Storage/` is the seam

`PickedLocation` answers "is this string a path or a uri" - a REAL scheme test, since `C:\Levels`
carries a colon exactly where a scheme's would be - and `PickedLocationStores` is **the only thing
allowed to open a picked location**. That exclusivity is what lets `FileSystemService` keep returning
a bare `string`: the string can lie about being a path, and one funnel is the guard.

## `FileSystemService` answers FOUR capabilities, not one bool

`CanPickFile` / `CanPickFolder` / `CanSaveFile`, `CanRevealFolder`, and `CanUseRawPaths`. Android has
the pickers and neither of the other two, and a button greyed on the wrong one either hides a feature
that works or offers one that silently fails.

**`CanUseRawPaths` is what gates a FEATURE rather than a button**: anything that keeps a picked
location as an `AbsolutePath` resource needs a real `System.IO` path, which a `content://` document is
not. A picked song is staged into the level's own folder instead (`EditorCreateLevelView`), and
browsing for an absolute-path resource is honestly unavailable there.

## The pickers are `UniTask` now, on every platform

SAF answers through an Activity result, frames later. The desktop path completes inside the returned
task, so no desktop gesture changed.

## Bytes cross JNI once per FILE, through a staged temporary file

That is also what hands `LevelArchiveReader` the SEEKABLE stream it requires and a content provider
cannot give, and it makes `OpenWriteAsync`'s "complete once the stream is disposed" contract
literally true - the commit IS the dispose.

The store's methods run on a THREAD-POOL thread (`LevelArchiveService` drives the pipeline through
`UniTask.RunOnThreadPool`), so `SafNative` attaches the calling thread to the JVM and never detaches.
The pickers are the opposite and must be awaited on the main thread.

## No storage permission is declared anywhere, and none is needed

SAF has no runtime permission on Android 11+: the system picker IS the consent, and
`takePersistableUriPermission` is what makes it survive a restart. The grants are the system's own
state (`getPersistedUriPermissions`), so nothing about them is stored in `UserSettings` and no model
generation moved.

## What replaces a permission dialog is TWO screens

They are two because giving and taking back are different acts.

- `Services.Shared`'s **`StorageConsentView`** explains the ask ONCE per install, before the first
  system picker (`FileSystemService.ConsentedAsync`, flagged in `PlayerPrefs` - a bool about the
  system's own grants has no business in `settings.json`). The flag is written only on ACCEPT, so
  backing out asks again rather than locking the player out.
- `Services.Root`'s **`StorageAccessView`** - Settings > Other, beside the cache sweeps - lists the
  grants the system still holds and gives one back. It is **absent** rather than empty on desktop, it
  caches nothing (a folder can be deleted or revoked from Android's own settings without the game
  hearing), and revoking goes through `DangerousActionView` while consenting does not: taking access
  back loses something the picker has to grant again.

## The Java side

Three plain `.java` files in `Assets/Plugins/Android/` - `BHStorage.java`,
`BHStoragePickerFragment.java` and `BHStorageReceiver.java` - compiled by Gradle with no `.aar` to
build. The fragment is headless and exists because `onActivityResult` needs a Fragment or an
Activity and Unity owns the Activity. `BHStorage` mirrors `ISafNative` one for one; **a member added
on either side needs the other**. Nothing there throws across JNI - every method answers with an
empty string, false or -1, because an exception crossing into IL2CPP is a crash rather than an error.

On the C# side, `SafNative` attaches a thread-pool thread to the JVM with
`AndroidJNI.AttachCurrentThread`, once per thread, and never detaches; the pickers' callback arrives
on Android's UI thread, which `SafCallbackHelper` hops off. The assembly layout (`Specifics.Shared` /
`Specifics.Android`, the installer seam) is `SPECIFICS_LAYER.md`.

## Details the code keeps one line of

- **`INativeStorage` speaks only `string`, `Stream` and `IContentStore`.** Nothing about SAF, content
  uris, document providers or JNI reaches `Services.Shared`, which keeps the Android stack out of the
  builds that never run it. `NativeStorageProvider` is the inverted dependency, the shape
  `SteamWorkshopSourceProvider` has: `Specifics.Android` compiles only under `UNITY_ANDROID`, so this
  side owns a delegate whose default is "there is no native storage" and that side installs itself on
  startup. `IsAvailable` asks the implementation, because the assembly also compiles in the Editor under
  the Android target, where there is no JVM. The pickers are async and the IO is not: a picker starts an
  Activity and answers frames later on the main thread, while the IO runs inside
  `UniTask.RunOnThreadPool`, once per file. An implementor owes main-thread marshalling on the first
  group and thread attachment on the second.
- **`PickedLocation` is a string, not a type**, because `LevelLocation.BaseLocation` and
  `ResourceKey.UriType` already carry the same "path or uri" convention and a third spelling would be a
  third thing to keep in step, and because it must survive a `TextField` (`BaseLevelResourceView` lets
  the author type a location). The test is a REAL scheme - a letter, then letters/digits/`+`/`-`/`.`,
  at least TWO characters, then a colon - since two characters is what excludes every drive letter.
  The `//` is not part of it: `jar:file:///...` is how `StreamingAssetsLevelSource` reads an APK, and
  looking for `://` finds the second colon there and misfiles a uri as a path.
- **`PickedLocationStores` replaced four literals in `LevelArchiveService`** (two `new FileStream`, one
  `new DirectoryContentStore`, one `Directory.Exists`), each a silent no-op on a uri. A real path
  always takes the desktop branch even on Android (a build may pick up a path from its own
  `persistentDataPath`), decided on the string alone.
- **`FileSystemService`'s consent flag gates the pickers only**: `CanPickFile` and friends stay true
  either way, since declining is this attempt rather than the feature and a greyed button would be a
  permanent answer to a one-off question. The save picker is the only one that names a file that does
  not exist yet, so it takes a default name; its extension is passed WITHOUT the dot like `OpenFile`'s,
  while SAF wants it ON the name.
- **`SafContentStore` is rooted by construction.** It holds one TREE uri and is addressed only by
  relative paths through `ContentPath.Require`; a document uri is resolved by walking the tree one
  segment at a time, so a name cannot name a sibling of the root however it is spelled - structurally
  stronger than the directory store's string comparison. It lives outside the SDK because it needs
  `Application.temporaryCachePath` and a JVM. Resolution is cached per store and per session (every uri
  lookup is an IPC round trip, and a two-hundred-file archive would re-walk its chain two hundred
  times); a store is built for one export or import and thrown away. `create` applies to FOLDERS as
  well as the file, as `DirectoryContentStore.OpenWriteAsync` does. A write commits exactly once
  (`MemoryContentStore.CommittingStream` carries the same guard), since `Dispose` can run twice.
- **`ISafNative` mirrors `BHStorage.java` one for one** and has no `AndroidJavaObject` in a signature,
  so the store is tested against `FakeSafNative` (children addressed by NAME within a folder, opaque
  uris, names no store path can hold). Bytes move through a FILE because a Java `InputStream` cannot
  become a .NET `Stream` without marshalling every read across JNI. `SafNative` attaches pool threads
  and never detaches (re-attaching per call churns, detaching a thread the runtime owns crashes the
  JVM on shutdown); a cancelled picker and every failure answer null, which keeps each caller's one
  existing null branch; it reads `UnityPlayer.currentActivity` because the file cannot be
  desktop-compiled and that accessor is the long-stable one. `IsAvailable` is also an Editor check.
- **A picker callback arrives on Android's UI thread.** `SafCallbackHelper` (one lazy, kept
  `DontDestroyOnLoad` object, a plain `Action` queue under a lock - one modal picker at a time) hops it
  onto the main thread; `SafPickCallback` resolves the helper in its CONSTRUCTOR, never in `OnPicked`,
  since creating a `GameObject` off the main thread takes the app down, and `[Preserve]` on `OnPicked`
  is load-bearing (IL2CPP strips it and the proxy answers `NoSuchMethodError`).
  `AndroidStorageInstaller` resets its static on `SubsystemRegistration` or every picker after the
  first hangs on a destroyed helper.
- **`SafMimeTypes` is our table, not Android's `MimeTypeMap`**: that map is the device's, differs
  between OEM builds and answers null for ordinary extensions, whereupon the provider appends a second
  extension (`level.json.txt`). `application/octet-stream` is the fallback and providers leave a name
  alone under it; the table only answers what to tell a provider at creation, never how to read.
- **`AndroidNativeStorage` owns the temp root** (the OS cache, clearable at will; staged files are in
  flight for one stream). A document picked for READING gets no persisted grant - `ACTION_OPEN_DOCUMENT`
  lasts until restart and the bytes are copied within the same gesture; only a folder is worth
  remembering. It duplicates two staging helpers the store has privately, since they serve a single
  picked document that belongs to no store.
