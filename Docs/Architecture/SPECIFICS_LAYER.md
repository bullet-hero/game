# The Specifics layer: platform and channel integrations

Split out of `Assets/Code/Specifics/CLAUDE.md`, which keeps the summary and links here.

Platform- and channel-specific integrations, one assembly each. **`Specifics` depends on `Services`,
never the other way round**, and the only channel back down is a delegate the lower layer owns. The
Steam half (Workshop, Discord) is `STEAM_INTEGRATION.md`; the Android storage half is
`ANDROID_STORAGE.md`.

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

`includePlatforms` is empty on all three runtime ones (the test assembly is `["Editor"]`).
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

A build without that assembly never sets it, and every caller takes the null branch it already had
to write. `BeforeSceneLoad` is the latest hook still ahead of `RootScope` building its container.

**`SubsystemRegistration` resets the static first.** Enter Play Mode has domain reload disabled in
this project, so a field set in one Play session is still set in the next one - pointing at objects
the previous session destroyed. Both Android installers carry that reset (`SteamWorkshopInstaller`
assigns every field unconditionally, and `SteamRuntime` resets its own state there); a new one owes
it too.

## Rule 2: everything decidable without the native client goes to `Specifics.Shared`

`Services.Steam` had already established this: `SteamWorkshopPath`, `SteamInstallLocations`,
`SteamLibraryFolders` and `SteamWorkshopMerge` are pure, so they are tested and the rest is not.
`Storage/` repeats it - `SafContentStore` decides how a relative path becomes a document uri, which
names may be listed, when a folder is created and when a write commits, all against `ISafNative`,
so all of it runs in EditMode against `FakeSafNative` with no device anywhere.

## Rule 3: a gated assembly gets no test assembly

`Specifics.Steam` and `Specifics.Android` have none and cannot usefully have one: a test assembly
under the same `defineConstraints` would not compile in an ordinary Editor session and would never
run. That is worse than empty, because it looks like coverage. Push the decidable half down instead.
