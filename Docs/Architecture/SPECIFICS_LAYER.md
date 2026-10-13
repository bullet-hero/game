# The Specifics layer: platform and channel integrations

Split out of `Assets/Code/Specifics/CLAUDE.md`, which keeps the summary and links here.

Platform- and channel-specific integrations, one assembly each. **`Specifics` depends on `Services`,
never the other way round**, and the only channel back down is a delegate the lower layer owns. The
Steam half (Workshop, Discord) is `STEAM_INTEGRATION.md`; the Android storage half is
`ANDROID_STORAGE.md`; the Google Play half is the "Google Play" section below.

## Why the layer exists

`Services.Steam` was once an ordinary folder inside `Services/`, with its pure half spread across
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
               ▲            ▲                  ▲
      Specifics.Steam   Specifics.Android   Specifics.GooglePlay   ← native, untestable
```

## The assemblies

| asmdef | Gate | Holds |
|---|---|---|
| `Specifics.Shared` | none | `Steam/` (workshop path math, install locations, library folders, the disk/query merge, `WorkshopItemClassifier`, `WorkshopTags`, `WorkshopRequestValidator`, and `Steam/Discord/DiscordUpdateThrottle`) `Storage/` (`ISafNative`, `SafContentStore`, `SafMimeTypes`) and `Store/` (`ReviewPromptPolicy`, `StoreReviewThrottle` - shared by every store integration) |
| `Specifics.Steam` | `defineConstraints: ["BH_BUILD_STEAM"]`, `overrideReferences` on the three `Facepunch.Steamworks.*.dll` | `SteamRuntime`, `SteamWorkshopItems` (the query + disk scan both sources share), `SteamWorkshopLevelSource`, `SteamWorkshopCollectionSource`, `SteamWorkshopPublisherImpl`, `SteamContentDescriptors`, `SteamWorkshopInstaller`; `Discord/` (`DiscordRuntime`, `DiscordPresenceInstaller`), referencing the vendored `Discord.Sdk` |
| `Specifics.Android` | `defineConstraints: ["UNITY_ANDROID"]` | `SafNative` (JNI), `SafPickCallback`, `SafCallbackHelper`, `AndroidNativeStorage`, `AndroidStorageInstaller`, `AndroidLaunchArgsInstaller` |
| `Specifics.GooglePlay` | `defineConstraints: ["UNITY_ANDROID", "BH_BUILD_GOOGLEPLAY"]` | `PlayTaskListener` (a Play `Task` as a `UniTask`), `PlayActivity`, `PlayReview`, `PlayAppUpdate`, `GooglePlayInstaller` - all JNI, no Java of its own |
| `Specifics.Shared.Tests` | `UNITY_INCLUDE_TESTS`, EditMode | everything above that is testable, which is all of `Specifics.Shared` |

`includePlatforms` is empty on every runtime one (the test assembly is `["Editor"]`).
**`Specifics.Android` is gated on `UNITY_ANDROID` rather than `includePlatforms: ["Android"]`
deliberately**: the define is set in the Editor too whenever the Android build target is active, so
the assembly compiles and can be read there, while `includePlatforms` would exclude the Editor
outright and make it invisible until a build.

## Rule 1: reaching down is a delegate, never a reference

`Specifics` sits above `Services`, so nothing in `Services` may name a type here. Every integration
therefore installs itself into a static field the lower layer owns, on
`[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]`:

- `Services.Shared/Steam/SteamWorkshopSourceProvider` (`Provider`, `CollectionProvider`,
  `Initializer`) and `SteamWorkshopPublisher` (`Publisher`, `OpenItemPage`) ←
  `Specifics.Steam/SteamWorkshopInstaller`
- `Services.Shared/Steam/Discord/DiscordPresence` (`Initializer`, `Sink`) ←
  `Specifics.Steam/Discord/DiscordPresenceInstaller`
- `Services.Shared/Storage/NativeStorageProvider` ← `Specifics.Android/AndroidStorageInstaller`
- `Services.Shared/Launch/LaunchArgsResolver.PlatformArgs` ←
  `Specifics.Android/AndroidLaunchArgsInstaller` (the intent's `bh` extra - a phone has no command
  line; `Docs/LAUNCH-ARGUMENTS.md`)
- `Services.Shared/Store/StoreReview.Request` and `StoreUpdates` (`Check`, `Complete`) ←
  `Specifics.GooglePlay/GooglePlayInstaller`. The seams name no store: the next store's installer
  fills the same three fields, and wraps its request in the same `StoreReviewThrottle`

A build without that assembly never sets it, and every caller takes the null branch it already had
to write. `BeforeSceneLoad` is the latest hook still ahead of `RootScope` building its container.

**`SubsystemRegistration` resets the static first.** Enter Play Mode has domain reload disabled in
this project, so a field set in one Play session is still set in the next one - pointing at objects
the previous session destroyed. The Android and Google Play installers carry that reset (`SteamWorkshopInstaller`
assigns every field unconditionally, and `SteamRuntime` resets its own state there); a new one owes
it too.

## Rule 2: everything decidable without the native client goes to `Specifics.Shared`

`Services.Steam` had already established this: `SteamWorkshopPath`, `SteamInstallLocations`,
`SteamLibraryFolders` and `SteamWorkshopMerge` are pure, so they are tested and the rest is not.
`Storage/` repeats it - `SafContentStore` decides how a relative path becomes a document uri, which
names may be listed, when a folder is created and when a write commits, all against `ISafNative`,
so all of it runs in EditMode against `FakeSafNative` with no device anywhere.

## Rule 3: a gated assembly gets no test assembly

`Specifics.Steam`, `Specifics.Android` and `Specifics.GooglePlay` have none and cannot usefully have one: a test assembly
under the same `defineConstraints` would not compile in an ordinary Editor session and would never
run. That is worse than empty, because it looks like coverage. Push the decidable half down instead.

## Google Play

`Specifics.GooglePlay` asks for a Play rating after a cleared level (`GameStatisticsService.CloseRun`,
never from an editor run) and offers a flexible update on the main menu (`UpdateReadyView`). Its
libraries come from the Android library module `Assets/Plugins/Android/GooglePlay.androidlib`, which
`Services.Editor`'s `StorePluginGate` keeps out of every build of another channel.

- **Why there is no Java bridge.** Every `.java` under `Assets/Plugins/Android/` compiles into EVERY
  Android build, so one importing `com.google.android.play.*` breaks FREE and RuStore. The C# side
  calls the Play API through `AndroidJavaClass`/`AndroidJavaObject` and receives each
  `com.google.android.gms.tasks.Task` result through an `AndroidJavaProxy` over `OnCompleteListener`.
  The callback arrives on Android's UI thread; every caller switches back to the main thread.
- **Why not EDM4U or Google's `.unitypackage`s.** EDM4U rewrites Gradle templates and resolves at
  editor time; the project has no templates and no `.aar`, and wants neither.
- **Why not `AndroidProjectFilesModifier`.** `AndroidProjectFiles` exposes only custom modules, and
  the Unity manual states it cannot modify the default `unityLibrary` and `launcher` modules - which
  is where a dependency must land.
- **What is used instead: a gated Android library module.** Unity adds the `.androidlib` as a Gradle
  module `unityLibrary` depends on, so its `implementation` dependencies reach the app and its
  `consumerProguardFiles` reach R8 (the Play classes are reached only from JNI by string, the
  situation `proguard-user.txt` documents for the project's own Java). `StorePluginGate` excludes it
  through `SetIncludeInBuildDelegate`, the mechanism `SteamPluginGate` uses for the Steam binaries.

The rating throttle (`ReviewPromptPolicy`: a minimum number of clears, then a cooldown) keeps its
timestamp in device-local `PlayerPrefs` - a member on a settings or statistics model would be a
generation bump. Play may still show nothing (its own quota), which is not an error. Neither flow
appears for a sideloaded APK: test through internal app sharing.
