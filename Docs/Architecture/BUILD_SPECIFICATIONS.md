# Build specifications

Split out of the project's root `CLAUDE.md`, which keeps the summary and links here.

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
  since Discord ships in the Steam builds alone (`Assets/Code/Specifics/CLAUDE.md`, "`Steam/Discord/`").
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
  `Assets/Code/Specifics/CLAUDE.md` carries the identity, tag and limit rules.
  **`SteamRuntime` is the entire client lifecycle** (`Init`/`Shutdown`, one attempt per session,
  `asyncCallbacks: false`), initialized **lazily, on the first question** - `BuildLevelSources` needs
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
- Editor commands: `Tools/Build/Audit Build Specs` (duplicates, undefined platforms, which spec the
  active target resolves to, which required symbols are missing, and which spec Play mode will
  actually use). Generation has no menu item on purpose - it acts on the settings asset an author is
  looking at.
