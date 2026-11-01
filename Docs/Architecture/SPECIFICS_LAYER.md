# The Specifics layer: platform and channel integrations

Split out of `Assets/Code/Specifics/AGENTS.md`, which keeps the summary and links here.

Platform- and channel-specific integrations, one assembly each. **`Specifics` depends on `Services`,
never the other way round**, and the only channel back down is a delegate the lower layer owns. The
Steam half (Workshop, Discord) is `STEAM_INTEGRATION.md`; the Android storage half is
`ANDROID_STORAGE.md`; the store halves are the "Google Play" and "RuStore" sections below.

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
      Specifics.Steam   Specifics.Android   Specifics.GooglePlay / .RuStore   ← native, untestable
```

## The assemblies

| asmdef | Gate | Holds |
|---|---|---|
| `Specifics.Shared` | none | `Steam/` (workshop path math, install locations, library folders, the disk/query merge, `WorkshopItemClassifier`, `WorkshopTags`, `WorkshopRequestValidator`, and `Steam/Discord/DiscordUpdateThrottle`) `Storage/` (`ISafNative`, `SafContentStore`, `SafMimeTypes`) and `Store/` (`ReviewPromptPolicy`, `StoreReviewThrottle` - shared by every store integration) |
| `Specifics.Steam` | `defineConstraints: ["BH_BUILD_STEAM"]`, `overrideReferences` on the three `Facepunch.Steamworks.*.dll` | `SteamRuntime`, `SteamWorkshopItems` (the query + disk scan both sources share), `SteamWorkshopLevelSource`, `SteamWorkshopCollectionSource`, `SteamWorkshopPublisherImpl`, `SteamContentDescriptors`, `SteamWorkshopInstaller`; `Cloud/` (`SteamCloudStore`, `SteamCloudInstaller`); `Achievements/` (`SteamAchievementPlatform`, `SteamAchievementsInstaller`); `Discord/` (`DiscordRuntime`, `DiscordPresenceInstaller`), referencing the vendored `Discord.Sdk` |
| `Specifics.Android` | `defineConstraints: ["UNITY_ANDROID"]` | `SafNative` (JNI), `SafPickCallback`, `SafCallbackHelper`, `AndroidNativeStorage`, `AndroidStorageInstaller`, `AndroidLaunchArgsInstaller` |
| `Specifics.GooglePlay` | `defineConstraints: ["UNITY_ANDROID", "BH_BUILD_GOOGLEPLAY"]` | `PlayTaskListener` (a Play `Task` as a `UniTask`), `PlayActivity`, `PlayReview`, `PlayAppUpdate`, `GooglePlayInstaller`; `Achievements/` (`PlayAchievementPlatform`, `PlayAchievementsInstaller`) - all JNI, no Java of its own |
| `Specifics.RuStore` | `defineConstraints: ["UNITY_ANDROID", "BH_BUILD_RUSTORE"]` | `RuStoreTaskListener` (a RuStore `Task` as a `UniTask`), `RuStoreAvailability`, `RuStoreReview`, `RuStoreAppUpdate`, `RuStoreInstaller` - all JNI, no Java of its own |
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
- `Services.Shared/Cloud/CloudStoreProvider.Store` ← `Specifics.Steam/Cloud/SteamCloudInstaller`
- `Services.Shared/Achievements/AchievementPlatformProvider.Platform` ←
  `Specifics.Steam/Achievements/SteamAchievementsInstaller` and
  `Specifics.GooglePlay/Achievements/PlayAchievementsInstaller`, at most one per build
  (`ACHIEVEMENTS.md`, "Platforms")
  (`CLOUD_SAVES.md`)
- `Services.Shared/Steam/Discord/DiscordPresence` (`Initializer`, `Sink`) ←
  `Specifics.Steam/Discord/DiscordPresenceInstaller`
- `Services.Shared/Storage/NativeStorageProvider` ← `Specifics.Android/AndroidStorageInstaller`
- `Services.Shared/Launch/LaunchArgsResolver.PlatformArgs` ←
  `Specifics.Android/AndroidLaunchArgsInstaller` (the intent's `bh` extra - a phone has no command
  line; `Docs/LAUNCH-ARGUMENTS.md`)
- `Services.Shared/Store/StoreReview.Request` and `StoreUpdates` (`Check`, `Complete`) ←
  `Specifics.GooglePlay/GooglePlayInstaller` and `Specifics.RuStore/RuStoreInstaller` - at most one
  of them is in a build. The seams name no store: each installer fills the same three fields and
  wraps its request in the same `StoreReviewThrottle`

A build without that assembly never sets it, and every caller takes the null branch it already had
to write. `BeforeSceneLoad` is the latest hook still ahead of `RootScope` building its container.

**`SubsystemRegistration` resets the static first.** Enter Play Mode has domain reload disabled in
this project, so a field set in one Play session is still set in the next one - pointing at objects
the previous session destroyed. The Android, Google Play and RuStore installers carry that reset (`SteamWorkshopInstaller`
assigns every field unconditionally, and `SteamRuntime` resets its own state there); a new one owes
it too.

## Rule 2: everything decidable without the native client goes to `Specifics.Shared`

`Services.Steam` had already established this: `SteamWorkshopPath`, `SteamInstallLocations`,
`SteamLibraryFolders` and `SteamWorkshopMerge` are pure, so they are tested and the rest is not.
`Storage/` repeats it - `SafContentStore` decides how a relative path becomes a document uri, which
names may be listed, when a folder is created and when a write commits, all against `ISafNative`,
so all of it runs in EditMode against `FakeSafNative` with no device anywhere.

## Rule 3: a gated assembly gets no test assembly

`Specifics.Steam`, `Specifics.Android`, `Specifics.GooglePlay` and `Specifics.RuStore` have none and cannot usefully have one: a test assembly
under the same `defineConstraints` would not compile in an ordinary Editor session and would never
run. That is worse than empty, because it looks like coverage. Push the decidable half down instead.

## Google Play

`Specifics.GooglePlay` asks for a Play rating after a cleared level (`GameStatisticsService.CloseRun`,
never from an editor run) and offers a flexible update on the main menu (`UpdateReadyView`). Its
libraries come from the Android library module `Assets/Plugins/Android/GooglePlay.androidlib`, which
`Services.Editor`'s `StorePluginGate` keeps out of every build of another channel. Play Games Services (achievements) joins
the same module only once its `res/values/games-ids.xml` carries the project id (`ACHIEVEMENTS.md`, "Platforms").

- **Why there is no Java bridge.** Every `.java` under `Assets/Plugins/Android/` compiles into EVERY
  Android build, so one importing `com.google.android.play.*` breaks FREE and RuStore. The C# side
  calls the Play API through `AndroidJavaClass`/`AndroidJavaObject` and receives each
  `com.google.android.gms.tasks.Task` result through an `AndroidJavaProxy` over `OnCompleteListener`.
  The callback arrives on Android's UI thread; every caller switches back to the main thread.
- **Why not EDM4U or Google's `.unitypackage`s.** EDM4U rewrites Gradle templates and resolves at
  editor time; the project has no `.aar` and only the one Gradle template RuStore needs (below).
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

## RuStore

`Specifics.RuStore` is the same two features for the RuStore channel, behind the same seams and the
same triggers: a rating after a cleared level, a flexible update on the main menu. Its libraries come
from `Assets/Plugins/Android/RuStore.androidlib` (the `ru.rustore.sdk` BOM, `review`, `appupdate`),
the second row of `StorePluginGate`.

- **Why not RuStore's Unity plugin.** The official route is `ru.rustore.core-*.tgz` plus feature
  tarballs resolved by EDM4U, which writes the dependencies into Gradle for EVERY Android build. The
  Android SDK itself is used, through JNI exactly as Google Play is.
- **Why the repository is in `settingsTemplate.gradle`.** RuStore publishes to its own Maven
  (`nexus-external.rustore.ru/repository/maven-rustore-exposed`), and the `settings.gradle` Unity
  generates declares `RepositoriesMode.PREFER_SETTINGS`, under which a module's own `repositories {}`
  is ignored. So the repository is declared in every Android build. That is inert: a repository says
  where to look and pulls nothing; every RuStore class still comes only from the gated module.
- **RuStore's `Task` is not Google's.** It is `ru.rustore.sdk.core.tasks.Task`, with separate
  `OnSuccessListener` and `OnFailureListener` and no `onComplete`, so `RuStoreTaskListener` is two
  proxies over one completion source. The factories and `RuStoreUtils` are Kotlin `object`s, reached
  through their static `INSTANCE`.
- **Not installed is checked first.** `RuStoreAvailability` asks `RuStoreUtils.isRuStoreInstalled`
  once per session; false short-circuits both features without a call into either SDK.
- **Every failure is ordinary.** RuStore missing, the user not signed in, the review quota spent, the
  build not published in RuStore (every development build): logged at Info level, answered with the
  seam's "nothing" value, never shown. A `ReviewInfo` lives about five minutes, so it is requested
  right before the launch and never cached.
- **`RECEIVE_BOOT_COMPLETED` is RuStore's, and stays.** The transitive `ru.rustore.sdk:metrics` (the
  SDK's own telemetry to `stats-dg.rustore.ru`) schedules a periodic `JobScheduler` job with
  `setPersisted(true)`, which Android refuses without that permission. review and appupdate call
  `metrics` directly, so the module cannot be excluded, and removing only the permission risks an
  unhandled `IllegalArgumentException` from `schedule()`. A normal permission: no prompt, the store
  page lists it. No other permission is added beyond `INTERNET` and `ACCESS_NETWORK_STATE`.
