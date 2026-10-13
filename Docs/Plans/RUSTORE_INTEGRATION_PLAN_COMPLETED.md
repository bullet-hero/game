# RuStore integration - in-app review and in-app updates

Date: 2026-10-13. Runs AFTER `GOOGLE_PLAY_INTEGRATION_PLAN_COMPLETED.md`. Step 0 verifies every RuStore API fact
the plan rests on, and a mismatch there stops the plan (`execute-plan`).

## Goal

A `BH_BUILD_RUSTORE` build asks for a RuStore rating after a cleared level and offers a flexible update
when RuStore has a newer build; every other build (FREE, Google Play, PC, iOS) carries no RuStore
library, no RuStore class and no new code path.

## Context

- **This is the second half of `GOOGLE_PLAY_INTEGRATION_PLAN_COMPLETED.md`, which runs first and builds the
  channel-free half**: `StorePluginGate` (a per-channel table of `.androidlib` folders), the seams
  `StoreReview.Request` (`Func<int, UniTask>`, the argument is the profile's total clears) and
  `StoreUpdates.Check` / `StoreUpdates.Complete`, `ReviewPromptPolicy` and `StoreReviewThrottle` in
  `Specifics.Shared/Store/`, the review trigger in `GameStatisticsService.CloseRun` and
  `UpdateReadyView` in the main menu. This plan adds a row, an assembly and docs - no seam, no
  trigger, no UI string.
- The channel exists only as symbols (`BH_BUILD_RUSTORE`, `BH_BUILD_ANDROID_RUSTORE`),
  `Spec_ANDROID_RUSTORE` and the two generated profiles (`Docs/Architecture/BUILD_SPECIFICATIONS.md`).
- Integrations live in `Assets/Code/Specifics/` and reach down only through static delegates owned by
  `Services.Shared` (`Docs/Architecture/SPECIFICS_LAYER.md`; its three rules apply verbatim).
- **No official Unity plugin, no EDM4U, no Java bridge** - the author's decision of 2026-10-13. The
  official route (`ru.rustore.core-*.tgz` + feature tarballs, resolved by External Dependency Manager)
  writes its dependencies into Gradle for EVERY Android build; a `.java` under `Assets/Plugins/Android/`
  importing `ru.rustore.*` would break FREE and Google Play the same way. Instead, exactly as the Google
  Play plan: a gated `RuStore.androidlib` module carries the dependencies and the R8 keeps, and the C#
  side calls the SDK through `AndroidJavaClass`/`AndroidJavaObject` and `AndroidJavaProxy`.
  `AndroidProjectFilesModifier` is NOT the mechanism - it cannot modify `unityLibrary`/`launcher`
  (the Google Play plan's Context says how that was checked).
- **The repository is the one part a module cannot carry.** RuStore publishes to its own Maven,
  `https://artifactory-external.vkpartner.ru/artifactory/maven`, not to Google or Maven Central. The
  `settings.gradle` Unity generates declares `repositoriesMode.set(RepositoriesMode.PREFER_SETTINGS)`,
  under which a module's own `repositories {}` block is IGNORED. So the repository goes into
  `settings.gradle` through Unity's Custom Gradle Settings Template, in every Android build. That is
  inert where nothing asks for a RuStore artifact - a repository says where to look, it pulls
  nothing - and every RuStore class still comes only from the gated module.
- RuStore's Android SDK is Kotlin. Its `Task` is NOT the Google `Task`
  (`com.google.android.gms.tasks`); it is RuStore's own type in the core artifact, so
  `PlayTaskListener` cannot be reused - only its shape.
- **Every RuStore call can fail for reasons that are not faults**: RuStore not installed, the user not
  signed in to RuStore, the review quota spent, the build not published in RuStore (every development
  build). Each is logged once at Info level and answered with the seam's "nothing" value. No UI ever
  says RuStore failed.
- A review flow handle is short-lived on RuStore's side (its docs give about five minutes), so it is
  requested immediately before it is launched, never cached.
- RuStore's SDK requires Android 8.0 - the project's `minSdk` is 26, which is exactly that.
- Rule 11: nothing here touches the on-disk format.
- **Who does what.** The author granted the `.asmdef` (Rule 5): the executor creates it. The author
  adds the dependency and the repository himself (`.claude/rules/dependencies.md`): steps 1 and 2
  are the author's - the executor checks they are there and stops if they are not.

## Files

Created:
- By the author: `Assets/Plugins/Android/RuStore.androidlib/build.gradle`, `AndroidManifest.xml`,
  `proguard-rules.pro` (step 1); `Assets/Plugins/Android/settingsTemplate.gradle` (step 2).
- `Assets/Code/Specifics/RuStore/` - `Specifics.RuStore.asmdef` (permission granted),
  `RuStoreTaskListener.cs`, `RuStoreAvailability.cs`, `RuStoreReview.cs`, `RuStoreAppUpdate.cs`,
  `RuStoreInstaller.cs` (step 4).
- `Assets/Code/Architecture/Specifics/Specifics.RuStore.asset` - its AssemblyBuilder asset (step 4).

Modified:
- `Assets/Code/Services/Editor/Build/StorePluginGate.cs` - the RuStore row (step 3).
- `ProjectSettings/ProjectSettings.asset` - by the author, the template toggle (step 2).
- `Assets/Code/Specifics/CLAUDE.md`, `Docs/Architecture/SPECIFICS_LAYER.md`,
  `Docs/Architecture/BUILD_SPECIFICATIONS.md`, DocsPublic (step 7).

## Steps

S. **The shared half must be there.** Check that these exist: `Services.Shared/Store/StoreReview.cs`,
   `StoreUpdates.cs`, `Specifics.Shared/Store/ReviewPromptPolicy.cs`, `StoreReviewThrottle.cs`,
   `Services.Editor/Build/StorePluginGate.cs`, `Services.Menu/Views/UpdateReadyView.cs`, and that
   `GOOGLE_PLAY_INTEGRATION_PLAN.md` is renamed `_COMPLETED`. Read the seams as they landed and use
   them unchanged. **If any is missing, STOP** - run the Google Play plan first; this plan does not
   build the shared half.

0. **Verify, do not assume.** Stop on any mismatch.
   - Versions, from RuStore's Android (not Unity) SDK pages,
     `https://www.rustore.ru/help/sdk/reviews-ratings/kotlin-java` and
     `https://www.rustore.ru/help/sdk/updates/kotlin-java`: the BOM `ru.rustore.sdk:bom` those pages
     recommend and its current version (the site rate-limits scripted fetches with HTTP 429; a browser
     is the reliable way to read it). Report them to the author for step 1.
   - The exact Java-visible names, from the artifacts themselves rather than from the docs: download
     the `.aar` of `ru.rustore.sdk:review`, `ru.rustore.sdk:appupdate` and `ru.rustore.sdk:core` at the
     versions the BOM pins into a fresh scratch directory, unzip `classes.jar`, and run `javap -public`
     (Unity ships one: `<Editor>/Data/PlaybackEngines/AndroidPlayer/OpenJDK/bin/javap`) on:
     - the review factory and manager (expected `ru.rustore.sdk.review.RuStoreReviewManagerFactory`,
       `RuStoreReviewManager.requestReviewFlow()` / `launchReviewFlow(ReviewInfo)`);
     - the update factory and manager (expected
       `ru.rustore.sdk.appupdate.manager.factory.RuStoreAppUpdateManagerFactory`,
       `getAppUpdateInfo()`, `startUpdateFlow(AppUpdateInfo, AppUpdateOptions)`, `completeUpdate(...)`),
       `AppUpdateOptions.Builder`, and the int constants of `AppUpdateType`, `UpdateAvailability`,
       `InstallStatus`;
     - whether `AppUpdateInfo` exposes an install status (needed for "already downloaded"). If it does
       not, STOP: `StoreUpdates.Check` cannot be answered without an in-session listener, which this
       plan does not design;
     - the core `Task` type and its listener interfaces (expected `ru.rustore.sdk.core.tasks.Task`,
       `addOnSuccessListener(OnSuccessListener)`, `addOnFailureListener(OnFailureListener)`), and what a
       Kotlin `object`/`companion` factory looks like from Java (`INSTANCE` field vs. a static method)
       - this decides `AndroidJavaClass.GetStatic` vs. `CallStatic` in step 4;
     - the "is RuStore installed" helper (expected `ru.rustore.sdk.core.util.RuStoreUtils
       .isRuStoreInstalled(Context)`);
     - the package roots, for the R8 keeps of step 1.
   - Whether a factory wants the `Activity` or only the `Context`, and whether `launchReviewFlow` /
     `startUpdateFlow` must be called on the UI thread. If the docs say UI thread, every such call goes
     through `activity.Call("runOnUiThread", new AndroidJavaRunnable(...))`.
   Record every verified name as a comment block at the top of `RuStoreReview.cs` and
   `RuStoreAppUpdate.cs` (one line each, no history).

1. **The module - the author's step**, after step 0 reported the version. The executor checks the files
   exist and STOPS if they do not. `RuStore.androidlib/`, shaped like `GooglePlay.androidlib`:
   - `AndroidManifest.xml`: the empty `<manifest .../>`.
   - `build.gradle`: `namespace 'com.vertoker.bullethero.rustore'`, `compileSdk` and `minSdk` as in
     `GooglePlay.androidlib`, `consumerProguardFiles 'proguard-rules.pro'`; `dependencies {
     implementation platform('ru.rustore.sdk:bom:<version>'); implementation 'ru.rustore.sdk:review';
     implementation 'ru.rustore.sdk:appupdate' }`. No `repositories {}` block - it would be ignored.
   - `proguard-rules.pro`, opening with the same two "why" lines as the Google Play one, keeping the
     package roots step 0 found (expected `ru.rustore.sdk.review.**`, `ru.rustore.sdk.appupdate.**`,
     `ru.rustore.sdk.core.**`, classes and interfaces).

2. **The repository - the author's step.** Player Settings > Publishing Settings > Build > Custom Gradle
   Settings Template on; Unity writes `Assets/Plugins/Android/settingsTemplate.gradle`. In it, inside
   `dependencyResolutionManagement { repositories { ... } }`, after `mavenCentral()`:
   `maven { url 'https://artifactory-external.vkpartner.ru/artifactory/maven' }`, with a comment line
   saying it is RuStore's and inert in builds that ask nothing of it. Nothing else in the template
   changes. The executor checks the file and the line exist and STOPS if they do not.

3. **The gate row.** `StorePluginGate`'s table gets
   `("Assets/Plugins/Android/RuStore.androidlib", GameDistributionChannel.RuStore)`. Nothing else in
   the gate changes. Check (the author runs the builds): `ANDROID_RUSTORE`, `ANDROID_GOOGLEPLAY`,
   `ANDROID_FREE` in turn, grepping `Library/Bee/Android/Prj/IL2CPP/Gradle/settings.gradle` after each -
   `RuStore.androidlib` only in the first, `GooglePlay.androidlib` only in the second, neither in the
   third; `vkpartner` in all three (step 2's template). After the `ANDROID_RUSTORE` build read the
   MERGED manifest (`launcher/build/intermediates/merged_manifests/`) for what the RuStore libraries add.
   A permission that is not `INTERNET` or `ACCESS_NETWORK_STATE` is reported to the author before going
   on; nothing here may add a storage permission (`Docs/Architecture/ANDROID_STORAGE.md`).

4. **Native half** (`Specifics.RuStore`, namespace `BH.Specifics.RuStore`), with the names step 0
   verified:
   - The assembly (permission given): `Specifics.RuStore.asmdef` exactly as `Specifics.GooglePlay.asmdef`
     but `defineConstraints: ["UNITY_ANDROID", "BH_BUILD_RUSTORE"]`; its AssemblyBuilder asset
     `Assets/Code/Architecture/Specifics/Specifics.RuStore.asset` mirrors `Specifics.GooglePlay.asset`.
     Added the way the Google Play plan's step 5 added that one.
   - `RuStoreTaskListener`: two `AndroidJavaProxy` classes, one per listener interface, completing ONE
     shared `UniTaskCompletionSource<AndroidJavaObject>` - success with the result, failure with null
     and the throwable's class name and message logged through `BHLogger`. A static
     `UniTask<AndroidJavaObject> Await(AndroidJavaObject task)` attaches both and returns the source's
     task. Callbacks arrive on a Java thread: `await UniTask.SwitchToMainThread()` before anything
     touches Unity.
   - `RuStoreAvailability.IsInstalled`: asks the core helper once per session, caches the answer, reset
     on `SubsystemRegistration`. False short-circuits both features below without a call into either
     SDK.
   - `RuStoreReview.RequestAsync()`: not installed -> return. Else factory -> `requestReviewFlow()` ->
     await -> null means stop -> `launchReviewFlow(info)` -> await. Nothing escapes; RuStore showing
     nothing (quota, not signed in) is an answer, not an error.
   - `RuStoreAppUpdate.CheckAsync()`: not installed -> false. Else factory -> `getAppUpdateInfo()` ->
     await; install status DOWNLOADED -> true; update available and flexible allowed ->
     `startUpdateFlow(info, options with AppUpdateType FLEXIBLE)`, do not await the download, return
     false (the bar appears on a later menu entry, as on Google Play). Anything else -> false.
     `Complete()` calls `completeUpdate` (with the FLEXIBLE options if step 0 found it takes them).
     One manager instance per session, created on first use, reset on `SubsystemRegistration`.
   - Activity: `UnityPlayer.currentActivity`, the way `SafNative` gets it.
   - `RuStoreInstaller`: `SubsystemRegistration` resets `StoreReview.Request`, `StoreUpdates.Check`,
     `StoreUpdates.Complete` and the two caches; `BeforeSceneLoad` installs them, the review one as
     `StoreReviewThrottle.Wrap(RuStoreReview.RequestAsync, ...)` with the same `PlayerPrefs` arguments
     `GooglePlayInstaller` passes - never a second throttle.
   - Compile check without a device: switch to the `ANDROID_RUSTORE_Debug` profile, `refresh_unity`,
     wait for the domain reload, read `Library/Bee/tundra.log.json` for `error CS`. Switch back to the
     profile that was active before.

5. **No trigger work.** The trigger and `UpdateReadyView` already call the seams; a RuStore build fills
   them. Check: `grep -rn -i rustore Assets/Code/Services` finds only `Build/` (the channel enum,
   `BuildSpecifications`, `BuildSpecCatalog`, `StorePluginGate`) and tests.

6. **Tests.** Nothing in `Specifics.RuStore` is testable (Rule 3 of `SPECIFICS_LAYER.md`), and the
   shared throttle is already covered. Run Pinpoint assemblies on `Specifics.Shared.Tests`
   (`Docs/TESTING.md`) to confirm nothing moved.

7. **Docs.**
   - `Assets/Code/Specifics/CLAUDE.md`: `Specifics.RuStore` in the folder index with its gate; one trap
     line: RuStore failures are ordinary and silent, RuStore's `Task` is not Google's.
   - `Docs/Architecture/SPECIFICS_LAYER.md`: the assembly in the table; under Rule 1 the seams name both
     installers; a "RuStore" section beside the Google Play one - no official plugin and no EDM4U, the
     `StorePluginGate` row, the repository in the settings template and why it cannot live in the
     module (`PREFER_SETTINGS`), the not-installed short circuit.
   - `Docs/Architecture/BUILD_SPECIFICATIONS.md`: the `StorePluginGate` line names both channels.
   - DocsPublic: the sentence the Google Play plan wrote about updates and rating now names RuStore
     too, in every language (`DocsPublic/CLAUDE.md`). The privacy policy: confirm its store paragraph
     covers an in-app rating sheet; if it does not, report rather than rewrite policy text.

## Verification

- Step S: the six files and the renamed plan.
- Step 0: every expected name confirmed or the plan stopped.
- Steps 1-2: the files and the line. Step 3: the three `settings.gradle` greps; the merged manifest
  report.
- Step 4: zero `error CS` under `ANDROID_RUSTORE_Debug`; the default profile still compiles.
- Step 5: the grep result. Step 6: the counts `run_tests` returned.
- By hand (author), on a device with RuStore installed and signed in:
  - **Review.** Install the RuStore Release build from RuStore (from a sideload the sheet may never
    appear; that is RuStore, not a bug). Clear `ReviewPromptPolicy.MinCompletedLevels` levels -> the
    RuStore rating sheet appears once; one more clear shows nothing.
  - **Update.** Publish version N to RuStore (a closed test track is enough), install it, publish N+1,
    launch N -> RuStore's update dialog appears; accept; after the download, the next return to the
    menu shows the update bar; "Restart" lands in N+1 (the version line in settings says it).
  - **Not installed.** Uninstall the RuStore app, launch the build -> no dialog, no bar, no error;
    logcat shows the Info line once.
  - **Other builds.** `ANDROID_GOOGLEPLAY` and `ANDROID_FREE`: no `ru/rustore` class in any
    `classes*.dex` (`apkanalyzer dex packages` or `dexdump`).

## Execution notes (2026-10-14)

Factual corrections absorbed from step 0; nothing built differs from the steps otherwise.

- **The repository is `https://nexus-external.rustore.ru/repository/maven-rustore-exposed`**, the
  one RuStore's 10.5.1 pages and the Pay 11.1.0 page give; the vkpartner artifactory named in Context
  and step 2 answers 404 at every path, the root included.
- **BOM `2026.08.01`**, which pins `review` and `appupdate` 10.5.1 (`core` 10.5.0). The review page
  still shows `2026.03.01`, which pins 10.2.0.
- Every expected name confirmed by `javap`. Factories and `RuStoreUtils` are Kotlin objects
  (`INSTANCE`), `create(Context)` suffices, `AppUpdateInfo` has `getInstallStatus()`,
  `completeUpdate(AppUpdateOptions)` takes options. Constants: `AppUpdateType.FLEXIBLE` 0,
  `UpdateAvailability.UPDATE_AVAILABLE` 2, `InstallStatus.DOWNLOADED` 1. No UI-thread requirement in
  the docs. An extra package root, `ru.vk.store.sdk.lib`, is kept in `proguard-rules.pro`.
- The verified names are recorded as named constants with their Java name in the `<summary>`, not as
  a comment block - a block of that length breaks `.claude/rules/code-comments.md`.
- Steps 1-2 were written by the executor on the author's word. The Player Settings toggle
  (`useCustomGradleSettingsTemplate`) is the author's: an `.asset` write behind a live Editor reverts.
- Step 3, the `ANDROID_RUSTORE` merged manifest: one permission beyond the two allowed,
  `RECEIVE_BOOT_COMPLETED`, from `ru.rustore.sdk:metrics`. Reported; the author keeps it (the reason
  is in `SPECIFICS_LAYER.md`, "RuStore").
- Verified: `ANDROID_RUSTORE` and `ANDROID_GOOGLEPLAY` release bundles (each `settings.gradle` holds
  only its own module plus the nexus line, `ru/rustore` only in the first, Play review/appupdate only
  in the second, each carries only its own installer); `Specifics.Shared.Tests` 96/96. Not verified
  here: the `ANDROID_FREE` build and the device checks, which the author runs later.

## Out of scope

RuStore Pay SDK (payments and subscriptions - the game takes no money, `Docs/LICENSING-STRATEGY.md`),
Push SDK, Install Referrer, Universal Push, Silent and Immediate update types, RuStore's remote config
and analytics, VK ID sign-in, VK Play (a different storefront and channel), and any change to which
channels exist.
