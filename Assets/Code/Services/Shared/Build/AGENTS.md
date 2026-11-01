# AGENTS.md - Assets/Code/Services/Shared/Build

Read `Assets/Code/Services/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


- **`Build/`** - WHICH build this is and what that build carries: `GamePlatform`/
  `GameDistributionChannel` (the two axes of `BUILD_CLIENT.md`), `BuildSpecifications` (the one `#if`
  block reading the `BH_BUILD_*` symbols a Build Profile sets), `BuildSpec` (one asset per
  platform-channel pair, in `Assets/Settings/Build Specs/`), its `BuildSpecText`/`BuildSpecAssetEntry`
  rows, `LevelSourceAsset`/`LevelSourceKind` (extra read-only places this build reads levels from),
  `CommunityLinkAsset`/`CommunityKeys`, and `BuildSpecService`. The service is one of the FEW
  types here registered in `RootScope` rather than per screen - a build has exactly one spec, and two
  screens disagreeing about it would be a defect. It VALIDATES rather than resolves: which spec ships
  is decided before the game runs, since `RootScope` holds a single reference that
  `Services.Editor`'s `BuildSpecSceneProcessor` rewrites at build time - that single reference IS how
  the other eleven specs stay out of the build. Its second constructor takes the pair explicitly and
  exists for the tests alone: a scripting symbol cannot be varied inside a test run. See
  `Docs/Architecture/BUILD_SPECIFICATIONS.md`.
  **`BuildTypeText` names the build in three words** - platform, channel, `Debug`/`Release` - and
  `BuildSpecService.BuildType` is what carries it, off the SPECIFICATIONS rather than off the spec
  asset: the asset is what a build was handed, the two properties are what it IS, and a mismatch
  between them is the misassembly the service already reports. It is never translated (these are
  enum members and a variant name, not UI copy) and the variant arrives as a bool, since
  `BuildProfileVariant` is Editor-only by design and this prints the answer rather than branching on
  it - `DebugUtils.IsDebug` is that answer, `Debug` in the Editor included. Both places that show a
  version line take it (`Shared`'s `VersionText.Current`): the settings screen's label and the first
  line of every session's log.
  **A community link may open a different page per language** - `CommunityLinkAsset._localizedUrls`
  (`en`/`ru` → address), with `_url` as the fallback, read through `UrlFor(LocalizationService.Current)`
  by `Services.GameEditor`'s `CommunityView`. It exists for `CommunityLink_docs` (`/en/docs`,
  `/ru/docs`, `/zh/docs`, `/zh-Hant/docs`, `/ja/docs`, `/ko/docs`, `/es/docs`, `/pt/docs`), which every spec lists. The match is EXACT, so a
  following-the-device `zh-Hans` needs its own row beside `zh`; `CommunityLinkUrlTests` pins both
  the lookup and that no spec drops it. A different SITE per channel is still a different asset, not a localized url.
