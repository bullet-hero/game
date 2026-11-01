---
paths:
  - "Packages/manifest.json"
  - "Packages/packages-lock.json"
  - "Assets/packages.config"
  - ".gitmodules"
  - "**/*.asmdef"
---

# Third-party and vendored code

What this project takes from elsewhere, and under which of four arrangements. **A new dependency is
the author's call, never added on an agent's own initiative** - propose it, say which of the four
arrangements it would take, and wait.

## Git submodules

See `.gitmodules`. All separate repos, all owned by the same author:

- `Assets/Plugins/BH.SDK`
- `Assets/Plugins/UnityIntervalTree`
- `Assets/Plugins/UnityCollisionDetection2D`
- `DocsPublic` - the public docs (root `AGENTS.md`, Project overview)
- `BH.MCP` - the MCP server ([bullet-hero/mcp](https://github.com/bullet-hero/mcp)), outside `Assets/`
  so Unity never sees it. It has a `BH.SDK` submodule of its own for its standalone build; here that
  one stays uninitialized (no `--recursive` needed), because the root `BH.MCP.host.props` points the
  server at `Assets/Plugins/BH.SDK` instead

**Changes meant to be reusable belong upstream, not as local patches.**

## Vendored plugins (not submodules)

- `Assets/Plugins/SimpleUITK` - the `RegisterView` / `RegisterViewUnmanaged` / `ViewManager` helper
  used by every scope.
- `Assets/Plugins/URPGlitch` - backs the two Glitch post-processing effects; see `GamePlayer`'s
  `PostProcessingProvider`.
- `Assets/Plugins/StandaloneFileBrowser` - native OS file picker, used by `Services.GameEditor`'s
  `FileSystemService`. **The Windows backend is rewritten and no longer vendors any DLL**: the
  bundled `Ookii.Dialogs` / `System.Windows.Forms` pair is deleted, because Unity's AOT profile
  substitutes a stub WinForms whose every member throws, so the first picker in a player died before
  drawing. Files go through `GetOpenFileName`/`GetSaveFileName` (Vista and later route them to the
  Common Item Dialog), folders through `IFileOpenDialog` + `FOS_PICKFOLDERS`, called through the
  object's own vtable so no COM support is asked of IL2CPP. `SHBrowseForFolder` - the small 90s tree -
  survives only as the fallback for a machine where that dialog cannot be created.

- `Assets/Plugins/com.discord.partnersdk` - the **Discord Social SDK** (`Discord.Sdk`), proprietary,
  downloaded from the Discord Developer Portal; used by `Specifics.Steam/Discord/` for Rich Presence
  only. It is a UPM package dropped into `Assets/`, NOT into `Packages/`, and it carries **three local
  patches that a version drop must re-apply**, or every non-Steam build ships a Discord binary:
  1. **Trimmed to three native libraries** - `x86_64/Release/discord_partner_sdk.dll`,
     `x86_64/Release/libdiscord_partner_sdk.so`, `Release/libdiscord_partner_sdk.dylib`. Gone: the
     Debug builds (half a gigabyte), iOS, Android, every Krisp voice model and library (voice only,
     loaded dynamically, never linked), the `.dbg` symbols. The download was ~1.1 GB, the vendored
     copy ~50 MB.
  2. **`Editor/` deleted** - its `DiscordPluginSelector` toggles Debug/Release plugins under a
     hard-coded `Packages/com.discord.partnersdk/` path, so here it silently did nothing, and with
     the Debug libraries gone there is nothing to toggle.
  3. **Gated on `BH_BUILD_STEAM`**: `defineConstraints` in `Runtime/Discord.Sdk.asmdef` keeps the
     managed code out. The three plugin importers carry `Define Constraints` + Standalone-only
     platforms too, but Define Constraints are not trusted on a NATIVE plugin (`Services.Editor`'s
     `SteamPluginGate` header says why), so the native files are kept out the way the Steamworks
     ones are: the folder is one of `SteamPluginPolicy.PluginRoots`, which puts it under
     `SteamPluginGate` (`SetIncludeInBuildDelegate`) and `SteamPluginBuildVerifier` (sweeps the
     output of a non-Steam build, fails a Steam build missing its natives). Moving the folder
     breaks `SteamPluginPolicyTests.Catalog_FindsTheInstalledSdk`.
  Referenced through `Assets/Code/Architecture/External/Discord.Sdk.asset` (read-only builder).

## Package Manager (`Packages/manifest.json`)

VContainer (DI), UniTask, UniRx, NaughtyAttributes, UniText (`media.lightside.unitext`, via a custom
scoped registry), Addressables, `Unity.Entities` / `Entities.Graphics`, Input System, URP, VFX Graph.

## NuGet (`Assets/packages.config`, installed by NuGetForUnity into `Assets/Packages`)

- `BouncyCastle.Cryptography` 2.7.0 - OpenPGP. Pure managed, AOT/IL2CPP-safe.
- `SharpZipLib` 1.4.2 - **tar and zip**; gzip comes from the BCL.

**Both crypto/archive packages must resolve their ZERO-DEPENDENCY target folders** - netstandard2.0
for BouncyCastle, **netstandard2.1** for SharpZipLib, whose netstandard2.0 group would pull
`System.Memory` and `System.Threading.Tasks.Extensions`; the latter defines `ValueTask` a second time
and breaks the build with **`CS0433`**.

`Assets/link.xml` preserves both assemblies whole, since BouncyCastle resolves its algorithms by name
and the Android linker cannot see that.

`com.unity.sharp-zip-lib` was removed from `manifest.json` when this landed - it was never referenced.

## NuGet of the MCP server (`BH.MCP/BH.MCP.csproj`)

A fifth place packages live, outside every arrangement above: the level-editing bridge's MCP server
is a **net8 executable in its own submodule outside `Assets/`**, so Unity never imports it, and its
packages are plain `PackageReference`s restored by `dotnet` - never `packages.config`, never
`Packages/manifest.json`, never in the player. `ModelContextProtocol` 2.2.0 and `Microsoft.Extensions.Hosting` 10.0.12 were
chosen by the author on 2026-10-10; the test project adds only NUnit, as `BH.SDK.Tests` does.

- **The trim rule.** The shipped binary is published trimmed (`TrimMode=partial`, set in the project and
  switched on by `-r <rid>`). Tool classes are registered one by one with `WithTools<T>()` and must be
  non-static: `WithToolsFromAssembly()` finds nothing in a trimmed binary.
- **Do not pass `-p:PublishTrimmed` on the command line.** A command-line property is global, reaches
  `BH.SDK` (netstandard2.1) through the `ProjectReference`, and fails with `NETSDK1124`.
- The protocol and DTOs the server shares with the game are the SDK's `Agent/`; the server adds no
  second copy of any constant.

## Not integrations

No FMOD or HotReload `.csproj` is at the repo root; only `Assets/HotReload/Resources/
HotReloadSettingsObject.asset` is left, and nothing in `Assets/Code` is wired to either. Do not
assume they are active.
