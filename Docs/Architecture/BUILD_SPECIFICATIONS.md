# Build specifications

Split out of the project's root `AGENTS.md`, which keeps the summary and links here.

`Assets/Plugins/BH.SDK/Docs/BUILD_CLIENT.md` is the specification: five platforms, six
distribution channels, and **three scripting symbols per build** - `BH_BUILD_<PLATFORM>`,
`BH_BUILD_<CHANNEL>`, `BH_BUILD_<PLATFORM>_<CHANNEL>`, set by the Unity 6 Build Profile that produces
the binary. There is no all-in-one build, so nothing here may assume one.

- **`Services.Shared`'s `Build/` owns the runtime half**: `GamePlatform`/`GameDistributionChannel`
  (the two axes), `BuildSpecifications` (the ONE `#if` block that reads the symbols), `BuildSpec`
  (the config asset), and `BuildSpecService` (the only thing screens ask). The platform falls back to
  Unity's own defines when ours are absent, since Unity cannot be wrong about it; the channel falls
  back to `Independent`, because a build with no channel symbol *is* the free one.
- **A build names itself in the version line**, which is the only place a player ever reads any of
  this: `gv X, sv Y, mg Z, <Platform>, <Channel>, <Debug|Release>`. `BuildTypeText` builds the tail,
  `BuildSpecService.BuildType` carries it, `Shared`'s `VersionText` joins it to the three numbers,
  and the settings label and the log's first line take the same value - a player quoting the screen
  and a log attached to the report can never name two different builds. Deliberately untranslated:
  these are the enum members this document names, and a report quoting them in the reader's language
  names nothing anyone can grep for. The variant is `DebugUtils.IsDebug`, not a `BH_BUILD_*` symbol -
  there is none, see `BuildProfileVariant`.
- **One `BuildSpec` asset per platform-channel PAIR**, named as the specification names it -
  `Spec_WIN_STEAM`, `Spec_ANDROID_RUSTORE`, in `Assets/Settings/Build Specs/`. It carries what differs
  between builds: `CommunityLinks`, `Texts` (localization keys this build answers itself), `Assets`
  (named objects - a store badge, a rating mark) and `LevelSources` (extra, READ-ONLY places this
  build reads levels from - the player's own folder is never in here, every build has it and
  `LevelsExplorer` builds it directly). Generic collections rather than a field per store, which is
  the shape this refuses. The two scalars beside them are `SteamAppId`, below, and `DiscordAppId` -
  the Discord application Rich Presence shows under, authored on the three `*_STEAM` specs only,
  since Discord ships in the Steam builds alone (`Docs/Architecture/STEAM_INTEGRATION.md`, "`Steam/Discord/` - Rich Presence").
- **A Steam build reads the workshop TWO WAYS, and what the player sees is a setting.**
  `Specifics.Steam`'s `SteamWorkshopLevelSource` is a real `ILevelSource`. It QUERIES the player's
  subscribed items (`Ugc.Query.WhereUserSubscribed`) and appends one entry per installed item's own
  `Item.Directory` - which is what makes it independent of whether the game was INSTALLED through
  Steam at all, the case every development build is in. It also READS THE DISK, through
  `Specifics.Shared`'s `SteamWorkshopPath` (`<install>/../../workshop/content/<appid>`, off
  `SteamApps.AppInstallDir`) and, when the app is not installed and that answers nothing,
  `SteamInstallLocations` + `SteamLibraryFolders` - the client's likely roots and the libraries its
  `libraryfolders.vdf` names.
  **`UserSettings.General.ShowAllFoundContent` decides which**, default **off**. Off, the query is
  the answer and unsubscribing makes a level go away. On, both run and `SteamWorkshopMerge` unions
  them, keeping what only the disk knew about. It is a GENERAL setting rather than a Steam one
  because "what a source says is yours" and "what is actually lying there" is a question every
  source could answer; today only this one does, and a source with one way of looking ignores it.
  **A LEVEL CARRIES HOW SURE ITS SOURCE WAS** - `Core`'s `LevelSourceConfidence`, three values and
  not two. `Confirmed` (zero, so every other source is unchanged) draws nothing; `NotListed` - the
  source answered and did not name it - draws "Not subscribed"; `Unverified` - the source could not
  be asked - draws "Offline". Telling a player a level is missing from their subscriptions on the
  strength of a network failure is a claim about their account, so **a failed query overrides the
  setting entirely**: both modes then list the disk and mark every entry `Unverified`. It reaches
  the card through `LevelsCache.ConfidenceOf`, recorded beside the source id with the same
  "first source wins" rule, and lands in the level browser's badge slot - which was free, the lock
  owning the icon and the source name the tag. Grid and list differ by a USS class rather than by
  which elements exist, so marking it once marks it in both.
  **No per-OS control flow exists in any of this.** Both the query and `AppInstallDir` ask the
  client; the last-resort root search is a per-platform TABLE (`SteamInstallLocations`), not
  branching. Walking up from `Application.dataPath` to a folder named `steamapps` was rejected and
  stays rejected; the registry is not merely rejected but unavailable - `Microsoft.Win32.Registry`
  is in neither the player's nor the Editor's assembly references under this project's
  `NET_Standard_2_0` profile, so a client installed outside Program Files is not found.
  **The app id is `BuildSpec.SteamAppId`** - 4546060, `store.steampowered.com/app/4546060`. It sits
  on the spec rather than on the level source that first needed it, because initializing the client
  is a second consumer and one number with two homes is two answers.
  **`Specifics.Steam` reaches UP rather than being called down into**: it compiles only under
  `BH_BUILD_STEAM`, so `RootScope` cannot name it - `SteamWorkshopSourceProvider` holds a delegate
  that `SteamWorkshopInstaller` installs on `BeforeSceneLoad`, the same inversion
  `BuildSpecResolver.EditorResolver` makes for `Services.Editor`. What `RootScope` decides is only
  whether the build HAS Steam integration; everything else is the source's own business, answered
  when a browser asks it. The settings travel as a LIVE reference, so toggling the setting takes
  effect on the next scan rather than the next launch.
  **The Workshop carries levels AND resource collections, and a Steam build publishes both.** One
  scan (`SteamWorkshopItems`) serves two sources: `SteamWorkshopLevelSource` keeps the folders whose
  marker is `metadata.*`, `SteamWorkshopCollectionSource` those whose marker is `collection.*`
  (`WorkshopItemClassifier`), so a collection never shows up as a broken level. Uploading is the second
  seam, `Services.Shared`'s `SteamWorkshopPublisher`, installed by the same `SteamWorkshopInstaller`;
  a build without Steam leaves it null and the editor offers grading without the publish button.
  `Docs/Architecture/STEAM_INTEGRATION.md`, "The Workshop carries two kinds of item", carries the identity, tag and limit rules.
  **`SteamRuntime` is the entire client lifecycle** (`Init`/`Shutdown`, one attempt per session,
  `asyncCallbacks: false`), initialized on the **first question or when `RootScope` has resolved the spec**, whichever comes first - `BuildLevelSources` needs
  a source while the container is still being built, and every `IInitializable` runs after that. It
  pumps `SteamClient.RunCallbacks` once per frame for the whole session once the client is up
  (`PumpAsync`) - whoever chose that flag owes the pump - and `AwaitPumped` is only a plain await
  on the player loop for one Steamworks task. `ResetForSession` on `SubsystemRegistration` is
  load-bearing - with Enter Play Mode's domain reload disabled the one-shot guard would span
  sessions, and every run after the first would fail **silently**.
  **Nothing in `Specifics.Steam` is covered by a test and none of it can be** - it is
  `Steamworks.ItemState` and a live client throughout, and mirroring those flags to make it testable
  is what `KeyBindingMask`'s header rejects as a second source of truth against the engine's own. The
  pure pieces are all in `Specifics.Shared`'s `Steam/` and are tested there. The assembly does not
  even compile without a Steam Build Profile active, which is also why a NATIVE plugin imported
  mid-session needs an Editor restart before `Init` can succeed at all.
- **The scene references exactly ONE spec, never a registry of them**, and that is the whole asset
  exclusion mechanism: Unity packs an asset because something reachable from a built scene points at
  it, so eleven of the twelve specs - and every link, icon and text only they reference - are
  reachable from nothing and are never packed. `Services.Editor`'s `BuildSpecSceneProcessor` rewrites
  `RootScope._buildSpec` on the temporary scene copy at build time (the scene on disk is never
  touched) and **fails the build** when zero or two specs claim the pair. It addresses the field by
  NAME, so Editor tooling pulls in neither `Services.Root` nor VContainer.
- **`RootScope._buildSpec` is EMPTY in the scene and `[HideInInspector]`**, because an author is not
  the one who answers it: the build writes it on the copy, and Play mode reads
  `BuildSpecResolver` instead. A value saved there is a second answer that travels through git and
  outlives the question - the scene carried `Spec_ANDROID_FREE` while every desktop session ran as
  Windows/Independent, which is what the resolver replaced. The field is hidden rather than removed
  because it must stay SERIALIZED for the build to write it.
  That leaves ONE silent path, and it is closed: `OnProcessScene` finds no scope in most scenes, so
  "found none anywhere" is only knowable afterwards - `OnPostprocessBuild` therefore **fails a build
  that assigned no spec at all** (a scene left out of the build settings, a renamed field, a scope
  moved into a runtime-instantiated prefab). `Services.Shared.Tests`' `BuildSpecAssignmentTests`
  pins both halves: a scene in the build carries the field, and it carries nothing in it.
  **An incremental build is the one exception**: an unchanged scene is taken from Unity's build
  cache without `OnProcessScene` running, and its cached output already holds the spec written the
  last time it was processed. A PC player is then asked directly: `BuildSpecOutputScan` reads its
  data folder for each spec's serialized name (an int32 length, then the bytes), and that answer is
  final - exactly this build's spec passes, another fails with "build again with Clean Build", none
  fails as missing. Where the data cannot be read (a mobile package, an LZ4-packed `data.unity3d`)
  the fallback is a record: every assignment and every passing scan writes the spec's guid to
  `Library/BuildSpec/<target>.txt`, `BuildSpecScenesCollector` hands over the scenes the build was
  asked for, and the build passes only when one of them carries the field AND the record names this
  build's spec. `[BuildCallbackVersion]` does not help: raised, the next incremental build still
  reused the scene unprocessed (2026-10-12).
- **A spec's `Texts` are the one text that can be kept out of other builds.** The string table is
  Addressable and ships whole no matter who references it, so a key that must not exist in another
  build cannot live there. `LocalizationTextService` consults `BuildSpecService` first and the table
  second. The cost is stated where it is paid: that text does not go through the public YAML
  (`DocsPublic/game/`) or a translator.
- **Per-build CODE is gated by the symbols**, and a whole integration (a store SDK wrapper) belongs
  in its own assembly with `defineConstraints` rather than in `#if` blocks scattered across screens.
- **The profiles that set those symbols are GENERATED**, two per pair - `WIN_STEAM_Release`,
  `WIN_STEAM_Debug` - by `Services.Editor`'s `BuildProfileGeneratorScriptable` (data) +
  `BuildProfileGenerator` (logic) + its own inspector, the SO/static/CustomEditor split every
  generator here takes. **Which pairs exist is read from the `BuildSpec` assets**, so a new pair is
  created by adding a spec and there is no second list to keep in step. Unity hardcodes the output
  folder (`Assets/Settings/Build Profiles/`) inside `CreateBuildProfile` and keys each profile's
  remembered build output path on its asset path, so the profiles stay there and are never moved.
  Re-running rewrites **only** the closed list of fields the generator owns - the defines, the
  Development Build flag, Autoconnect Profiler, Android's Profileable Shell, Android's Debug Symbol
  level and format, Windows' Copy PDB Files, and macOS' architecture - so a profile's own
  compression, output path or keystore survives. Two traps are paid for in code and pinned by
  `Services.Shared.Tests`' `BuildProfileAuditTests`: the public `scriptingDefines` setter does
  **not** set `m_HasScriptingDefines` (left at 0 the whole list is ignored, and the build compiles
  with no `BH_BUILD_*` at all), and Development Build has no public API - it is
  `m_PlatformBuildProfile.m_Development`, reached through the managed reference by `SerializedObject`.
- **Debug ships full debugging symbols; an Android Release ships the symbol table.** It is
  expressible on exactly two platforms and the generator writes it on both. **Android**:
  `m_DebugSymbolLevel` is `SymbolTable` (2) for Release and `Full` (4) for Debug, and
  `m_DebugSymbolFormat` follows the CONTAINER the profile builds, read off its own
  `m_BuildAppBundle`: `IncludeInBundle | LegacyExtensions` (6) for an app bundle (Google Play,
  RuStore), since a store console reads the symbols from inside it, and
  `Zip | LegacyExtensions` (5) for an APK (Free), which has nowhere to put them. **Windows**:
  `m_CopyPDBFiles` is on for Debug and off for Release. **Linux, macOS and iOS can say
  nothing**: their settings objects carry no symbol field at all and iOS leaves dSYM to Xcode,
  so their silence is an absence rather than a decision. **Android Release shipped `None`
  until 1.0.0**, to drop `il2cpp.usym` - Unity packs it as `lib/<abi>/libil2cpp.usym.so`
  whenever the level is not `None`, measured at 25.7 MB of a 124.9 MB release APK. It was
  reversed for the release because of what it cost: Play Console symbolicates an IL2CPP crash
  only from the symbols that release carried, and nothing can be uploaded after the fact for a
  build already out there. A Windows Release crash still has no store-side symbolication to
  make up for the missing PDBs.
- **The variant is not a third data axis** - `BuildProfileVariant` lives in `Services.Editor` alone
  and there is no fourth symbol, because `Debug.isDebugBuild` already answers it. Release defines
  `BH_USE_BURST` **and `BH_NO_CHECKS`** and is not a development build; Debug is the inverse. See
  BUILD_CLIENT.md's "Build variants".
- **`BH_NO_CHECKS` is the managed half of the same decision as Burst**, and it is written by the
  same Release-only branch of `BuildProfileGenerator.Defines`. Every `[Il2CppSetOption]` in the
  project sits behind it, so a Release build drops il2cpp's null and array-bounds checks on the
  types that opted in while a Debug build of the same pair keeps them - which is how a
  Release-only crash is reproduced without editing a line. It means nothing outside IL2CPP, so no
  test can observe it and none tries; `BuildProfileAuditTests` pins only which profiles carry it.
  Which types opted in, and the rule that keeps a parser of player-supplied bytes out of that set,
  is `Docs/Issues/IL2CPP_CHECKS.md`. The attribute itself is the project's own
  (`Shared/Utils/Il2CppSetOptionAttribute.cs`) because Unity's copy is `internal`.
- **Which spec the Editor plays with is RESOLVED, not assigned.** `Services.Shared`'s
  `BuildSpecResolver` holds a `#if UNITY_EDITOR` delegate that `Services.Editor`'s
  `BuildSpecEditorResolver` installs on every domain load; it answers from the active build target
  and the active profile's symbols, falling back to the Windows/Independent **pair** (never to a
  direct asset reference). `RootScope.Configure` resolves it **once** and uses it twice - the DI
  parameter *and* `BuildLevelSources`, which reads the spec directly and would otherwise keep
  serving another build's level sources. It writes nothing: the scene on disk is untouched, which is
  why `Tools/Build/Assign Active Build Spec` is gone - it had to be remembered, and its answer
  travelled to every other machine as a scene diff.
- **Reasoning behind the spec shapes** (the code keeps one line each):
  - One asset per PAIR, not per channel with a platform list: the axes really cross (Steam on Windows
    and on macOS differ in what a store page may link to). The collections are links, texts, assets and
    level sources because a build differs in what it may show, say, display and read.
  - `BuildSpecAssetEntry` is addressed by a string id, so a new per-build image is an inspector row; the
    id is the stable part. `LevelSourceAsset` carries a KIND rather than a path (a workshop folder
    depends on where the client is installed); its path override is for a fixed store location or a dev
    build pointed at test content.
  - `BuildSpecService` validates, and degrades toward "nothing extra" (no links, no overrides, no assets)
    instead of throwing: a misconfigured build must still boot so someone can read its logs. Its
    `BuildType` reads the SPECIFICATIONS because the asset is what the build was handed, and a mismatch
    would otherwise name the wrong build.
  - `BuildSpecResolver` is a static delegate, not a container service: `RootScope` needs the spec while
    it is still building the container, and an Editor-only assembly may reference `Services.Shared` but
    never the reverse.
  - `BuildSpecText` is not `StringLocalized`: that type keeps its languages in auto-properties, which
    Unity does not serialize, so it would reach the inspector as an empty box. Its `Key` is an ordinary
    localization key so an override is addressable by the name the UI already asks for.
  - `CommunityKeys` derives title and description keys from the link id, so the three cannot drift
    apart; `LocalizationKeyAudit` scans source text and reports those keys as orphans in `Audit Orphan
    Entries` (a lower-confidence report that deletes nothing). The id, not the built key, must be one
    segment: an underscore adds a segment the grammar still accepts and files the link under a domain
    nobody wrote. `CommunityLinkAsset` is its own asset because one link (Discord) is on every channel;
    its URL may differ per language only as another page of the same site, a different SITE is a
    different asset in a different channel.
  - `GamePlatform.Undefined` is 0 where `GameDistributionChannel.Independent` is 0: a build with no
    channel symbol genuinely is the independent one, while an unnamed platform is not "Windows".
    Consoles, servers and WebGL are absent from the enum on purpose.
  - `SiteLinks` holds the site base as a constant: `CommunityLink_website.asset` is reachable only
    through a spec's own list, which a channel may omit, and the update window must not lose its link.
- **Steam runtime and workshop scan details** (`Specifics.Steam` / `Specifics.Shared`):
  - `SteamRuntime` is `Init` and `Shutdown`, one attempt per session (a client not running at start
    will not have appeared one call later). `asyncCallbacks: false` because Facepunch's `true` spawns
    a background dispatcher that would resume a query off the main thread; the per-frame pump runs for
    the WHOLE session since Steam puts its own housekeeping through the same queue. It is called when
    `RootScope` has resolved the spec (the app id arrives with the scene, so `BeforeSceneLoad` is too
    early) and ahead of the first question: Steam decides what a session is in its first second and
    Steamworks asks for init "as early as possible". Its `Application.quitting` handler is subscribed
    unconditionally and early - an earlier handler's exception abandons the rest of a multicast list -
    with `-=` first so domain-reload-off runs do not stack. In the Editor the client is shut down on
    leaving Play mode, because Steam counts the Init-ing process as the running game and its Stop
    button otherwise killed the Editor. Success is logged, so silence means "nothing asked".
  - `SteamWorkshopItems` asks two ways. Off, the query is the answer; "no items" is an answer (ON
    marks all of the disk `NotListed`) while a FAILED query is not an empty one - both modes list the disk
    and mark every entry `Unverified`, never `NotListed` (a claim about the account) and never
    `Confirmed`. `LocateContentFolder` tries `AppInstallDir` first, then `SteamInstallLocations`: a
    table of guesses (data, not `#if`) once rejected and shipped because a build beside a library it
    was not installed into is now a requirement. `SteamLibraryFolders` reads only the `"path"` values of
    `libraryfolders.vdf`, surviving both historical shapes; the client's own root is always a library.
    `SteamWorkshopMerge` compares by full path, case-insensitively (the file id is not on the disk half;
    the cost is at worst a level listed twice, never hidden). `SteamWorkshopPath` locates content from
    `<library>/steamapps/common/<game>`: up two folders, down into `workshop/content/<appid>`; going up one
    or three lands on a real, wrong folder, which is why its test pins the COUNT and builds paths with
    `Path.Combine` off a rooted prefix (`GetFullPath` follows the HOST's rules). It does not validate its
    result: a wrong layout reads as "nothing subscribed". Unsubscribing releases only a folder named by
    its file id, and only with a running client, or it would be downloaded again.
  - `WorkshopTags`: tags describe (the Workshop's filters), key-values identify (`bhid` makes a second
    publish an update, `mg` lets a client refuse an item before downloading). Media is no family - a
    collection of only media is refused (`MediaOnly`) and gets no tag, since an "audio" filter would
    list every collection whose prefab plays a sound. `WorkshopItemClassifier` reads the marker file
    (a folder with both is a level: the older shape, which a stray manifest must not hide).
    `SteamWorkshopPublisher`'s content descriptors are sent with every publish and never stored in the
    level, so a copy does not carry the first author's answers.
  - Discord: `DiscordRuntime` uses the unauthenticated half only; a Discord that is not running is
    ordinary (first failure of a session logged once, later ones silent until a success). Updates are
    throttled (`DiscordUpdateThrottle`: five per twenty seconds, then silently dropped) and coalesced
    to the latest pending presence; statics reset on `SubsystemRegistration` and the presence is
    cleared on leaving Play, or the Editor would stay "playing Bullet Hero". `DiscordActivityText` is
    FINISHED text with value equality so an update equal to the last is dropped; a field over Discord's
    limit rejects the whole activity, so `DiscordPresenceComposer` clamps. The menu ignores
    `GameData.MetaInfo` (its background arena sets it too); a named level is one line, split into
    details and state only when it would not fit; at most two buttons, the store page first, then the
    Workshop item for a Workshop level and the community server otherwise.
- Editor commands: `Tools/Build/Audit Build Specs` (duplicates, undefined platforms, which spec the
  active target resolves to, which required symbols are missing, and which spec Play mode will
  actually use). Generation has no menu item on purpose - it acts on the settings asset an author is
  looking at.

## The Steam plugin gate

Keeps the Steam binaries out of every build that is not a Steam build, the half a scripting symbol cannot
do (`Services.Editor`'s `SteamPluginGate`, `SteamPluginBuildVerifier`, `SteamPluginCatalog`,
`SteamPluginPolicy`). The same mechanism keeps each store's Android library module out of every build
of another channel: `StorePluginGate`, a per-channel table of `.androidlib` folders - Google Play's
and RuStore's (`SPECIFICS_LAYER.md`, "Google Play" and "RuStore"). RuStore's Maven repository is the
one thing in every Android build, in `Assets/Plugins/Android/settingsTemplate.gradle`, and inert there.

- **A plugin's only build-time axis is the PLATFORM.** `BH_BUILD_FREE` says nothing about which files are
  packed, so a Windows/Independent build ships `steam_api64.dll` exactly as a Windows/Steam one does.
  Define Constraints look like the answer and are not: Unity's issue tracker records that they are
  offered on native plugins while only working on managed ones, and nothing here could notice a
  constraint that quietly does nothing.
- **The mechanism is `SetIncludeInBuildDelegate`** (what the deprecated
  `BuildUtilities.RegisterShouldIncludeInBuildCallback` was folded into): it decides per plugin at BUILD
  time and writes nothing to the `.meta`. Toggling `SetCompatibleWithPlatform` instead would cost a
  reimport mid-build, a git diff, and a project left with a wrong importer whenever a build fails before
  its restore (the reasoning `BuildSpecSceneProcessor` gives for rewriting the scene COPY).
- **It runs on every domain load** (`[InitializeOnLoad]`): Unity keeps the delegates in a static map keyed
  by asset path, marked `[AutoStaticsCleanupOnCodeReload]`, so a recompile clears every registration and
  the next build silently packs everything. The channel is resolved INSIDE the delegate, once per plugin
  per build, off the build target as `BuildSpecEditorResolver` does, so a profile switch needs no
  recompile. A plugin imported after the last reload is not covered until the next one; that gap is left
  open on purpose, because the verifier sweeps the output regardless.
- **The verifier exists because the first half is unverifiable from inside**: the delegate is consulted by
  native code and reports nothing, registrations are wiped by every reload, so every way it can stop
  working looks like it working. It checks BOTH directions: a Steam build WITHOUT `steam_api64.dll` is the
  worse failure (a `DllNotFoundException` in front of a player; store builds are the ones nobody
  test-runs from the Editor). Presence is "at least one native", never "every one" (architecture,
  scripting backend and link-time `.lib` stubs move what Unity copies). Removal is a WARNING, since the
  artifact is already correct and a non-zero count only means the in-editor gate missed a plugin; a file
  that could not be removed IS a failure. On macOS it runs before any external signing, because removing a
  file from a signed `.app` invalidates the signature.
- **The catalog is a folder scan**, not a list: the SDK ships ten binaries across four architectures and
  renames them between releases, and a stale list would turn both halves into a no-op. Native and managed
  are both gated, but only native can be VERIFIED: under IL2CPP a managed assembly is compiled into
  `GameAssembly` and has no output file. A built player is matched BY FILE NAME, the only handle left
  (`redistributable_bin/win64/steam_api64.dll` is flattened into `<Name>_Data/Plugins/x86_64/`); two
  architectures of one library share a name (`libsteam_api.so`), hence a set.
- **`SteamPluginPolicy` is shared on purpose**: two copies of "which channel ships Steam" or "where this
  build's own files live" is how a guard passes while the artifact is wrong. The plugin-root test keeps
  its separator (a bare `StartsWith` would claim `Facepunch.Steamworks.Extra`). A sweep may delete only in
  the narrowest folder that can hold a native plugin (the `*_Data` next to the executable; a macOS `.app`
  or Gradle project is already a directory, and the output path IS that folder).

## The uninstaller beside an Independent PC build

An Independent (free) Windows, Linux or macOS build carries `unins000` beside the player (the name
Inno Setup gives its own uninstaller, for consistency); a store build
does not, since the store removes it (`UninstallerLayout.Applies`). The program is `BH.UNINS/` in the
project root, a plain .NET console with no reference to the game, so it can leave for a repository of
its own. `UninstallerBuildStep` publishes it before the player like the MCP server (a failed publish
stops the build), and after it - last, `callbackOrder` 100 - copies it and writes `unins000.json`.

- **It removes exactly what the manifest lists, and nothing of the player's data.** The manifest names
  every top-level entry of the player folder at the end of the build (the `.app` alone on macOS),
  minus the uninstaller and Burst's `_DoNotShip` folder. The IL2CPP
  `_BackUpThisFolder_ButDontShipItWithYourGame` folder IS listed: it sits in the folder the build wrote,
  and a game run from there is removed with it. A file the player put beside the game
  stays, and the folder goes only once empty. `UninstallManifest.Parse` refuses a name with a separator
  or `..`, so a tampered manifest cannot reach outside the folder.
- **No question is asked**, by the author's choice. **What runs from the folder is closed first**
  (`RunningProcesses`): every process whose executable lies in it, helpers before the game, so BH.MCP
  goes before Bullet Hero. Each is asked to quit (its window's close message on Windows, SIGTERM
  elsewhere), so the game writes what it keeps on quit; one still alive after
  `RunningProcesses.QuitMilliseconds` is ended by force (BH.MCP has no window, so it always is). One that
  survives even that refuses the whole run instead of leaving half a game.
- **The uninstaller removes itself last.** Windows locks a running binary, so a hidden PowerShell
  started BEFORE the closing pause waits for the process to end, however it ends, then deletes `unins000.exe` and the
  emptied folder. Started after the pause instead, closing the window on the result kills the process
  first and leaves the uninstaller behind. Linux and macOS unlink it directly.
- **Windows is NativeAOT, the others are self-contained**: native is about a tenth of the size (measured
  2026-10-12: 1.6 MB against 12.3 MB; single-file compression only reached 10.6 MB). NativeAOT cannot
  cross the host OS, so only a Windows Editor publishes it, linking with the MSVC an IL2CPP Windows build
  needs anyway; the linker finds MSVC through `vswhere`, which the build step puts on `PATH`.
- **macOS carries arm64 alone**, beside the bundle: the player itself is Apple silicon only (see the
  profile generator notes below).
- **The Windows installer leaves it out** (`Helpers/Installer/BulletHero.iss`): Inno Setup writes its own
  `unins000.exe`, which also clears the Apps entry, and the two would overwrite each other.
- The manifest's shape has two writers that change together: `UninstallerLayout.ManifestJson` (the
  build) and `UninstallManifest` (the program).

## Profile generator notes

- **Profiling is one intent expressed twice**, which is why it belongs to the variant and not to the pair:
  Debug gets Autoconnect Profiler (already a development build; connecting on launch catches a startup
  frame), Release gets Android's Profileable Shell (new in 6.6, the only way a non-development Android
  build is profilable by system tools, and Release is the only place honest numbers exist since Burst is
  on there alone). `m_ProfileableShell` is Android-only, so it is guarded by platform and then REQUIRED;
  a silent skip would hide Unity renaming the field. The same holds for the debug-symbol fields.
- **The symbol enums are restated as ints**: `Unity.Android.Types.DebugSymbolLevel` and
  `DebugSymbolFormat` live in a module assembly the generator does not reference. Both are bit flags
  without `[Flags]` (level `None` 1, `SymbolTable` 2, `Full` 4; format `Zip` 1, `IncludeInBundle` 2,
  `LegacyExtensions` 4), and ZERO is a member of neither, so writing 0 for "off" writes a value neither
  can name. `SymbolTable` carries the function names a stack needs without Debug's line-level `.dbg.so`.
- **macOS is Apple Silicon only**: a macOS profile defaults to a UNIVERSAL build and 6.6 deprecated Intel
  macOS, so the default would ship a doubled binary whose second half is scheduled for removal. It is
  made once here instead of in twelve inspectors. macOS ALONE: Windows profiles carry the same
  `m_Architecture` property, but x64 against ARM64 there is the author's call, like compression. A
  missing property is a hard failure, since a silent Universal build is what this exists to prevent.
- **Platforms are addressed by GUID**, never `InstalledPlatformInfo.displayName` (Android's is `Android`
  with a U+2122 in it, and names are re-spelled between versions). A wrong guid is caught twice: the
  module list must contain it, and the profile built from it must report the expected `BuildTarget`.
- **The profile generator owns no output folder or pair list**: `CreateBuildProfile` takes no path, Unity
  keys each profile's remembered build path on its asset path, and the BuildSpec assets already answer
  which pairs exist.
- **`BuildSpecSceneProcessor` fails the build on a missing symbol unless it is a development build.**
  The spec asset decides the content, the symbols decide which branch the code compiles as, and a store
  build compiled as another store's branch is invisible until a player finds it. A quick local
  development build straight off a classic platform is ordinary work and only warns. The player is
  already written when the post-process runs, so it can refuse to call the build a success, not stop the
  binary. `BuildSpecCatalog` reads the symbols the build WILL compile with rather than
  `BuildSpecifications`, which lags a profile switch by one recompile.
