# CLAUDE.md - Assets/Code/Specifics

Platform- and channel-specific integrations, one assembly each. **`Specifics` depends on `Services`,
never the other way round**, and the only channel back down is a delegate the lower layer owns.

Read root `CLAUDE.md` first (code/text first, Unity assets only in small reported edits, English-only
comments, three attributes on every test, no commits). This file adds folder-local context only.

## Why the layer exists

`Services.Steam` used to be an ordinary folder inside `Services/`, with its pure half spread across
`Services.Shared/Steam/`. A second integration would have made that two-way and a third three-way,
with nothing saying which parts of `Services` were about the game and which were about one store. So
the specifics moved out: everything a build has because of WHERE it ships or WHAT it runs on lives
here, and `Services` goes back to being about the game.

```
      Core / GamePlayer / GameEditor / Shared
                       ▲
   Services.Shared → Services.Root → Services.{Game,Menu,GameEditor}
       │  ▲ owns the SEAMS (a static delegate each) that Specifics fills
       ▼  │
              Specifics.Shared          ← pure, tested
               ▲            ▲
      Specifics.Steam   Specifics.Android   ← native, untestable
```

## The four assemblies

| asmdef | Gate | Holds |
|---|---|---|
| `Specifics.Shared` | none | `Steam/` (workshop path math, install locations, library folders, the disk/query merge) and `Storage/` (`ISafNative`, `SafContentStore`, `SafMimeTypes`) |
| `Specifics.Steam` | `defineConstraints: ["BH_BUILD_STEAM"]`, `overrideReferences` on the three `Facepunch.Steamworks.*.dll` | `SteamRuntime`, `SteamWorkshopLevelSource`, `SteamWorkshopInstaller` |
| `Specifics.Android` | `defineConstraints: ["UNITY_ANDROID"]` | `SafNative` (JNI), `SafPickCallback`, `SafCallbackHelper`, `AndroidNativeStorage`, `AndroidStorageInstaller`, `AndroidLaunchArgsInstaller` |
| `Specifics.Shared.Tests` | `UNITY_INCLUDE_TESTS`, EditMode | everything above that is testable, which is all of `Specifics.Shared` |

`includePlatforms` is empty on all of them. **`Specifics.Android` is gated on `UNITY_ANDROID` rather
than `includePlatforms: ["Android"]` deliberately**: the define is set in the Editor too whenever the
Android build target is active, so the assembly compiles and can be read there, while
`includePlatforms` would exclude the Editor outright and make it invisible until a build.

## Three rules

### 1. Reaching down is a delegate, never a reference

`Specifics` sits above `Services`, so nothing in `Services` may name a type here. Every integration
therefore installs itself into a static field the lower layer owns, on
`[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]`:

- `Services.Shared/Steam/SteamWorkshopSourceProvider` ← `Specifics.Steam/SteamWorkshopInstaller`
- `Services.Shared/Storage/NativeStorageProvider` ← `Specifics.Android/AndroidStorageInstaller`
- `Services.Shared/Launch/LaunchArgsResolver.PlatformArgs` ← `Specifics.Android/AndroidLaunchArgsInstaller`
  (the intent's `bh` extra - a phone has no command line; `Docs/LAUNCH-ARGUMENTS.md`)

A build without that assembly never sets it, and every caller takes the null branch it already had
to write. `BeforeSceneLoad` is the latest hook still ahead of `RootScope` building its container.

**`SubsystemRegistration` resets the static first.** Enter Play Mode has domain reload disabled in
this project, so a field set in one Play session is still set in the next one - pointing at objects
the previous session destroyed. Every installer carries that reset; a new one owes it too.

### 2. Everything decidable without the native client goes to `Specifics.Shared`

`Services.Steam` had already established this: `SteamWorkshopPath`, `SteamInstallLocations`,
`SteamLibraryFolders` and `SteamWorkshopMerge` are pure, so they are tested and the rest is not.
`Storage/` repeats it - `SafContentStore` decides how a relative path becomes a document uri, which
names may be listed, when a folder is created and when a write commits, all against `ISafNative`,
so all of it runs in EditMode against `FakeSafNative` with no device anywhere.

### 3. A gated assembly gets no test assembly

`Specifics.Steam` and `Specifics.Android` have none and cannot usefully have one: a test assembly
under the same `defineConstraints` would not compile in an ordinary Editor session and would never
run. That is worse than empty, because it looks like coverage. Push the decidable half down instead.

## `Storage/` - the Android folder picker

**Full reference: `Docs/Architecture/ANDROID_STORAGE.md`** - the capability model, the two consent
screens and why `MANAGE_EXTERNAL_STORAGE` is refused. Plus each file's own header. In one paragraph:
Android 10+ returns a `content://` tree uri from a folder picker, not a path, so `System.IO` cannot
open it. `SafContentStore` is the **third** `IContentStore` implementation after the SDK's directory
and memory ones, which is what makes the whole level-package pipeline work on a phone without a line
of Android in it. Bytes cross JNI once per FILE through a staged temporary file - that is also what
hands `LevelPackageReader` the seekable stream it requires and a content provider cannot give.

**The store's methods run on a thread-pool thread.** `LevelPackageService` drives its pipeline
through `UniTask.RunOnThreadPool`, so `SafNative` attaches the calling thread to the JVM
(`AndroidJNI.AttachCurrentThread`, once per thread) and never detaches. The PICKERS are the opposite -
they start an Activity and must be awaited on the main thread, and their callback arrives on
Android's UI thread, which `SafCallbackHelper` hops off.

**No storage permission is declared anywhere.** SAF has none on Android 11+: the system picker IS
the consent, and `takePersistableUriPermission` is what makes it survive a restart. The grants are
the system's own state (`getPersistedUriPermissions`), so nothing about them is stored in
`UserSettings`.

## Java

`Assets/Plugins/Android/` holds `BHStorage.java`, `BHStoragePickerFragment.java` and
`BHStorageReceiver.java` - plain sources, compiled by Gradle, no `.aar` to build. The fragment is
headless and exists because `onActivityResult` needs a Fragment or an Activity and Unity owns the
Activity. `BHStorage` mirrors `ISafNative` one for one; **a member added on either side needs the
other**. Nothing there throws across JNI - every method answers with an empty string, false or -1,
because an exception crossing into IL2CPP is a crash rather than an error.
