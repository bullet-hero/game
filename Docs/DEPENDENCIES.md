# Third-party and vendored code

What this project takes from elsewhere, and under which of four arrangements.

## Git submodules

See `.gitmodules`. All separate repos, all owned by the same author:

- `Assets/Plugins/BulletHeroSDK`
- `Assets/Plugins/UnityIntervalTree`
- `Assets/Plugins/UnityCollisionDetection2D`

**Changes meant to be reusable belong upstream, not as local patches.**

## Vendored plugins (not submodules)

- `Assets/Plugins/SimpleUITK` — the `RegisterView` / `RegisterViewUnmanaged` / `ViewManager` helper
  used by every scope.
- `Assets/Plugins/URPGlitch` — backs the two Glitch post-processing effects; see `GamePlayer`'s
  `PostProcessingProvider`.
- `Assets/Plugins/StandaloneFileBrowser` — native OS file picker, used by `Services.GameEditor`'s
  `FileSystemService`.

## Package Manager (`Packages/manifest.json`)

VContainer (DI), UniTask, UniRx, NaughtyAttributes, UniText (`media.lightside.unitext`, via a custom
scoped registry), Addressables, `Unity.Entities` / `Entities.Graphics`, Input System, URP, VFX Graph.

## NuGet (`Assets/packages.config`, installed by NuGetForUnity into `Assets/Packages`)

- `Newtonsoft.Json.Bson` — the SDK's BSON half.
- `BouncyCastle.Cryptography` 2.7.0 — OpenPGP. Pure managed, AOT/IL2CPP-safe.
- `SharpZipLib` 1.4.2 — tar; gzip comes from the BCL.

**Both crypto/archive packages must resolve their ZERO-DEPENDENCY target folders** — netstandard2.0
for BouncyCastle, **netstandard2.1** for SharpZipLib, whose netstandard2.0 group would pull
`System.Memory` and `System.Threading.Tasks.Extensions`; the latter defines `ValueTask` a second time
and breaks the build with **`CS0433`**.

`Assets/link.xml` preserves both assemblies whole, since BouncyCastle resolves its algorithms by name
and the Android linker cannot see that.

`com.unity.sharp-zip-lib` was removed from `manifest.json` when this landed — it was never referenced.

## Not integrations

FMOD and HotReload `.csproj` files exist at the repo root but are **not** currently wired into
`Assets/Code`. Do not assume they are active.
