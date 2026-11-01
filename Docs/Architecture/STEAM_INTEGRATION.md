# Steam integration: the Workshop and Discord Rich Presence

Split out of `Assets/Code/Specifics/AGENTS.md`, which keeps the summary and links here.

`Specifics.Steam` (gated on `BH_BUILD_STEAM`) and the pure half in `Specifics.Shared/Steam/`. The
layer rules they follow - seams, `SubsystemRegistration`, no gated test assembly - are
`SPECIFICS_LAYER.md`; keeping the Steam binaries out of non-Steam builds is
`BUILD_SPECIFICATIONS.md`, "The Steam plugin gate".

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
- **What is uploaded is staged by the host** (`Services.GameEditor`'s `WorkshopPublishService`, a
  clean copy under `temporaryCachePath/workshop-staging/<bhid>`), never the live folder.
- **A refused NEW item is deleted** (`SteamUGC.DeleteFileAsync`): CreateItem succeeding and the update
  failing leaves an empty item with no `bhid` that no later publish can find. A failure carries a
  `WorkshopFailure` reason (mapped from Steam's `Result` in `FailureOf`) plus the client's own data in
  `Error`, which the editor explains and the author can quote.
- **Content descriptors go up by reflection, in a second update** (`SteamContentDescriptors`):
  Facepunch's `Ugc.Editor` has no descriptor API, only the internal `ISteamUGC` does. It fails soft (a
  warning on a published item), and `link.xml` beside it keeps the members IL2CPP stripping would
  remove. Replace it if Facepunch grows a public API.

## Compile-checking `Specifics.Steam` without a Steam build

**`Specifics.Steam` CAN be compile-checked without a Steam build**, and should be after any change:
a throwaway `netstandard2.1` csproj with `DefineConstants=BH_BUILD_STEAM`, `Compile` over
`Assets/Code/Specifics/Steam/*.cs`, and references to every `Library/ScriptAssemblies/*.dll` (minus
tests and editor assemblies), `Editor/Data/Managed/UnityEngine/*.dll`, the Win64 Facepunch dll and the
SDK's NuGet dlls - but NOT the SDK's own `bin~` output, which is a second copy of every SDK type.
Built with the Editor's bundled `dotnet`, it reports real `CS` errors in about a second.

## `Cloud/` - Steam Cloud saves

`SteamCloudStore` is the `ICloudStore` over `SteamRemoteStorage` - the API, never Auto-Cloud - and
`SteamCloudInstaller` puts it into `CloudStoreProvider.Store` on `BeforeSceneLoad` (reset on
`SubsystemRegistration`). Its `Closing` is `SteamRuntime.BeforeShutdown`, raised at the top of
`Shutdown` while the client still answers, which is where the final push of a session runs. Everything
else - what syncs, the three-way rule, levels as units, tombstones - is the game's, in
`CLOUD_SAVES.md`.

## `Steam/Discord/` - Rich Presence

Discord is **Steam specifics, not a channel**: unauthenticated Rich Presence talks over RPC to a
Discord client on the same PC, and on the desktop channels only the Steam builds carry store
integrations. So it lives inside `Specifics.Steam` and needs no asmdef of its own. The plan that
built it is `Docs/Plans/DISCORD_PRESENCE_PLAN_COMPLETED.md`; the runtime details (throttle drop,
coalescing, clamping) are also summarized in `BUILD_SPECIFICATIONS.md`.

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
- **The vendored SDK is trimmed and gated** - see `Docs/AgentRules/dependencies.md`. A version drop
  re-applies both patches, or every non-Steam build ships a Discord binary.
