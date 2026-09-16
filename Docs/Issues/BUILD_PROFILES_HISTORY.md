# Build profiles

> **Status:** built and shipped; recorded 2026-09-08. Kept for what was measured in Unity's own API
> and rejected.

The design record for build profile generation and the Editor's build-spec resolution. What shipped
is described in the root `CLAUDE.md` under "Build specifications" and in
`Assets/Plugins/BulletHeroSDK/Docs/BUILD_CLIENT.md`; this file is why it has the shape it has,
including what was measured in Unity's own API and what was rejected.

## The problem it was built for

`BUILD_CLIENT.md` had said for a long time that the three symbols per build — `BH_BUILD_<PLATFORM>`,
`BH_BUILD_<CHANNEL>`, `BH_BUILD_<PLATFORM>_<CHANNEL>` — are "set by the Unity 6 Build Profile that
produces the binary". `BuildSpecCatalog.Symbols()` already read them back off
`BuildProfile.GetActiveBuildProfile().scriptingDefines`. `BuildSpecSceneProcessor` already reported
when they were missing.

**No build profile existed.** `Library/BuildProfiles/` held only Unity's implicit per-platform ones,
which are not in version control and carry no defines. The consumer was written; the producer was
not. So every build ever made compiled with none of the three symbols, and the only thing that
noticed was a warning nobody had to act on.

Three separate defects fell out of that.

**1. Burst was off in shipped builds.** `BH_USE_BURST` gates every `[BurstCompile]` in the project —
29 files. It was defined nowhere: `ProjectSettings.asset` carried `BH_USE_BURST_`, with a trailing
underscore, for Android, and nothing at all for Standalone. The underscore was a deliberate manual
switch — Burst-compiled code is what a debugger cannot step into, so the author works with it off —
but it was a switch on the PROJECT, and turning it back on for a release meant remembering to rename
it. Meanwhile `BurstAotSettings_*.json` said `EnableBurstCompilation: true`, which was true and
irrelevant: there were no `[BurstCompile]` attributes left to compile. Several files' comments,
`CLAUDE.md` included, asserted "a shipped build has Burst ON". It was a promise, and it was not kept.

**2. The Editor played with the wrong spec.** `RootScope._buildSpec` is a serialized reference, and
the way to point it at the right one was `Tools/Build/Assign Active Build Spec` — a command an author
had to remember, whose result was saved into `Game.unity`. The scene shipped `Spec_ANDROID_FREE`, so
every desktop session showed the Android/Independent link set and `BuildSpecService` logged a
mismatch warning on every Play. Worse, the answer travelled: assigning a spec to test one store's
links produced a scene diff for everyone else.

**3. Nothing could be enforced.** A missing symbol was a `Debug.LogWarning`. A store build compiled
as another store's branch is invisible until a reviewer or a player finds it.

## The central decision: the variant is not a third axis

Two profiles per pair were wanted from the start — one that debugs, one that ships. The obvious
implementation is a third axis alongside platform and channel, with a fourth symbol
(`BH_BUILD_DEBUG` / `BH_BUILD_RELEASE`) and an `IsDebug` on `BuildSpecifications`.

**Rejected.** Platform and channel are what a build *is*, and both reach the running game as data
because screens genuinely branch on them. A variant is how a build was *compiled*, and Unity already
answers that: `DEVELOPMENT_BUILD` at compile time, `Debug.isDebugBuild` at runtime. A fourth symbol
would have been a second source of truth for a question that already had one.

So `BuildProfileVariant` lives in `Services.Editor` alone, nothing at runtime can see it, and the
variant moves exactly two things:

| | Release | Debug |
|---|---|---|
| `BH_USE_BURST` | defined | not defined |
| Development Build | off | on |

`BH_USE_BURST` deliberately stays **out** of Player Settings. That is what keeps the Editor, Play
mode and every test suite Burst-off — the configuration the game is actually developed in — while
making "a shipped build has Burst ON" a fact about the build profile rather than about anyone's
memory.

## What was measured in Unity's API

Four things about `UnityEditor.Build.Profile.BuildProfile` are not in the Unity 6.5 documentation and
were established against the live Editor. All four shape the generator.

**The output path is not settable.** `CreateBuildProfile(GUID, string, UnityAction<BuildProfile>)`
routes through `BuildProfileModuleUtil.EnsureCustomBuildProfileFolderExists()` and
`GetProfilePathWithProvidedName`, and the folder is the const
`BuildProfileModuleUtil.k_AssetFolderPath` = `Assets/Settings/Build Profiles`. The asset **already
exists on disk when the call returns** — `AssetDatabase.CreateAsset` runs inside it.

Moving the assets afterwards was considered and rejected twice over: `GetAllBuildProfiles()` scans
all of `Assets`, so a move would *work*, but Unity keys a profile's remembered build output path on
its ASSET PATH, and Unity's own "Create Build Profile" button keeps writing into the default folder —
so moving means losing the output path and splitting the set across two places. The project
convention of `Assets/Settings/Build/` loses to Unity's on this one.

**`onProfileReady` is not an asset-ready callback.** It fires when a platform's *required packages*
finish installing. On this machine only `Linux Server` has any (`com.unity.dedicated-server`), and
that module is not one the generator targets, so it is passed `null`. It would be the wrong tool
anyway: an install causes a domain reload, and a closure does not survive one.

**`m_HasScriptingDefines` is not set by the public setter.** This is the trap worth remembering.
`profile.scriptingDefines = [...]` writes the array, calls `SetDirty`, and requests a script
compilation — and never touches the flag. The only thing that reconciles the two runs in `OnEnable`,
which on a freshly created profile has already run before the array is assigned. Verified directly:
after setting six defines the flag read `False`, and the saved YAML would have carried
`m_HasScriptingDefines: 0` with six defines beneath it. A profile in that state has its whole define
list ignored — meaning a store build with no `BH_BUILD_*` at all, the exact failure the symbols
exist to prevent, arrived at through a setter that looks like it worked. The generator sets the flag
explicitly through `SerializedObject`, and `BuildProfileAuditTests` has a test for that one fact
alone.

**Development Build has no public API.** `BuildProfile.platformBuildProfile` is internal and so is
its type `BuildProfilePlatformSettingsBase`, so the property cannot even be named from our code. The
route is `SerializedObject`, dotted straight through the `[SerializeReference]`:
`FindProperty("m_PlatformBuildProfile.m_Development")`. This is the same technique
`BuildSpecSceneProcessor.Assign` already used for `_buildSpec`, so it is in-house convention rather
than a new trick.

`AddComponent`/`GetComponent`/`CreateComponent` on `BuildProfile` are **not** the route — they are
the per-profile Graphics and Quality settings overrides, unrelated to build settings.

A named profile's `m_Development` is its **own**: it carries a plain `WindowsPlatformSettings` (or
`AndroidPlatformBuildSettings`, `iOSPlatformSettings`, `LinuxPlatformSettings`) instance.
`SharedPlatformSettings`, which fans one Development toggle across every classic platform, is a
sibling subclass of the same base and is never used by a custom profile.

## Platforms are addressed by GUID, never by name

`InstalledPlatformInfo` exposes `displayName` and `platformGuid`. Matching on the name is tempting
and wrong: Android's display name is **`Android™`**, with a U+2122 in it. The GUIDs observed live:

| `GamePlatform` | platform GUID | build target |
|---|---|---|
| Windows | `4e3c793746204150860bf175a9a41a05` | 19 `StandaloneWindows64` |
| Linux | `cb423bfea44b4d658edb8bc5d91a3024` | 24 `StandaloneLinux64` |
| Android | `b9b35072a6f44c2e863f17467ea3dc13` | 13 `Android` |
| IOS | `ad48d16a66894befa4d8181998c3cb09` | 9 `iOS` |
| MacOS | **not observed — module not installed** | — |

`Linux Server` (`91d938b35f6f4798811e41f2acf9377f`, subtarget Server) exists as a fifth module and is
deliberately not used.

The macOS row is **absent rather than guessed**. `CreateBuildProfile` throws `ArgumentException` for
an uninstalled platform, so the generator pre-filters and reports; the three macOS pairs simply have
no profiles on a machine without the module, which is an ordinary state rather than a fault. The
audit prints the installed module list precisely so the id can be read off it and added when the
module is installed.

The table is not trusted on its own: after Unity creates a profile, the generator reads back
`m_BuildTarget` and compares it against a second table. A wrong id would otherwise produce a profile
that builds the wrong platform while looking correct in every listing.

## The generator reuses, and that is what makes it re-runnable

`CreateBuildProfile` goes through `AssetDatabase.GenerateUniqueAssetPath`, so a second run over an
existing name produces `WIN_STEAM_Release 1.asset` beside the first. Deleting to make room — the
shape `AudioResourceGeneratorScriptable.ClearFolder` takes — was rejected: a profile holds settings
an author sets by hand (compression, architecture, an Android keystore), and a generator that owns
three fields must not destroy the other thirty.

So it loads the asset at the expected path first and only creates when there is none, then writes
the defines, the flag and the Development bit. Running it twice was verified to leave exactly 18
assets.

It also deliberately does **not** wrap the loop in `StartAssetEditing`/`StopAssetEditing`: inside a
batched block `GenerateUniqueAssetPath` can read a stale database, which is how duplicates appear.
Eighteen assets is cheap enough that correctness wins.

## Which pairs exist is read from the specs

The settings asset has no list of pairs. The twelve `BuildSpec` assets already answer that question —
`BUILD_CLIENT.md` names the pairs, there is one spec per pair, and `BuildSpecSceneProcessor` fails a
build when a pair has none. A list on the generator would be a second answer, and its failure mode is
silent: a pair with a spec and no profile builds with no symbols at all.

## The Editor resolves the spec instead of storing it

`Tools/Build/Assign Active Build Spec` is deleted. In its place, `Services.Shared`'s
`BuildSpecResolver` holds a `#if UNITY_EDITOR` delegate that `Services.Editor`'s
`BuildSpecEditorResolver` installs via `[InitializeOnLoadMethod]`.

**A static delegate rather than a service**, because the assembly direction is fixed:
`Services.Editor` may reference `Services.Shared` and never the reverse, and `RootScope` needs the
spec *while it is still building the container*, before anything could be resolved out of it.

**It resolves from the build target, not from `BuildSpecifications`.** That type reports what the
Editor was *compiled* with, which lags a profile switch by one recompile; the active target and the
active profile's own define list are current the moment they change. `BuildSpecCatalog`'s header
already gave this reasoning for reading symbols rather than trusting compiled ones.

**The fallback is a PAIR, not an asset reference.** Windows/Independent goes through the same
`FindMatching` as everything else, so there is one way to name a spec and a renamed `Spec_WIN_FREE`
cannot leave a dangling reference.

**`RootScope` resolves once and uses twice.** This is the part that is easy to get wrong: the spec
reaches the game by two roads, `BuildSpecService` *and* the level source list, and only the first
goes through a service. Resolving inside the service alone would have left `BuildLevelSources`
reading whichever spec the scene happened to carry — a divergence nothing on screen could explain.
`BuildLevelSources` therefore takes the spec as a parameter and the field is read in exactly one
place.

**Nothing writes to the scene.** `Game.unity` still stores `Spec_ANDROID_FREE` and that is fine: the
Editor overrides it, `BuildSpecSceneProcessor` overwrites it on the temporary copy at build time, and
it remains the last-resort fallback when the resolver finds nothing. Changing it would be a scene
diff for no benefit.

A side effect worth naming: the `BuildSpecService` mismatch warning now resolves itself.
`BuildSpecifications` falls back to Unity's own platform defines and to `Independent`, which is
exactly what the resolver picks when no profile is active — so the two agree. One residual window
remains: between activating a profile and the recompile finishing, the catalog reads the profile
immediately while `BuildSpecifications` still reports the old symbols. One warning, harmless.

## Missing symbols now fail a build that is not development

`ReportMissingSymbols` warned unconditionally. It now throws `BuildFailedException` unless
`report.summary.options` carries `BuildOptions.Development`.

The asymmetry is the point. Building a development binary straight off a classic platform with no
profile active is an ordinary thing to do while working — it is how a quick local run is made, and
failing it would make the profiles mandatory for a case they were never for. Shipping one that way
is not ordinary, and the failure it causes is invisible until a storefront finds it. The way out of
the refusal is to pick a profile, which now exists.

## What shipped, and what did not

Eighteen profiles were generated: four platforms × their channels × two variants. Six (the three
macOS pairs) are skipped on this machine and named in the report.

`ProjectSettings.asset`'s Android define list lost its `BH_USE_BURST_`, and
`BurstAotSettings_StandaloneWindows.json` had `EnableDebugInAllBuilds` turned off — Burst AOT is a
per-PLATFORM setting with no per-profile override, so it cannot vary by variant; it is irrelevant to
Debug (no `[BurstCompile]` attributes exist there at all) and Release does not want debug data.
There are no `BurstAotSettings_*` files for Linux, macOS or iOS; Unity creates them with defaults on
first build.

**Not done, deliberately:** the macOS platform id, which cannot be read without the module; and the
end-to-end check that activating a profile changes what Play mode resolves, which needs a human
watching a domain reload and a link set change.
