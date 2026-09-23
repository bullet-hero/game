# Licensing enforcement — implementation plan

Turning `UGC-LICENSING-POLICY.md` from a document into something the game enforces, in the order
that keeps the Steam alpha, OWS and the two mobile stores from each needing their own rewrite.
Strategy and rationale live in `Docs/LICENSING-STRATEGY.md`; this file is the work list.

Date: 2026-08-08. Release context, updated 2026-09-23: 1.0.0 is out as the Steam alpha and
distributes levels through Steam Workshop; publishing - and with it Stage 1 - arrives with the next
(multiplayer/integration) update. OWS after that, Google Play after that, App Store last.

## Stage 0 — done (2026-08-08)

Shipped in this pass, all inside `Assets/Plugins/BulletHeroSDK`:

| What | Where |
|---|---|
| Unfilled resource record no longer claims CC BY-NC | `Models/Meta/ResourceMeta.cs` |
| `PermissionGrant` + `PermissionScope` (Option B, storable) | `Models/Meta/`, `Models/Enum/Meta/` |
| `ResourceMeta.ResourcePermissions` / `.ResourceHashes` | `Models/Meta/ResourceMeta.cs` |
| Caps for both, plus proof-text length | `Rules/ResourceRules.cs` |
| `PublishProfile` (`[ModelGeneration]`, three presets) | `Publishing/PublishProfile.cs` |
| `TrustedSource` / `SourceTrust` / `TrustedSourceCatalog` | `Publishing/` |
| `PublishRule` / `PublishIssue` / `PublishReadinessReport` | `Publishing/` |
| `PublishReadinessAnalyzer` (meta-only and full passes) | `Publishing/PublishReadinessAnalyzer.cs` |
| `NoLicenseSourceType` + `NoSpecifiedLicense.Source` | `Models/Enum/Meta/`, `Models/Values/` |
| `NoLicense_SourcedFrom_*` removed from `TypicalLicenseType` | `Models/Enum/Meta/TypicalLicenseType.cs` |
| Size limits + `PublishPayload` + `ByteSizeUtils` | `Publishing/`, `Utils/ByteSizeUtils.cs` |
| **Stage 1.2** — `ContentHashUtils` (SHA-256) | `Utils/ContentHashUtils.cs` |
| **Stage 1.2** — `ResourceMetaSync` + hashing in the three `OpLevelAdd*Resource` | `Assets/Code/GameEditor/` |
| **Stage 1.2** — hash on import, off the main thread | `Services/GameEditor/Services/LevelResourcesService.cs` |
| Tests | `Tests/Publishing/`, `Tests/LicenseTests.cs`, `Tests/ContentHashUtilsTests.cs`, `GameEditor/Tests/ResourceMetaSyncTests.cs` |

Timestamps on `PermissionGrant` are `DateTime`, UTC by convention with nothing able to enforce it —
`default` is the unset value, meaning "open-ended" on `ExpiresAt` and "this caller has no clock" on
the `now` an analyzer is given.

Compilation verified for `BulletHeroSDK`, `BulletHeroSDK.Tests`, `Core`, `Core.Tests` and
`Assembly-CSharp`. The NUnit suite has **not** been executed — no Unity Editor/MCP session was
available; run `BH.SDK` and `BH.Core` in the Test Runner before building on this.

Deliberately not versioned: the two new `ResourceMeta` properties are additive with defaults, so an
older `metadata.json` deserializes into empty lists. Bumping `LevelMeta` to 1.1 would demand a
migration that does nothing, and `VersionedTypeRegistry` throws when a declared step is missing.

`NoSpecifiedLicense` gaining a field is the one change here that is **not** backward compatible in
principle: a license written as an empty payload now deserializes with `Source = Undefined`, which is
correct, but the numbers 150–152 in `TypicalLicenseType` are now vacant and must never be reused —
a level written before the move would silently deserialize into whatever took their place.
`Tests/LicenseTests.cs` pins that range as empty.

## Stage 1 — before publishing opens (the update after 1.0.0)

Everything here changes DATA, and data written once levels are published cannot be fixed afterwards by editing
code. That is the whole reason this stage is first.

### 1.1 Editor UI for the new fields

`Assets/Code/Services/GameEditor/ViewsUnmanaged/ResourceMetaEditorView.cs` currently edits title,
description, url, license, sources and authors. Add:

- **Permissions** — a list of `PermissionGrant`, each with grantor (reuses the existing author
  widget), scope dropdown, granted/expires dates, proof URL and proof text.
- **Hashes** — read-only, computed on import (below), with a copy button.
- Operations: `OpMetaResourcePermissionAdd` / `Remove` / `Update`, `OpMetaResourceHashes`, following
  `OpMetaLevelLicense`'s shape so undo/redo works unchanged.

Tests: `Assets/Code/GameEditor/Tests/` — one per operation, round-trip through the operation buffer.

### 1.2 Hash on import — **done**

Adding a user-defined resource now hashes its file (SHA-256, `"sha256:<hex>"`, off the main thread)
and writes it to a `ResourceMeta` record that the same import creates if there is none. Undo removes
exactly what that import added: the whole record if it created one, only the digest if the author
already had a record there.

Two things it deliberately does not do yet:
- **Reimport does not re-hash.** It bypasses the operation buffer entirely, so an undoable hash
  update needs 1.1's operations to exist first — a re-encoded file therefore keeps its old digest
  until then.
- **A `DirectUrl` resource gets no digest**, since hashing it would mean downloading it a second
  time. Only local files (`LevelPath`, `AbsolutePath`) are read.

### 1.3 Publish gate in the editor

A "check before publishing" panel that runs `PublishReadinessAnalyzer` against a chosen profile and
lists errors/reviews with jump-to-resource. Wired into whatever the Workshop upload flow becomes;
the same call is what blocks the upload button.

Which profile the editor uses is a setting, defaulting to `CreateStandard()` — an author preparing a
level for a strict service wants to see strict findings while authoring, not at upload time.

### 1.4 Age rating required at publish, from day one

`CreateStandard()` already sets `RequireAgeRating`. What matters is that the alpha's Workshop flow
uses a profile that keeps it on, so the catalogue never accumulates `Unrated` levels whose authors
have long since moved on.

### 1.5 Author-facing copy

The permission request template already in `UGC-LICENSING-POLICY.md` should be reachable from the
editor — a button next to the permissions list that copies it with the resource name filled in.

## Stage 2 — with OWS

### 2.1 Server-side check

OWS runs the same `PublishReadinessAnalyzer` with its configured profile. `HasErrors` → reject with
the issue list; `NeedsManualReview` → accept into a moderation queue; otherwise publish. The profile
lives in the server's config file and is served to clients so an offline client grades identically.

### 2.2 Moderation queue

Backed by `PublishIssue` findings, sorted by rule. `SourceNeedsReview` and the permission findings
are the two that will dominate; both are cheap to check because the record points at the evidence.

### 2.3 Takedown by hash

Given a hash, find every level whose `ResourceMeta.ResourceHashes` contains it. This is the query
Stage 1.2 exists to make possible.

### 2.4 Report and block

Report a level, block an author. Needed by both mobile stores; building it with OWS rather than
later means the store submissions inherit it.

## Stage 3 — Google Play

- Ship `CreateStrict()` as the store build's profile.
- `BH_ALLOW_NOWS` scripting define; NOWS code compiled out of store builds entirely.
- Separate `applicationId` for the full build distributed from GitHub Releases and the site.
- Catalogue served to mobile clients contains only moderated levels.
- IARC questionnaire, Data safety form, EULA gate before first publish.

## Stage 4 — App Store

Guideline 1.2's four requirements are all satisfied by Stage 2.4 plus published contact details.
The one thing to re-check at submission time: no GPL-family code anywhere in the build, including
anything a level could carry as a text or bytes resource — which the strict profile already refuses.

## Settled: platforms are not licenses

`TypicalLicenseType` used to carry `YT = 150` (later `NoLicense_SourcedFrom_YouTube`, joined by
SoundCloud and Spotify). The Standard YouTube License is a grant from an uploader *to YouTube*; it
confers nothing on a third party who downloads the audio and ships it inside a level, so a record
marked that way stated a permission that did not exist — while sitting in the same dropdown as CC0
and MIT, where it read as one of the acceptable answers.

Resolved in Stage 0 by moving the platforms to `NoLicenseSourceType` on `NoSpecifiedLicense`:

- **One state, one spelling.** "Terms unknown" was expressible twice, and the two graded differently
  — `NoSpecifiedLicense` produced `ResourceLicenseUnspecified` while `TypicalLicense(NoLicense_*)`
  produced `ResourceLicenseNotAllowed`. Now there is one type and one finding.
- **The origin lives with the statement that there are no terms**, where it changes no verdict and
  only tells a moderator which conversation to have.
- **The list stays short and slow-moving.** A site whose terms merely need reading is a
  `TrustedSource` roster entry — operator-owned data, editable without touching the format —
  whereas an enum value is a number frozen into every file that ever used it.

The same reasoning retired the commented-out `NCS`/`SoundBible`/`DL_Sounds` entries: those were
sources, not licenses, and must not be reintroduced. **150–152 are now vacant and must never be
reused** — a level written before the move would deserialize into whatever took their place.
`Tests/LicenseTests.cs` fails if anything lands there.
