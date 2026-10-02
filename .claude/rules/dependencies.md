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
the author's call, never added on Claude's own initiative** - propose it, say which of the four
arrangements it would take, and wait.

## Git submodules

See `.gitmodules`. All separate repos, all owned by the same author:

- `Assets/Plugins/BH.SDK`
- `Assets/Plugins/UnityIntervalTree`
- `Assets/Plugins/UnityCollisionDetection2D`
- `DocsPublic` - the public docs (root `CLAUDE.md`, Project overview)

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

## Not integrations

No FMOD or HotReload `.csproj` is at the repo root; only `Assets/HotReload/Resources/
HotReloadSettingsObject.asset` is left, and nothing in `Assets/Code` is wired to either. Do not
assume they are active.
