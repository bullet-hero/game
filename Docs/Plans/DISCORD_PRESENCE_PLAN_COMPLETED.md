# Discord Rich Presence in the Steam builds

## Goal

A player running a Steam build with the Discord desktop client open shows "Playing Bullet Hero" in
Discord with what they are doing (menu, a named level and its authors, making a level, the sandbox),
a timer, and up to two buttons - and every non-Steam build ships no Discord code or binary at all.

## Context

- **Why Steam only.** Discord's unauthenticated Rich Presence talks to a locally running Discord
  client over RPC. That is a desktop-PC situation, and on this project's desktop channels only the
  Steam builds carry store integrations at all. So Discord is Steam specifics, not a new channel:
  it lives in the existing `Specifics.Steam` assembly, under a `Discord/` subfolder, gated by the same
  `BH_BUILD_STEAM` constraint. **No new game-side asmdef.**
- **Which SDK.** The Discord **Social SDK** (the successor of the deprecated Game SDK), used in its
  "Rich Presence without authentication" mode: `Client.SetApplicationId` + `Client.UpdateRichPresence`,
  never `Client.Connect`, no OAuth, no account linking. Reference:
  https://docs.discord.com/developers/discord-social-sdk/development-guides/setting-rich-presence
  (section "Rich Presence Without Authentication"). The Unity flavour ships as a zip the Developer
  Portal hands out, which is an embedded UPM package; its plugin runs the SDK callbacks itself, so
  there is no `RunCallbacks` pump to write (unlike `SteamRuntime`).
- **No settings toggle, on purpose.** User settings are an SDK model (`BH.SDK`'s `UserSettings`), so
  adding a bool is a model-generation bump with a snapshot and a migrator (root `CLAUDE.md`, Rule 11;
  `Docs/VERSION-BUMP.md`). Discord already owns the off switch - its own "Share your detected
  activities with others" privacy setting - so the game does not grow one. Privacy is instead built
  into WHAT is shown (next point).
- **What is shown, and what is never shown.**
  - A level's NAME and AUTHORS are shown only when the level came from the Workshop
    (`LevelSourceIds.Workshop`) or ships with the game (`LevelSourceIds.Builtin`) - i.e. it is
    already public. A local level, possibly an unpublished draft, shows a generic "Playing a custom
    level".
  - The editor never names the level being edited, and an Editor-to-Game play test
    (`GameData.IsEditorRoundTrip`) reads as editing, not as playing.
  - The menu's background arena is not a level the player is playing (`BackgroundBotService` also
    calls `GameData.SetMeta`), so the menu shows "In the menu" whatever `MetaInfo` holds.
- **Timer.** Counts up from the moment the Game screen opened (`ScopeManager.OnLoad` with key
  `"Game"`), and from the moment the Editor or Sandbox screen opened. A restart does NOT reset it:
  `PlayerService.Restart` fires `LevelStopped`/`LevelStarted`, a death-heavy run restarts every few
  seconds, and Discord rate-limits activity updates (see the throttle below).
- **Buttons** (at most two, Discord's limit): "Workshop page" for a Workshop level, pointing at
  `https://steamcommunity.com/sharedfiles/filedetails/?id=<id>`, and "Join the Discord server",
  pointing at the build spec's `discord` community link. The Workshop id is the level folder's name:
  a Workshop item folder is named by its published file id (`SteamWorkshopLevelSource.ReleaseAsync`
  already relies on that with `ulong.TryParse(directory.Name, ...)`).
- **Must not break:** non-Steam builds, Steam init order (`RootEntryPoint.InitializeSteam`), the
  Enter-Play-Mode-without-domain-reload discipline (`Assets/Code/Specifics/CLAUDE.md`, rule 1), and a
  machine with no Discord running (then the integration is silent apart from one log line).

## Layering

```
Services.Shared/Steam/Discord/   seam (static delegate) + pure composer        <- tested (Services.Shared.Tests)
Services.Root/Services/          DiscordPresenceService: listens, composes, pushes into the seam
Specifics.Shared/Steam/Discord/  pure throttle                                  <- tested (Specifics.Shared.Tests)
Specifics.Steam/Discord/         native: owns the Discord Client, installs into the seam
```

Same shape as `SteamWorkshopSourceProvider` / `SteamWorkshopInstaller`: `Services` owns a static
delegate, `Specifics.Steam` fills it on `BeforeSceneLoad`, a build without that assembly leaves it
null and every caller takes the null branch.

## Prerequisites - the author's, before Phase 3

Phases 1, 2 and 4 do not need any of this and can run first. **Phase 3 stops if any item is missing.**

1. Discord Developer Portal: create the application "Bullet Hero", enable the Social SDK
   (`Discord Social SDK` -> `Getting Started` form), note the **Application ID**.
2. Portal -> Rich Presence -> Art Assets: upload the game logo under the key **`logo`**
   (at least 512x512).
3. Portal -> Social SDK -> Downloads: the Unity package. Unzip it into `Packages/` (embedded package).
4. Gate the package so non-Steam builds never get it (Rule 5: the author edits asmdefs):
   - its runtime `.asmdef`: add `"defineConstraints": ["BH_BUILD_STEAM"]`;
   - its native plugins' importers: Android and iOS unticked (Standalone only).
5. `Specifics.Steam` references the package's runtime assembly - through the AssemblyBuilder asset in
   `Assets/Code/Architecture/`, not by hand.
6. After Phase 2 adds the field: set `Discord App Id` on `Spec_WIN_STEAM`, `Spec_LINUX_STEAM`,
   `Spec_MACOS_STEAM` in `Assets/Settings/Build Specs/` (Inspector). Every other spec keeps 0.

## Files

Created:

- `Assets/Code/Services/Shared/Steam/Discord/DiscordPresence.cs` - the seam
- `Assets/Code/Services/Shared/Steam/Discord/DiscordActivityText.cs` - what crosses the seam
- `Assets/Code/Services/Shared/Steam/Discord/DiscordPresenceComposer.cs` - pure: inputs -> text
- `Assets/Code/Services/Shared/Tests/DiscordPresenceComposerTests.cs`
- `Assets/Code/Services/Root/Services/DiscordPresenceService.cs`
- `Assets/Code/Specifics/Shared/Steam/Discord/DiscordUpdateThrottle.cs` - pure throttle
- `Assets/Code/Specifics/Shared/Tests/DiscordUpdateThrottleTests.cs`
- `Assets/Code/Specifics/Steam/Discord/DiscordRuntime.cs` - the native client
- `Assets/Code/Specifics/Steam/Discord/DiscordPresenceInstaller.cs`

Modified:

- `Assets/Code/Services/Shared/Build/BuildSpec.cs` - `DiscordAppId`
- `Assets/Code/Services/Root/RootScope.cs` - register `DiscordPresenceService`
- `Assets/Code/Services/Root/RootEntryPoint.cs` - initialize Discord beside Steam
- `DocsPublic/game/{en,ru,zh}.yaml` - six keys, then the `localization-sync` skill
- `DocsPublic/{en,ru,zh}/notes/game-privacy-policy.md` - a Discord section
- `DocsPublic/{en,ru,zh}/docs/1_game/5_troubleshooting.md` - "my status does not show"
- `Assets/Code/Specifics/CLAUDE.md`, `Assets/Code/Services/Shared/Steam/CLAUDE.md`,
  `Assets/Code/Services/Root/CLAUDE.md` (its index), `.claude/rules/dependencies.md`,
  `Docs/Architecture/BUILD_SPECIFICATIONS.md`

Read before starting: `Assets/Code/Specifics/CLAUDE.md`, `Assets/Code/Services/Shared/Steam/CLAUDE.md`,
`Assets/Addressables/CLAUDE.md` (§3 key grammar, §9 strings built in C#), `.claude/rules/tests.md`,
`Docs/TESTING.md`, and `SteamRuntime.cs` / `SteamWorkshopInstaller.cs` as the models to copy.

## Steps

### Phase 1 - pure halves and their tests

**1.1 `DiscordActivityText`** (`BH.Services.Shared.Steam.Discord`). An immutable class carrying
already-localized, already-clamped text:

- `string Details`, `string State` - either may be null (field omitted);
- `string LargeImageKey`, `string LargeText`;
- `long StartUnixSeconds` - 0 means no timer;
- `IReadOnlyList<DiscordButton> Buttons` - `DiscordButton` is a `readonly struct` with `Label`, `Url`;
- value equality (`Equals`/`GetHashCode` over every field, buttons compared element-wise), because
  the native side skips an update equal to the last one sent.

**1.2 `DiscordPresenceComposer`** (static, same namespace). Owns every Discord limit as a named
constant and every decision listed under Context:

- constants: `MaxTextLength = 128` (details, state, large text), `MaxButtonLabelLength = 32`,
  `MaxButtonUrlLength = 512`, `MaxButtons = 2`, `MinTextLength = 2`, `LargeImageKey = "logo"`,
  `WorkshopItemUrlPrefix = "https://steamcommunity.com/sharedfiles/filedetails/?id="`;
- the six localization keys as constants (see 4.1);
- `public static DiscordActivityText Compose(DiscordPresenceInput input, Func<string, string> localize)`.

`DiscordPresenceInput` is a `readonly struct` in the same file: `string ScopeKey`,
`bool IsEditorRoundTrip`, `string SourceId`, `string LevelName`, `IReadOnlyList<string> AuthorNames`,
`string LevelDirectoryName`, `long OpenedUnixSeconds`, `string DiscordInviteUrl`.

Rules, in order:

| `ScopeKey` | Details | State |
|---|---|---|
| `"Menu"` | `root_discord_menu` | null |
| `"Editor"`, or `"Game"` with `IsEditorRoundTrip` | `root_discord_editor` | null |
| `"Sandbox"` | `root_discord_sandbox` | null |
| `"Game"`, `SourceId` is `LevelSourceIds.Workshop` or `.Builtin`, `LevelName` non-empty | `LevelName` | authors joined with `", "`, null when none |
| `"Game"`, anything else | `root_discord_custom-level` | null |
| null or unknown | returns null (= clear the presence) | |

- `LargeText` = `localize("root_common_game-name")`; `LargeImageKey` = `LargeImageKey`.
- `StartUnixSeconds` = `OpenedUnixSeconds`.
- Buttons, in this order, stopping at `MaxButtons`: a Workshop button only in the named-Workshop row
  and only when `ulong.TryParse(LevelDirectoryName, out id)` succeeds and `id != 0`
  (label `root_discord_button-workshop`, url prefix + id); then the Discord button when
  `DiscordInviteUrl` is non-empty (label `root_discord_button-discord`). A url longer than
  `MaxButtonUrlLength` drops its button.
- Clamping: trim, cut to the max length (replace the last character by `…` when cut), and a text
  shorter than `MinTextLength` after trimming becomes null (Discord rejects one-character fields).

**1.3 `DiscordPresenceComposerTests`** in `Assets/Code/Services/Shared/Tests/` (existing assembly,
existing `Metadata.cs`; three attributes per Rule 8). Use `localize = key => "[" + key + "]"`. Cases:
one per table row; local level is not named; builtin level is named; round trip reads as editor;
Workshop button present for a numeric folder and absent for a non-numeric one; Discord button absent
when the invite url is empty; two buttons maximum; a 200-character name is cut to 128 ending in `…`;
a one-character author list yields a null state; equal inputs give `Equals` results.

**1.4 `DiscordUpdateThrottle`** (`BH.Specifics.Shared.Steam.Discord`, pure, no Unity types).
Discord allows 5 activity updates per 20 seconds; the throttle keeps one send per
`MinInterval = 4.0` seconds:

- `bool TryAcquire(double nowSeconds)` - true and records `nowSeconds` when at least `MinInterval`
  passed since the last acquire (or none yet), else false;
- `double NextAllowedAt` - when the next acquire will succeed.

**1.5 `DiscordUpdateThrottleTests`** in `Assets/Code/Specifics/Shared/Tests/` (existing assembly and
`Metadata.cs`): first acquire succeeds; second at +3.9 s fails; at +4.0 s succeeds; `NextAllowedAt`
moves with each success only.

### Phase 2 - the seam, the build spec, the root service

**2.1 `BuildSpec`** - copy the `SteamAppId` shape exactly: `public const ulong NoDiscordAppId = 0;`,
`[SerializeField] private ulong _discordAppId = NoDiscordAppId;` placed right under `_steamAppId`,
`public ulong DiscordAppId => _discordAppId;` beside `SteamAppId`. XML docs in the same voice.

**2.2 `DiscordPresence`** (static, `BH.Services.Shared.Steam.Discord`), header comment modelled on
`SteamWorkshopSourceProvider`'s:

- `public static Action<ulong> Initializer;` and `public static void EnsureInitialized(ulong appId)`
  (`Initializer?.Invoke(appId)`);
- `public static Action<DiscordActivityText> Sink;` - null text means "clear";
- `public static bool IsAvailable => Sink != null;`
- `public static void Publish(DiscordActivityText text) => Sink?.Invoke(text);`

**2.3 `RootEntryPoint.InitializeSteam`** - after the Steam line, add
`DiscordPresence.EnsureInitialized(_buildSpec.Spec.DiscordAppId);`. Same frame, same reasoning;
no new method.

**2.4 `DiscordPresenceService`** (`Assets/Code/Services/Root/Services/`), `IInitializable, IDisposable`,
registered in `RootScope` next to `LevelsCache` as
`builder.Register<DiscordPresenceService>(Lifetime.Singleton).AsImplementedInterfaces();`.
Injected: `ScopeManager`, `GameData`, `LevelsCache`, `BuildSpecService`, `ILocalizedText`,
`LocalizationService` (Core's, for the level's `IString`s).

- `Initialize`: if `!DiscordPresence.IsAvailable` return - nothing is subscribed in a non-Steam build.
  Otherwise subscribe to `ScopeManager.OnLoad` (record `_openedUnixSeconds =
  DateTimeOffset.UtcNow.ToUnixTimeSeconds()` and `_scopeKey = key`, then `Push()`) and to
  `ILocalizedText.LanguageChanged` (`Push()`).
- `Push`: build `DiscordPresenceInput` - `SourceId` from `LevelsCache.SourceOf(GameData.MetaInfo)`,
  `LevelName` from `LocalizationService.Resolve(meta.Meta.LevelName)`, authors from each
  `Author.Name` the same way, `LevelDirectoryName` from `meta.LevelDirectory?.Name`, invite url from
  `BuildSpecService.CommunityLinks` where `Id == "discord"` -> `UrlFor(current language)` (copy the
  lookup from `GameEditor/ViewsUnmanaged/CommunityView.cs`). Read the level fields ONLY when
  `_scopeKey == "Game"` and `GameData.MetaInfo.IsValid()`. Then
  `DiscordPresence.Publish(DiscordPresenceComposer.Compose(input, _text.Get))`.
- `OnLoad` fires before the new scope's services exist; that is fine, everything read here is Root's
  and `GameData` is set before `Load("Game")` (`Menu/Views/LevelView.cs`).
- `Dispose`: dispose subscriptions and `DiscordPresence.Publish(null)`.

### Phase 3 - native (needs every prerequisite)

**3.0 Read the package.** List `Packages/<discord package>/Runtime/` and record the exact C# names of:
the client type and its constructor, `SetApplicationId`, `UpdateRichPresence` and its callback
signature, `ClearRichPresence`, the activity type and its setters (`SetType`, `SetDetails`,
`SetState`, assets, timestamps, buttons), the result type's success check, and `Dispose`. The C++
docs name them `discordpp::Client`, `Activity`, `ActivityAssets`, `ActivityTimestamps`,
`ActivityButton`, `ClientResult.Successful()`. **If there is no button type or no unauthenticated
`UpdateRichPresence`, stop: this plan is wrong.** Also note which platforms its native binaries cover;
a platform without one is handled by 3.1's catch, not by code.

**3.1 `DiscordRuntime`** (`Assets/Code/Specifics/Steam/Discord/`, `BH.Specifics.Steam.Discord`), a
static class modelled on `SteamRuntime`, including its header-comment style:

- `EnsureInitialized(ulong appId)`: once per session; `appId == BuildSpec.NoDiscordAppId` -> one
  warning, return. Otherwise create the client and `SetApplicationId(appId)` inside a wide
  `try/catch` (missing native library, unsupported platform): on failure log a warning, stay off.
  Success logs one line.
- `Publish(DiscordActivityText text)`: ignore while off. Store it as `_pending`. If `_pending`
  equals `_lastSent`, drop it. If `_throttle.TryAcquire(Time.realtimeSinceStartupAsDouble)`, send
  now; otherwise start (once) a `UniTask` delay until `NextAllowedAt` that then sends the latest
  `_pending`. Sending: null -> `ClearRichPresence`; else build the activity (type Playing,
  details/state when non-null, large image key and text, start timestamp when non-zero, each
  button) and `UpdateRichPresence`. The callback logs the FIRST failure of the session only
  (Discord not running is ordinary) and resets that flag on the next success.
- `SubsystemRegistration` reset of every static, `Application.quitting` and (Editor)
  `ExitingPlayMode` -> clear the presence and dispose the client - copy `SteamRuntime`'s three hooks
  and their `-=`/`+=` discipline.

**3.2 `DiscordPresenceInstaller`** - `BeforeSceneLoad`, assigns unconditionally:
`DiscordPresence.Initializer = DiscordRuntime.EnsureInitialized;`
`DiscordPresence.Sink = DiscordRuntime.Publish;`

**3.3 Compile-check `Specifics.Steam`** with the throwaway csproj described in
`Assets/Code/Specifics/CLAUDE.md` ("CAN be compile-checked without a Steam build"), adding
`Discord/*.cs` and the package's runtime dll from `Library/ScriptAssemblies`. Expected: zero `CS`
errors.

### Phase 4 - strings and docs

**4.1 Keys** in `DocsPublic/game/en.yaml`, `ru.yaml`, `zh.yaml`, then import with the
`localization-sync` skill:

| key | en | ru | zh |
|---|---|---|---|
| `root_discord_menu` | In the menu | В меню | 在菜单中 |
| `root_discord_editor` | Making a level | Делает уровень | 正在制作关卡 |
| `root_discord_sandbox` | In the sandbox | В песочнице | 在沙盒中 |
| `root_discord_custom-level` | Playing a custom level | Играет в свой уровень | 正在玩自定义关卡 |
| `root_discord_button-workshop` | Workshop page | Страница в Мастерской | 创意工坊页面 |
| `root_discord_button-discord` | Join our Discord | Наш Discord | 加入我们的 Discord |

Every label is within `MaxButtonLabelLength`. None of these is Smart.

**4.2 Privacy policy**, all three languages: the opening list of what can leave the device gains a
Discord line; a new `## Discord` section after `## Steam Workshop` says: Steam builds only; the game
sends the Discord client running on your computer what you are doing (menu, editor, sandbox, or a
level's name and authors - only for Workshop and built-in levels), and the time you started; Discord
shows it to people per your Discord settings; nothing goes to the developer; turned off in Discord's
own activity privacy setting; no Discord account is linked, no sign-in. Update the date and the
policy version at the top as that page's header instructs. Run DocsPublic's `compare-translations`
skill.

**4.3 Troubleshooting**, all three languages: an entry "Discord does not show what I am playing" -
Steam builds only, the Discord desktop app must be running, and Discord's activity privacy setting.

**4.4 Repo docs**: `Assets/Code/Specifics/CLAUDE.md` - the `Specifics.Steam` row lists the two
Discord files, `Specifics.Shared` row lists the throttle, rule 1's list gains
`DiscordPresence` <- `DiscordPresenceInstaller`, and a short "Discord" section (why it is Steam
specifics, no toggle and why, the shown/not-shown rules). `Services/Shared/Steam/CLAUDE.md` - the
third seam. `Services/Root/CLAUDE.md` - index line for the service. `.claude/rules/dependencies.md` -
the Discord Social SDK as an embedded package in `Packages/`, with the two local patches from
prerequisite 4 named so a version drop re-applies them. `BUILD_SPECIFICATIONS.md` - `DiscordAppId`
beside `SteamAppId`.

## Verification

- Phase 1: `run_tests`, Pinpoint mode (`Docs/TESTING.md`) over `DiscordPresenceComposerTests` and
  `DiscordUpdateThrottleTests`; refresh first and confirm the total moved. Expected: all pass.
- Phase 2: Pinpoint assemblies for `Services.Shared.Tests` and `Specifics.Shared.Tests`, and the
  Editor console clean of `CS` errors in a non-Steam profile (proves nothing in `Services` names a
  Steam type).
- Phase 3: 3.3's compile check, zero errors.
- Phase 4: `LocalizationKeyFormatTests` pass; the `localization-sync` audit reports the six keys in
  all three locales.
- By hand (the author):
  1. Build `WIN_STEAM_Release`, Discord desktop running. Menu -> profile shows "Playing Bullet Hero /
     In the menu" with the logo and an elapsed timer.
  2. Play a Workshop level -> its name, authors, "Workshop page" and "Join our Discord" buttons;
     the Workshop button opens the item. Restart a few times -> timer keeps counting, no flicker.
  3. Play a local level -> "Playing a custom level", no name anywhere.
  4. Editor, then Play from the editor -> "Making a level" both times.
  5. Switch language -> presence text follows within ~4 s.
  6. Quit -> presence disappears. Start with Discord closed -> one warning in `Player.log`, game fine.
  7. Build `ANDROID_GOOGLEPLAY` (or any non-Steam profile): the build report lists no Discord
     binary and no Discord assembly.

## Out of scope

- An in-game on/off toggle (would be a `UserSettings` generation bump; Discord's own setting covers it).
- Account linking, friends, lobbies, invites, voice, messaging - everything needing `Client.Connect`.
- Discord in non-Steam builds, including Android (the SDK supports unauthenticated presence there
  since 1.10; a separate decision).
- Workshop preview images as the presence picture (needs the preview URL plumbed from the Steam query).
- Pause, death count, progress percent in the presence.
- Anything on the Discord server side: bots, a Workshop feed, release webhooks, Linked Roles.
- Discord Activities (the game embedded in Discord) - see `Docs/Issues/WEBGL_ANALYSIS.md`.

## Execution notes (2026-10-03)

Executed in full. What differed from the text above, and why:

- **The SDK sits in `Assets/Plugins/com.discord.partnersdk`, not `Packages/`** - the author dropped it
  there (Social SDK 1.10.19337). Its `Editor/DiscordPluginSelector` hard-codes the `Packages/` path,
  so in `Assets/` it did nothing and left every native plugin disabled; it was deleted, and the
  plugin importers were set by hand. The download (~1.1 GB: Debug builds, iOS, Android, Krisp voice
  models, `.dbg` symbols) was trimmed to the three Release desktop libraries (~50 MB). Krisp is loaded
  dynamically by the SDK, not linked, so removing it costs nothing outside voice. The three patches are
  recorded in `.claude/rules/dependencies.md`.
- **Prerequisites 4-6 were done by the executor**, with the author's permission: `BH_BUILD_STEAM` on
  `Discord.Sdk.asmdef` and on the three plugin importers (Standalone only, Editor on), the
  `External/Discord.Sdk` AssemblyBuilder asset as a private parent of `Specifics.Steam`, and
  `_discordAppId: 1555633202054570024` on the three `*_STEAM` specs. Rebuilding `Specifics.Steam` from
  its builder also added `Unity.Profiling.Core`, which the builder already inherits and the
  hand-maintained asmdef had lagged behind on.
- **Step 3.3's throwaway csproj was not needed**: the author switched the Editor to the Steam
  profile, so `Specifics.Steam` and `Discord.Sdk` compiled in the Editor itself, with an empty console.
- **Step 4.2 found the Discord section already written** (policy 1.2, author's commit), saying
  "desktop builds". Corrected to the Steam builds and extended with the naming rules; policy 1.3.
- **Discord shows a button only to OTHER users** - your own profile never shows your buttons, so
  manual step 2 needs a second account.

Tests: the two new fixtures 18/18; `Services.Root.Tests`, `Services.Shared.Tests`,
`Specifics.Shared.Tests`, `Shared.Tests` without `5_extreme` 2207/2207. Localization import:
3 files, 18 entries added (6 keys x 3 locales), 0 changed. The manual checks above are the author's.
