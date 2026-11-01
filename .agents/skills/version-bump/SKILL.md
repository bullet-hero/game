---
name: version-bump
description: Use when the author asks to bump, raise, tag or release gv (client), sv (SDK) or mg (model format generation), asks which version the game is on, or asks whether a change needs a version bump.
---

# Raising a version

**Three numbers are raised deliberately, and `Docs/VERSION-BUMP.md` is the procedure for each** -
which files to touch, in order, and how to know it worked. **Read it before raising any of them.**
The steps are not guessable: the Android version code moves with every `gv` and is separate from it,
`sv` lives in three files that cannot see each other, and an `mg` bump behaves differently for a
nested domain than for a root one.

## Unity tool adapter

Use the connected Unity MCP operation named `execute_code` for the narrowly authorized version
settings call below. Discover the exposed tool name and confirm the connected project before use;
the operation name is not a client-specific invocation. If unavailable, report the concrete action
for the author to perform. Do not substitute a file edit behind the live Editor.

## Which axis

- **`gv X.Y.Z`** - the client. `bundleVersion` / `Application.version`. Tagged `gv<X.Y.Z>` on the
  commit where each value first appeared; `git tag -l "gv*"` lists the ones that exist.

  **Set both through `unity-mcp`'s `execute_code`** - the author has granted standing permission
  for that one call, so it is not something to ask about; hand-editing the asset behind a live
  Editor is what gets overwritten.

  **`PlayerSettings.Android.bundleVersionCode` goes up by one in the SAME edit, every time, whether
  or not an Android build is planned.** It is one strictly increasing integer shared by every Android
  channel, a number already uploaded can never be reused, and deciding per release is how it gets
  forgotten.

- **`sv X.Y.Z`** - `BH.SDK` as a library. Semver over its public API, for the site, the server, tools
  and modders. Started at 0.5.5 by duplicating `gv` once; free to diverge.

- **`mg N`** - the model format's generation, ONE integer per domain, `[ModelGeneration]` on each
  aggregate root. **Since 1.0.0 every model change raises it**, taking `ModelGenerations.Current + 1`
  from the one global counter, with a snapshot and a migrator - see `Docs/AgentRules/sdk-format.md` and
  `Docs/VERSION-BUMP.md`, "After release". It stayed at 1 through the release itself.

## What each axis MEANS

As opposed to how to raise it: `Assets/Plugins/BH.SDK/Docs/VERSIONING.md` - including the
three other numbers here that look like versions and are not (`LevelMeta.LevelVersion`,
`BlobFormat.Generation`, `ReflexRingKey.LevelVersion`), and why a nested domain at another generation
is refused rather than migrated.

## Where it surfaces

The game shows all three on one line in Settings (`gv 0.6.1, sv 0.6.1, mg 1`; clicking copies it).
`BH.Shared.Utils.VersionText` is the only place that formats it - check there after a bump.

**The public docs state the current versions too, and a bump is not finished until they say the new
one.** Every page that states what the game IS now renders it from ONE file: `DocsPublic/values.yaml`,
keys `version.gv` and `version.sv` (quoted strings) and `version.mg` (a number - write
`ModelGenerations.Current`, not the old one). Change those three lines and every page in every
language follows; the site fills `{{v:version.*}}` in at build time.

Grep `DocsPublic/` for the old number afterwards anyway: a page that typed the current version in
instead of using the placeholder is a page to fix (make it a placeholder, not a new literal). Lines
that name a version as a milestone ("after `gv 1.0.0`"), recorded output ("recorded with SDK 1.0.0")
or a style example stay.

## A beta is stage 1 alone

`gv X.Y.ZbN` / `sv X.Y.ZbN` (`1.1.0b1`, `1.1.0b2`, then `1.1.0`) - a build of the next version for
testers, almost always a Steam beta branch. Bump only: `bundleVersionCode` still +1, but no
changelog of any kind, no `DocsPublic` version lines, no tags (an `sv*` tag would publish it to
NuGet). A beta does NOT close `ModelGenerations.Current` - testers are treated like developers and
their files carry no guarantee; only a release closes a generation.
`Docs/VERSION-BUMP.md`, "A beta" - including why the csproj rewrites the string and why an App Store
build of a beta takes plain `X.Y.Z`.

## A release is five stages

Bump, texts, commit, tags, push - `Docs/VERSION-BUMP.md`, "A release: five stages". The agent does the
bump (1), writes the texts through the `changelog` skill (2) and sets the tags (4); the commit (3) and
the push (5) are the author's (root `AGENTS.md`, Rule 2).

So after stage 2, report the files changed and stop. When the author says the commit is in, set
`sv<X.Y.Z>` in `Assets/Plugins/BH.SDK` (only if `sv` moved) and `gv<X.Y.Z>` in the main repo, each on
the commit where its value first appears - and never push either one. Pushing an `sv*` tag publishes
the SDK to NuGet and GitHub.
