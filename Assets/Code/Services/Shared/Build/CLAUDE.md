# CLAUDE.md — Assets/Code/Services/Shared/Build

Read `Assets/Code/Services/Shared/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


- **`Build/`** — WHICH build this is and what that build carries: `GamePlatform`/
  `GameDistributionChannel` (the two axes of `BUILD_CLIENT.md`), `BuildSpecifications` (the one `#if`
  block reading the `BH_BUILD_*` symbols a Build Profile sets), `BuildSpec` (one asset per
  platform-channel pair, in `Assets/Settings/Build Specs/`), its `BuildSpecText`/`BuildSpecAssetEntry`
  rows, `LevelSourceAsset`/`LevelSourceKind` (extra read-only places this build reads levels from),
  `CommunityLinkAsset`/`CommunityKeys`, and `BuildSpecService`. The service is one of the FEW
  types here registered in `RootScope` rather than per screen — a build has exactly one spec, and two
  screens disagreeing about it would be a defect. It VALIDATES rather than resolves: which spec ships
  is decided before the game runs, since `RootScope` holds a single reference that
  `Services.Editor`'s `BuildSpecSceneProcessor` rewrites at build time — that single reference IS how
  the other eleven specs stay out of the build. Its second constructor takes the pair explicitly and
  exists for the tests alone: a scripting symbol cannot be varied inside a test run. See root
  CLAUDE.md, "Build specifications".
