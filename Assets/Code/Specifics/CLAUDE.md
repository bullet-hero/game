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
| `Specifics.Shared` | none | `Steam/` (workshop path math, install locations, library folders, the disk/query merge, `WorkshopItemClassifier`, `WorkshopTags`, `WorkshopRequestValidator`, and `Steam/Discord/DiscordUpdateThrottle`) and `Storage/` (`ISafNative`, `SafContentStore`, `SafMimeTypes`) |
| `Specifics.Steam` | `defineConstraints: ["BH_BUILD_STEAM"]`, `overrideReferences` on the three `Facepunch.Steamworks.*.dll` | `SteamRuntime`, `SteamWorkshopItems` (the query + disk scan both sources share), `SteamWorkshopLevelSource`, `SteamWorkshopCollectionSource`, `SteamWorkshopPublisherImpl`, `SteamContentDescriptors`, `SteamWorkshopInstaller`; `Discord/` (`DiscordRuntime`, `DiscordPresenceInstaller`), referencing the vendored `Discord.Sdk` |
| `Specifics.Android` | `defineConstraints: ["UNITY_ANDROID"]` | `SafNative` (JNI), `SafPickCallback`, `SafCallbackHelper`, `AndroidNativeStorage`, `AndroidStorageInstaller`, `AndroidLaunchArgsInstaller` |
| `Specifics.Shared.Tests` | `UNITY_INCLUDE_TESTS`, EditMode | everything above that is testable, which is all of `Specifics.Shared` |

`includePlatforms` is empty on all three runtime ones (the test assembly is `["Editor"]`). **`Specifics.Android` is gated on `UNITY_ANDROID` rather
than `includePlatforms: ["Android"]` deliberately**: the define is set in the Editor too whenever the
Android build target is active, so the assembly compiles and can be read there, while
`includePlatforms` would exclude the Editor outright and make it invisible until a build.

## Three rules

### 1. Reaching down is a delegate, never a reference

`Specifics` sits above `Services`, so nothing in `Services` may name a type here. Every integration
therefore installs itself into a static field the lower layer owns, on
`[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]`:

- `Services.Shared/Steam/SteamWorkshopSourceProvider` (`Provider`, `CollectionProvider`, `Initializer`) and
  `SteamWorkshopPublisher` (`Publisher`, `OpenItemPage`) ← `Specifics.Steam/SteamWorkshopInstaller`
- `Services.Shared/Steam/Discord/DiscordPresence` (`Initializer`, `Sink`) ← `Specifics.Steam/Discord/DiscordPresenceInstaller`
- `Services.Shared/Storage/NativeStorageProvider` ← `Specifics.Android/AndroidStorageInstaller`
- `Services.Shared/Launch/LaunchArgsResolver.PlatformArgs` ← `Specifics.Android/AndroidLaunchArgsInstaller`
  (the intent's `bh` extra - a phone has no command line; `Docs/LAUNCH-ARGUMENTS.md`)

A build without that assembly never sets it, and every caller takes the null branch it already had
to write. `BeforeSceneLoad` is the latest hook still ahead of `RootScope` building its container.

**`SubsystemRegistration` resets the static first.** Enter Play Mode has domain reload disabled in
this project, so a field set in one Play session is still set in the next one - pointing at objects
the previous session destroyed. Both Android installers carry that reset (`SteamWorkshopInstaller`
assigns every field unconditionally, and `SteamRuntime` resets its own state there); a new one owes it too.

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

## The Workshop carries two kinds of item, and publishes both

A Workshop item is ONE folder and is either a level or a resource collection, told apart by its
marker file alone (`WorkshopItemClassifier`: `metadata.*` is a level and wins, `collection.*` is a
collection). `SteamWorkshopItems` runs the query and the disk scan once and both sources keep their
own kind, so neither lists the other's folders. The plan that built it is
`Docs/Plans/WORKSHOP_COLLECTIONS_PLAN_COMPLETED.md`.

- **Identity is ours.** `SteamWorkshopPublisherImpl` finds the item to update by the `bhid` key-value
  tag (LevelId / CollectionId) among the items THIS user published (`AddRequiredKeyValueTag` +
  `WithKeyValueTags(true)` - Facepunch has no `WithKeyValueTag(key)` filter). No published file id is
  ever stored in a model: it would travel with every copy of the level.
- **Tags describe, key-values identify** - `WorkshopTags` is the vocabulary (`level`/`collection` plus
  the families inside a collection) and the `bhid`/`mg`/`kind` key-values. The tags are declared on
  the Steamworks partner site too; the two lists are edited together.
- **Steam's limits are checked before Steam is asked** (`WorkshopRequestValidator`: title 128,
  description 8000, preview 1 MB png/jpg, tag 255, non-empty content), so a refusal has a reason.
- **What is uploaded is staged by the host** (`Services.GameEditor`'s `WorkshopPublishService`, a clean
  copy under `temporaryCachePath/workshop-staging/<bhid>`), never the live folder.
- **A refused NEW item is deleted** (`SteamUGC.DeleteFileAsync`): CreateItem succeeding and the update
  failing leaves an empty item with no `bhid` that no later publish can find. A failure carries a
  `WorkshopFailure` reason (mapped from Steam's `Result` in `FailureOf`) plus the client's own data in
  `Error`, which the editor explains and the author can quote.
- **Content descriptors go up by reflection, in a second update** (`SteamContentDescriptors`): Facepunch's
  `Ugc.Editor` has no descriptor API, only the internal `ISteamUGC` does. It fails soft (a warning on a
  published item), and `link.xml` beside it keeps the members IL2CPP stripping would remove. Replace it
  if Facepunch grows a public API.

**`Specifics.Steam` CAN be compile-checked without a Steam build**, and should be after any change:
a throwaway `netstandard2.1` csproj with `DefineConstants=BH_BUILD_STEAM`, `Compile` over
`Assets/Code/Specifics/Steam/*.cs`, and references to every `Library/ScriptAssemblies/*.dll` (minus
tests and editor assemblies), `Editor/Data/Managed/UnityEngine/*.dll`, the Win64 Facepunch dll and the
SDK's NuGet dlls - but NOT the SDK's own `bin~` output, which is a second copy of every SDK type.
Built with the Editor's bundled `dotnet`, it reports real `CS` errors in about a second.

## `Steam/Discord/` - Rich Presence

Discord is **Steam specifics, not a channel**: unauthenticated Rich Presence talks over RPC to a
Discord client on the same PC, and on the desktop channels only the Steam builds carry store
integrations. So it lives inside `Specifics.Steam` and needs no asmdef of its own. The plan that
built it is `Docs/Plans/DISCORD_PRESENCE_PLAN_COMPLETED.md`.

- **The split.** `Services.Shared/Steam/Discord/` owns the seam (`DiscordPresence`) and decides
  everything a friend may see (`DiscordPresenceComposer`, tested); `Services.Root`'s
  `DiscordPresenceService` gathers the inputs on every screen change and language change;
  `Specifics.Shared`'s `DiscordUpdateThrottle` keeps updates inside Discord's 5-per-20-seconds limit;
  `DiscordRuntime` owns the `Discord.Sdk.Client` and copies finished text into an `Activity`.
- **Only the unauthenticated half of the Social SDK is used**: `SetApplicationId` +
  `UpdateRichPresence`, never `Connect`. No OAuth, no account linking. The SDK pumps its own
  callbacks (it inserts `Discord_RunCallbacks` into the player loop).
- **There is no in-game toggle, deliberately.** User settings are an SDK model, so a bool is a
  generation bump; Discord's own `Activity Privacy` is the off switch. Privacy is in WHAT is shown
  instead: a level is named only when it is a Workshop or built-in level, the editor never names
  its level, an editor play test reads as editing.
- **The application id is `BuildSpec.DiscordAppId`**, authored on the three `*_STEAM` specs and
  zero everywhere else, beside `SteamAppId` and for the same reasons.
- **The vendored SDK is trimmed and gated** - see `.claude/rules/dependencies.md`. A version drop
  re-applies both patches, or every non-Steam build ships a Discord binary.

## `Storage/` - the Android folder picker

**Full reference: `Docs/Architecture/ANDROID_STORAGE.md`** - the capability model, the two consent
screens and why `MANAGE_EXTERNAL_STORAGE` is refused. Plus each file's own header. In one paragraph:
Android 10+ returns a `content://` tree uri from a folder picker, not a path, so `System.IO` cannot
open it. `SafContentStore` is the **third** `IContentStore` implementation after the SDK's directory
and memory ones, which is what makes the whole level-archive pipeline work on a phone without a line
of Android in it. Bytes cross JNI once per FILE through a staged temporary file - that is also what
hands `LevelArchiveReader` the seekable stream it requires and a content provider cannot give.

**The store's methods run on a thread-pool thread.** `LevelArchiveService` drives its pipeline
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
