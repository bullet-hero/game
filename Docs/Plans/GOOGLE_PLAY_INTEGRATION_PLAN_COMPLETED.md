# Google Play integration - in-app review and in-app updates

Date: 2026-10-13. Unity 6000.6.0f1. API surface checked by reflection on that Editor, library
versions checked against Google Maven the same day.

## Goal

A `BH_BUILD_GOOGLEPLAY` build asks for a Play rating after a cleared level and offers a flexible
update when Play has a newer build; every other build (FREE, RuStore, PC, iOS) carries no Play
library, no Play class and no new code path.

## Context

- The channel exists only as symbols and `Spec_ANDROID_GOOGLEPLAY`
  (`Docs/Architecture/BUILD_SPECIFICATIONS.md`). No Google SDK is in the project.
- Integrations live in `Assets/Code/Specifics/` and reach down only through static delegates owned
  by `Services.Shared`. `Docs/Architecture/SPECIFICS_LAYER.md` - its three rules apply verbatim.
- **Why there is no Java bridge.** Every `.java` under `Assets/Plugins/Android/` compiles into EVERY
  Android build, so one importing `com.google.android.play.*` breaks FREE and RuStore. The C# side
  calls the Play API through `AndroidJavaClass`/`AndroidJavaObject` and receives each
  `com.google.android.gms.tasks.Task` result through an `AndroidJavaProxy` over `OnCompleteListener`.
- **Why not EDM4U or Google's `.unitypackage`s.** EDM4U rewrites Gradle templates and resolves at
  editor time; the project has no templates and no `.aar`, and wants neither.
- **Why not `AndroidProjectFilesModifier`.** Checked: `AndroidProjectFiles` exposes only custom
  modules (`SetBuildGradleFile`, `AdditionalLibrariesBuildGradleFiles`), and the Unity manual
  ("Modify Gradle project files with the Android Project Configuration Manager") states it cannot
  modify the default `unityLibrary` and `launcher` modules - which is where a dependency must land.
- **What is used instead: a gated Android library module.** A folder
  `Assets/Plugins/Android/GooglePlay.androidlib/` is an ordinary Android library plugin: Unity adds
  it as a Gradle module that `unityLibrary` depends on, so the module's own `implementation`
  dependencies reach the app and its `consumerProguardFiles` reach R8. It is kept out of every other
  build by `SetIncludeInBuildDelegate`, the mechanism `Services.Editor`'s `SteamPluginGate` already
  uses for the Steam binaries, with the channel from
  `BuildSpecCatalog.ResolveChannel(EditorUserBuildSettings.activeBuildTarget)`.
- R8: the Play classes are reached only from JNI by string - the situation
  `Assets/Plugins/Android/proguard-user.txt` documents for `com.vertoker.bullethero`. The keeps live in
  the module's consumer rules and are gated with it; `proguard-user.txt` is not touched.
- Rule 11: nothing here touches the on-disk format. The review throttle's timestamp is device-local
  `PlayerPrefs` - a member on a settings or statistics model would be a generation bump.
- **This plan runs first; `RUSTORE_INTEGRATION_PLAN_COMPLETED.md` is the twin and runs after it.** Steps 2-4,
  6 and 7 here are channel-free and serve both stores: `StorePluginGate` is a per-channel table, the
  seams name no store, `ReviewPromptPolicy` and the throttle wrapper are shared. Nothing here may say
  "Google" outside `Specifics.GooglePlay`, the `.androidlib` and the gate's one row.
- **Who does what.** The author granted the `.asmdef` (Rule 5) for this plan: the executor creates
  it. The author adds the dependency himself (`.claude/rules/dependencies.md`): step 1, the
  `.androidlib` with its Maven coordinates, is the author's - the executor checks it is there and
  stops if it is not.

## Files

Created:
- By the author: `Assets/Plugins/Android/GooglePlay.androidlib/build.gradle`, `AndroidManifest.xml`,
  `proguard-rules.pro` (step 1).
- `Assets/Code/Services/Editor/Build/StorePluginGate.cs` (step 2).
- `Assets/Code/Services/Shared/Store/StoreReview.cs`, `StoreUpdates.cs` - the seams (step 3).
- `Assets/Code/Specifics/Shared/Store/ReviewPromptPolicy.cs`, `StoreReviewThrottle.cs` +
  `Assets/Code/Specifics/Shared/Tests/ReviewPromptPolicyTests.cs` (step 4).
- `Assets/Code/Specifics/GooglePlay/` - `Specifics.GooglePlay.asmdef` (permission granted),
  `PlayTaskListener.cs`, `PlayReview.cs`, `PlayAppUpdate.cs`, `GooglePlayInstaller.cs` (step 5).
- `Assets/Code/Architecture/Specifics/Specifics.GooglePlay.asset` - its AssemblyBuilder asset
  (step 5).
- `Assets/Code/Services/Menu/Views/UpdateReadyView.cs` (step 7).

Modified:
- `Assets/Code/Services/Game/Services/GameStatisticsService.cs` - `CloseRun` (step 6).
- `Assets/Code/Services/Menu/MenuScope.cs`, `Assets/UI Toolkit/UXML/Menu/StartMenuScreen.uxml` and
  its stylesheet (step 7; `.claude/rules/ui-toolkit.md` loads with them).
- the string table and every `DocsPublic/game/<lang>.yaml` (step 7).
- `Assets/Code/Specifics/CLAUDE.md`, `Docs/Architecture/SPECIFICS_LAYER.md`,
  `Docs/Architecture/BUILD_SPECIFICATIONS.md`, DocsPublic (step 9).

## Steps

1. **The module - the author's step.** The executor checks the three files exist with this content
   (versions may be newer) and STOPS if they do not; it does not create them. `GooglePlay.androidlib/`:
   - `AndroidManifest.xml`: `<manifest xmlns:android="http://schemas.android.com/apk/res/android"/>`.
     Nothing declared; the Play libraries merge their own entries.
   - `build.gradle`: `apply plugin: 'com.android.library'`;
     `android { namespace 'com.vertoker.bullethero.googleplay'; compileSdk 36; defaultConfig {
     minSdk 26; consumerProguardFiles 'proguard-rules.pro' } }`;
     `dependencies { implementation 'com.google.android.play:review:2.0.2';
     implementation 'com.google.android.play:app-update:2.1.0' }`. `compileSdk` and `minSdk` are
     what Unity generated for `unityLibrary` on 2026-10-13
     (`Library/Bee/Android/Prj/IL2CPP/Gradle/unityLibrary/build.gradle`); match that file if it moved.
     No repository is needed: `google()` is already in the generated `settings.gradle`.
   - `proguard-rules.pro`, opening with two lines on why (JNI by string, as `proguard-user.txt`
     explains): `-keep class com.google.android.play.core.review.** { *; }`,
     `-keep class com.google.android.play.core.appupdate.** { *; }`,
     `-keep class com.google.android.play.core.install.** { *; }`,
     `-keep class com.google.android.gms.tasks.** { *; }`.
   - Check: after import, the folder's `.meta` carries a `PluginImporter:` block. If it does not,
     STOP - step 2 has nothing to attach to.
2. **The gate.** `StorePluginGate`, `[InitializeOnLoad]`, shaped like `SteamPluginGate`, with a
   table `(string AndroidLibPath, GameDistributionChannel Channel)[]` holding one row now:
   `("Assets/Plugins/Android/GooglePlay.androidlib", GameDistributionChannel.GooglePlay)`. For each
   row: `AssetImporter.GetAtPath(path) as PluginImporter`, log a warning and skip when null, else
   `SetIncludeInBuildDelegate(_ => BuildSpecCatalog.ResolveChannel(EditorUserBuildSettings
   .activeBuildTarget) == channel)`. The header comment names `SteamPluginGate` as the precedent and
   says the registration is cleared by every recompile (hence `[InitializeOnLoad]`).
   Check (the author runs both builds): build `ANDROID_FREE`, grep
   `Library/Bee/Android/Prj/IL2CPP/Gradle/settings.gradle` for `GooglePlay.androidlib` - absent;
   build `ANDROID_GOOGLEPLAY`, same grep - present. **If FREE includes it, STOP**: the delegate is not
   consulted for an `.androidlib`, and choosing another gate is the author's decision.
3. **Seams**, `Services.Shared/Store/`, static classes with a header comment in the style of
   `LaunchArgsResolver`:
   - `StoreReview.Request` - `Func<int, UniTask>`; the argument is the profile's total clears, so
     the throttle can decide without reaching into `Services.Root`.
   - `StoreUpdates.Check` - `Func<UniTask<bool>>`, true when a downloaded update waits to be
     installed; `StoreUpdates.Complete` - `Action`, restarts into it.
4. **`ReviewPromptPolicy`** (pure, `Specifics.Shared/Store/`): `MinCompletedLevels = 3`,
   `Cooldown = TimeSpan.FromDays(60)`, `static bool ShouldAsk(int totalClears,
   DateTime? lastAskedUtc, DateTime nowUtc)` - true when `totalClears >= MinCompletedLevels` and
   (`lastAskedUtc` is null or `nowUtc - lastAskedUtc >= Cooldown`); a `lastAskedUtc` later than
   `nowUtc` is false.
   **`StoreReviewThrottle`** beside it - the ONE wrapper both store installers use (two copies of a
   throttle are two throttles): `const string StorageKey = "bh_store_review_last"`;
   `static Func<int, UniTask> Wrap(Func<UniTask> request, Func<string> load, Action<string> save,
   Func<DateTime> utcNow)` - parses `load()` as a round-trip `"O"` UTC string (unparsable or empty =
   null), asks `ShouldAsk`, and when true calls `save(now.ToString("O"))` FIRST, then awaits
   `request()`. An exception from `request` is caught and logged; the timestamp stays written.
   Tests with the three attributes (`.claude/rules/tests.md`), all against fakes: below threshold,
   first ask at threshold, inside cooldown, exactly at cooldown, clock moved backwards, garbage in
   storage counts as never asked, a throwing request still records the ask.
5. **Native half** (`Specifics.GooglePlay`, namespace `BH.Specifics.GooglePlay`):
   - The assembly (author's permission given for it): `Specifics.GooglePlay.asmdef` with the
     `references` of `Specifics.Android.asmdef` verbatim (they already include `Specifics.Shared`),
     `rootNamespace: "BH"`, `autoReferenced: true`, `defineConstraints: ["UNITY_ANDROID",
     "BH_BUILD_GOOGLEPLAY"]`, everything else as `Specifics.Android`. Its AssemblyBuilder asset
     `Assets/Code/Architecture/Specifics/Specifics.GooglePlay.asset` mirrors `Specifics.Android.asset`
     (same `_publicParents`, `_definitions` pointing at the new asmdef). Follow the `add-test-assembly`
     skill for HOW an asmdef and its builder asset are added behind a live Editor (it is written for
     test assemblies; skip its test-only parts - `Metadata.cs`, `AsyncDisciplineTests.TestRoots`).
     A gated assembly gets no test assembly (`SPECIFICS_LAYER.md`, Rule 3).
   - `PlayTaskListener : AndroidJavaProxy` over `com.google.android.gms.tasks.OnCompleteListener`;
     `void onComplete(AndroidJavaObject task)` completes a `UniTaskCompletionSource<AndroidJavaObject>`
     with `task.Call<AndroidJavaObject>("getResult")` when `task.Call<bool>("isSuccessful")`, else
     with null and a `BHLogger.LogWarning` carrying `getException().toString()`. A static
     `UniTask<AndroidJavaObject> Await(AndroidJavaObject task)` attaches it via
     `addOnCompleteListener` and returns the source's task. Every caller
     `await UniTask.SwitchToMainThread()` after it - the callback arrives on Android's UI thread.
   - Activity: `UnityPlayer.currentActivity`, read as `AndroidLaunchArgsInstaller` reads it.
   - `PlayReview.RequestAsync()`: `com.google.android.play.core.review.ReviewManagerFactory.create
     (activity)` -> `requestReviewFlow()` -> await -> `launchReviewFlow(activity, info)` -> await.
     Wrapped in try/catch with a warning: nothing escapes, and Play showing nothing (quota) is not
     an error.
   - `PlayAppUpdate.CheckAsync()`: `com.google.android.play.core.appupdate.AppUpdateManagerFactory
     .create(activity)` -> `getAppUpdateInfo()` -> await. `installStatus() == InstallStatusDownloaded`
     (11) -> true. Else, `updateAvailability() == UpdateAvailable` (2) and
     `isUpdateTypeAllowed(AppUpdateTypeFlexible)` (0) -> `startUpdateFlow(info, activity,
     AppUpdateOptions.defaultOptions(0))`, await, return false. Else false. The three constants are
     named in the file with their Java names beside them. `Complete()`: `completeUpdate()` on the same
     manager. The download runs in the background; the next menu entry finds it DOWNLOADED, so no
     install-state listener is needed.
   - `GooglePlayInstaller`: `SubsystemRegistration` sets `StoreReview.Request`, `StoreUpdates.Check`,
     `StoreUpdates.Complete` to null; `BeforeSceneLoad` installs them. Review:
     `StoreReviewThrottle.Wrap(PlayReview.RequestAsync, () => PlayerPrefs.GetString(StorageKey),
     v => { PlayerPrefs.SetString(StorageKey, v); PlayerPrefs.Save(); }, () => DateTime.UtcNow)`.
   - Compile check without a device: switch to the GOOGLEPLAY profile, `refresh_unity`, wait for the
     domain reload, read `Library/Bee/tundra.log.json` for `error CS` in `Specifics.GooglePlay`.
6. **Review trigger.** `GameStatisticsService.CloseRun`, after `SubmitRun`:
   `if (outcome.IsCleared() && MayRecord()) StoreReview.Request?.Invoke(_statistics.Global.Totals
   .TotalClears).Forget();` - `TotalClears` already counts this run (`StatisticsMath`). One comment
   line: the run is closed and its result shown, and `MayRecord()` excludes a run from the editor.
7. **Update prompt.** `UpdateReadyView`, unmanaged, registered in `MenuScope` beside
   `DeviceToastView` on a new `update-ready` element in `StartMenuScreen.uxml` (a label and a button,
   hidden until a `--visible` class is added). In `InitializeImpl`, when `StoreUpdates.Check` is not
   null, await it and add the class on true; the button calls `StoreUpdates.Complete`. Keys, through
   the `localization-sync` skill after reading `Assets/Addressables/CLAUDE.md`:
   `menu_update-ready_text` ("An update is ready") and `menu_update-ready_install-btn` ("Restart"),
   in every language that has a `DocsPublic/game/<lang>.yaml`. No dashes (Rule 3). It writes no
   file, so the busy gate is not involved.
8. **Tests.** Pinpoint: `ReviewPromptPolicyTests`. Then Pinpoint assemblies: `Specifics.Shared.Tests`
   and `Services.Shared.Tests` (its localization style and glossary tests cover the new keys) -
   `Docs/TESTING.md`.
9. **Docs.**
   - `Specifics/CLAUDE.md`: the assembly in the folder index; one trap line - Google Play code is
     JNI-only, the libraries come from the gated `GooglePlay.androidlib`.
   - `SPECIFICS_LAYER.md`: the assembly in its table, the seams under Rule 1, and a "Google Play"
     section carrying the four "why" bullets of Context.
   - `BUILD_SPECIFICATIONS.md`: one line beside the Steam plugin gate naming `StorePluginGate`.
   - DocsPublic (its own `CLAUDE.md` first): one sentence that the Google Play build offers updates
     in the main menu and may ask for a rating, in every language.

## Verification

- Step 1: the three files and the `PluginImporter` block. Step 2: the two `settings.gradle` greps.
- Step 5: zero `error CS` under the GOOGLEPLAY profile; the step-2 `ANDROID_FREE` build compiled.
- Steps 4, 8: the counts `run_tests` returned.
- By hand (author), through **internal app sharing** - review and update UI do not appear for a
  sideloaded APK; that is Play, not a bug:
  - Update: install build N from its link, open build N+1's link once without installing, launch N,
    open the menu, wait a minute, leave and reopen the menu - the bar shows; "Restart" relaunches
    into N+1.
  - Review: clear `ReviewPromptPolicy.MinCompletedLevels` levels from the menu - the rating sheet
    appears after the last result; one more clear shows nothing. A run started from the editor
    never asks.

## Out of scope

Play Games Services (achievements, leaderboards, Saved Games), Play Integrity, Play Billing,
immediate (blocking) updates, Play Asset Delivery, Google Play Games on PC, the store-policy work of
`LICENSING_ENFORCEMENT_PLAN.md` Stage 3, and anything RuStore (`RUSTORE_INTEGRATION_PLAN_COMPLETED.md`).
