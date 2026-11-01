# AGENTS.md - `Assets/Code/Specifics`

Read root `AGENTS.md` first - it carries the project-wide rules. This file is folder-local:
everything a build has because of WHERE it ships or WHAT it runs on, one assembly per integration.
**`Specifics` depends on `Services`, never the other way round.**

## Folder index

| Assembly | Gate | Owns |
|---|---|---|
| `Specifics.Shared` | none | the pure, tested half: `Steam/` (Workshop path math and merge, classifier, tags, request validator, `Steam/Discord/DiscordUpdateThrottle`), `Storage/` (`ISafNative`, `SafContentStore`, `SafMimeTypes`), `Store/` (`ReviewPromptPolicy`, `StoreReviewThrottle`) |
| `Specifics.Steam` | `defineConstraints: ["BH_BUILD_STEAM"]` | Facepunch client, Workshop sources and publisher, `Cloud/` Steam Cloud store, `Achievements/` the achievement mirror, `Discord/` Rich Presence |
| `Specifics.Android` | `defineConstraints: ["UNITY_ANDROID"]` | SAF over JNI, the storage and launch-argument installers |
| `Specifics.GooglePlay` | `defineConstraints: ["UNITY_ANDROID", "BH_BUILD_GOOGLEPLAY"]` | Play In-App Review and In-App Updates over JNI, `GooglePlayInstaller`, `Achievements/` Play Games achievements (linked only with a project id in `games-ids.xml`) |
| `Specifics.RuStore` | `defineConstraints: ["UNITY_ANDROID", "BH_BUILD_RUSTORE"]` | RuStore review and updates over JNI, `RuStoreInstaller` |
| `Specifics.Shared.Tests` | EditMode | all of `Specifics.Shared` |

## Invariants and traps

- **Reaching down is a delegate, never a reference.** Each integration installs itself into a static
  field `Services.Shared` owns, on `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]` (the latest
  hook ahead of `RootScope`); a build without the assembly leaves it null and callers take the null
  branch.
- **`SubsystemRegistration` resets the static first** - domain reload is off in Enter Play Mode, so a
  stale field points at the previous session's destroyed objects. A new installer owes it too.
- **Gate on the define, not `includePlatforms`** - `UNITY_ANDROID` still compiles in the Editor
  under the Android target; `includePlatforms: ["Android"]` would hide the assembly until a build.
- **Everything decidable without the native client goes to `Specifics.Shared`**, and a gated
  assembly gets **no test assembly** (it would never compile in an ordinary session and would look
  like coverage).
- **Workshop identity is the `bhid` key-value tag**, never a published file id stored in a model.
  Limits are checked before Steam is asked (`WorkshopRequestValidator`); uploads are staged copies;
  a refused NEW item is deleted (`SteamUGC.DeleteFileAsync`).
- **`SteamContentDescriptors` goes through reflection** and `link.xml` keeps it from IL2CPP
  stripping - replace it once Facepunch has a public API.
- **`Specifics.Steam` can be compile-checked without a Steam build** - do it after any change
  (`STEAM_INTEGRATION.md` has the throwaway csproj recipe; never reference the SDK's `bin~`).
- **Discord is Steam specifics**: unauthenticated half only (never `Connect`), no in-game toggle (a
  bool would be a generation bump), the vendored SDK is trimmed and gated
  (`Docs/AgentRules/dependencies.md`).
- **The SAF store runs on thread-pool threads; the pickers run on the main thread**, and their
  callback arrives on Android's UI thread. No storage permission is declared anywhere.
- **Google Play code is JNI-only** - no `.java` may import `com.google.android.play.*` (it would compile
  into every Android build); the libraries come from the gated `Plugins/Android/GooglePlay.androidlib`.
  RuStore is the same, from `RuStore.androidlib`.
- **RuStore failures are ordinary and silent** (not installed, not signed in, quota, unpublished
  build), and **RuStore's `Task` is not Google's** - two listeners, no `onComplete`.
- **`BHStorage.java` mirrors `ISafNative` one for one** - a member added on either side needs the
  other; nothing throws across JNI.

## Docs

- `Docs/Architecture/SPECIFICS_LAYER.md` - why the layer exists, the assemblies, the three rules
  and every seam with its installer.
- `Docs/Architecture/CLOUD_SAVES.md` - Steam Cloud: what syncs, the three-way rule, levels, tombstones.
- `Docs/Architecture/STEAM_INTEGRATION.md` - the Workshop (two item kinds, identity, tags, limits,
  staging, descriptors), the compile check, Discord Rich Presence.
- `Docs/Architecture/ANDROID_STORAGE.md` - SAF: the capability model, consent screens, threading,
  the Java side.
- `Docs/Architecture/BUILD_SPECIFICATIONS.md` - the scripting symbols and the Steam plugin gate.
