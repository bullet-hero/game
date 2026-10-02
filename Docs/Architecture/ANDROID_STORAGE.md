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

Three plain `.java` files in `Assets/Plugins/Android/`, compiled by Gradle with no `.aar` to build.
`Assets/Code/Specifics/CLAUDE.md` carries the assembly-level detail.
