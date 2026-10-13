# Licensing strategy

How Bullet Hero stays legal on every channel it ships through, and why the model looks the way it
does. `DocsPublic/en/notes/ugc-licensing-policy.md` is the rule book handed to level
authors; this is the operator-side document - what the game, the servers and the store builds have
to do so that rule book means anything.

Written against the game as it actually is: **free everywhere, no monetisation of any kind, partly
open source.** That single fact removes most of the hard problems, and several decisions below only
hold while it stays true.

## 1. What the game is, legally

- **No money changes hands.** No purchase, no ads, no IAP, no paid workshop, no donations tied to
  content. Bullet Hero is therefore not a commercial user of anything it hosts.
- **Levels are CC BY-NC**, and the NonCommercial clause is satisfied for the platform itself
  because the platform is non-commercial. A level author licensing their work CC BY-NC already
  grants everyone - the official server included - the right to redistribute it non-commercially,
  and CC 4.0 licenses every downstream recipient directly from the author, so the chain
  author → server → player needs no additional grant.
- **What still needs a Terms of Service** is everything CC does not cover: the author asserting they
  hold the rights they claim, the operator's right to moderate and remove, the right to show a
  level's name/logo in listings and promotion, and the disclaimer of liability. That is a one-page
  service agreement, not a licensing construct.
- **The game client is proprietary** (`LICENSE`, repository root) and is meant to be opened later
  under Apache-2.0, without leaving any storefront - which is what rules copyleft out and what makes
  the relicensing grant on contributions load-bearing today. `LICENSING-CLIENT.md` is that decision;
  "partly open source" above means the SDK, not the client.
- **The SDK is MIT** (`Assets/Plugins/BH.SDK/LICENSE`), and so are the server tools. Anything
  that ends up inside an iOS build must stay MIT/Apache-shaped: GPL-family code cannot be
  redistributed through the App Store without colliding with Apple's own terms. This is why
  GPL/AGPL/LGPL are absent from the standard publish profile's allow-list even though they are
  perfectly reasonable licenses for a text or data resource.

## 2. The boundary: local use versus publishing

**Nothing is ever checked, blocked or refused on a level that stays on the player's own device.**
A level a player made for themselves, with whatever files they own, is nobody else's business, and
the editor imposes no licensing conditions on it.

Everything in this document applies at exactly one moment: **when a level is offered to a service.**
That is the only boundary, and it is expressed in code as `PublishProfile` + `PublishReadinessAnalyzer`
(`Assets/Plugins/BH.SDK/Publishing/`), never as validation on load or on save.

| Channel | Who operates it | Policy |
|---|---|---|
| Local files | the player | none - `PublishProfile.CreateOpen()` |
| Steam Workshop | Valve hosts, we grade | client gate + our own post-moderation |
| OWS (official server) | us | `CreateStandard()`, operator-configurable |
| NOWS (community servers) | third parties | their own profile; absent from store builds |
| Store builds (Play/App Store) | us, under store rules | `CreateStrict()` |

## 3. Policy as data, not as code

The central design decision. Every service asks the same handful of questions and answers them
differently, and those answers change over the years while the code does not. So a policy is a
**file**: `PublishProfile`, a serialized SDK model with its own `[ModelGeneration]`.

```
PublishProfile
  AllowedLicenses      which typical licenses this service accepts
  AllowedUriTypes      how resources may be fetched
  AllowUnknownLicense  may a record say nothing about its terms
  AllowPermissionInstead   may a rights holder's permission carry a refused license
  RequireResourceMeta  every user resource needs a record
  RequireResourceUrl / RequireAttribution / RequireAgeRating
  RequireLevelAuthors / RequireHashes
  Sources              the trusted-site roster
  UnknownSourceTrust   what an unrostered site counts as
```

Consequences that matter:

- **Which licenses are acceptable is a property of the service, not of the license.** CC BY-SA is
  fine for a server that does not mind ShareAlike propagating and refused by one that publishes
  everything as CC BY-NC. A table baked into the SDK would state one operator's opinion as if it
  were a fact. Whether a level's license fits the licenses of the tracks it syncs is the opposite
  case - a fact of the license texts, the same for every service - so `LicenseTerms` grades it
  everywhere (`Assets/Plugins/BH.SDK/Docs/PUBLISHING.md`, "License compatibility").
- **Adding Google Play is shipping a stricter file**, not rewriting an analyzer. This is the whole
  reason the work is being done before publishing opens rather than after it.
- **OWS ships open source with its profile in config**, so an operator can run a stricter or looser
  server without forking anything. The SDK is the shared language: client and server run the same
  analyzer over the same models and reach the same verdict.

## 4. Three verdicts, two enforcers

`PublishReadinessAnalyzer` returns a report whose findings carry `RuleGroup`:

- **Error** - the service refuses. The client blocks the upload before it starts.
- **Warning** - publishable, but a person has to look. The server queues it for moderation.
- **Advice** - noted, gates nothing.

That split is what lets one implementation serve both **automatic moderation on the client** and
**manual moderation on the server**, with no second rule set to keep in sync. A client with no
network can still grade a level correctly, because the profile it was built with travels with it.

The report also carries `LevelInspected`. `metadata.json` is a separate serialization root
specifically so a catalogue can grade thousands of levels without opening one of them, and that
cheap pass covers most of the policy - but two findings need `level.json`: a resource that has no
metadata record at all, and where a resource is fetched from. A meta-only report that comes back
clean therefore means "nothing wrong in what was read", never "ready to publish", and `IsReady` is
false unless the level file was actually inspected.

## 5. Trusted sources

The site list `DocsPublic/en/notes/ugc-licensing-policy.md` writes out in prose exists as data:
`TrustedSourceCatalog` (`Publishing/`), a roster of sites graded by `SourceTrust`:

| Grade | Meaning | Outcome |
|---|---|---|
| `Approved` | everything there is publishable | publish |
| `PartiallyApproved` | site's own terms, generally fine | review |
| `RequiresLicenseCheck` | every license exists there, stated per upload | review |
| `RequiresResourceCheck` | terms depend on the work or the uploader's plan | review |
| `NotAllowed` | nothing from here, whatever the record claims | refuse |
| `Unknown` | no roster entry - the profile decides | usually review |

Matching is by **host**, subdomains included, from whatever URL the author typed (a bare
`freesound.org/...` with no scheme still matches).

Streaming platforms - YouTube, SoundCloud, Spotify - are listed explicitly as `NotAllowed` rather
than left out. An absent site grades as "somebody should look at this", which is far too mild for
the single most common way a level becomes unpublishable. Naming them turns a moderation-queue item
into an immediate, self-explanatory refusal at the moment the URL is typed.

The shipped roster is a **starting point**. Sites change their terms; every operator is expected to
override it in their own profile, and nothing downstream may assume a particular entry exists.

## 6. Two ways a resource qualifies

Unchanged from the policy document, now enforceable:

- **Option A - an acceptable license.** The resource's own terms already permit the kind of public
  non-commercial redistribution a CC BY-NC level implies. Checked against the profile's allow-list.
- **Option B - the rights holder's permission.** Stored as `PermissionGrant` on the resource's
  record: who granted it, `PermissionScope` (this level / this author's levels / any level), when it
  was granted, when it lapses, and the proof (a public URL, or the quoted wording of a private
  exchange).

A permission never makes a refused license silently acceptable - it turns the refusal into a
**review**. The proof exists to be opened by somebody; a grant with no scope or no evidence is
reported as incomplete, and one that has lapsed carries nothing at all.

## 7. Identity of the bytes

`ResourceMeta.ResourceHashes` records the content hashes of the files behind a resource
(`sha256:...`, plural because one resource can be several files). A takedown names a work, and
answering it means finding every level carrying that work - by name that is a guess, by hash it is a
lookup. Required by the strict profile, optional elsewhere, and worth filling in from day one
regardless: it is the difference between answering a complaint in an hour and auditing a catalogue
by hand.

## 8. Unspecified means unknown

`ResourceMeta.ResourceLicense` defaults to `NoSpecifiedLicense`. It used to default to CC BY-NC,
which made an unfilled record state, on the author's behalf, something they never checked - about a
work that is usually someone else's. A level wrongly labelled that way is indistinguishable from one
that genuinely is, and no later pass can separate them. The correct outcome for an unfilled record
is that the service refuses it, and that is now what happens.

Same reasoning as `AgeRating.Unrated = 0` and `PermissionScope.Undefined = 0`: the zero value means
"nothing was declared", never "everything is permitted".

`NoSpecifiedLicense` can additionally name where the file came from, via `NoLicenseSourceType`
(`Undefined` / `YouTube` / `SoundCloud` / `Spotify`). Those used to be `NoLicense_SourcedFrom_*`
values inside `TypicalLicenseType`, which made "terms unknown" expressible twice - and the two
spellings graded differently, one as unspecified and one as a refused license. A platform is not a
license: it issues nothing to anyone, so what it belongs to is the record that says there are no
terms. Naming it changes no verdict; it only tells a moderator which conversation to have. A site
whose terms merely need reading is a `TrustedSource` roster entry instead, since that list is
operator-owned data rather than numbers frozen into the wire format.

## 9. Channels

### Steam (alpha, first)

Workshop is the only channel where the current model - a level is a folder of arbitrary files -
survives unchanged, and the established games of the genre that ship levels through it are the
proof. What has to be true anyway:

- **Client gate.** The upload button runs the analyzer and refuses on errors. This is the primary
  enforcement point, because it is the only one that exists before a server does.
- **No pre-moderation exists on Valve's side.** An item is public the moment it is uploaded; there
  is no hold-for-review hook and no webhook. So:
- **Post-moderation** by crawling the Steam Web API with a publisher key
  (`IPublishedFileService/QueryFiles`) and re-running the same analyzer server-side.
- **A client-side blocklist** is the actual lever: we cannot delete someone's Workshop item, but the
  game decides what it loads. Valve's own moderation tools and DMCA handle the rest.
- **Workshop is not a trusted source.** A level arriving from Workshop is graded by the same code as
  one arriving from OWS.

### OWS (official server, ~6 months in)

Open source, ships with `CreateStandard()` in config, and runs the SDK so client and server agree by
construction. Adds what no client can do: moderation queue fed by `Warning` findings, report/block,
takedown handling by hash, and the account/ToS layer.

### Google Play

The UGC policy requires all of: moderation of content visible to others, in-app reporting of content
and users, blocking, an accepted EULA before publishing, and removal on complaint. Beyond that:
IARC questionnaire answered honestly about unmoderated UGC, Data safety form, and no arbitrary
network fetches driven by user content - which is why `CreateStrict()` drops `DirectUrl`.

**NOWS is compiled out of store builds**, not hidden behind a flag: the store looks at what the
binary can do, not at which buttons are visible. The full build with NOWS support is distributed
from GitHub Releases and the project's own site, under its own `applicationId` so both can coexist,
and its EULA states plainly that community servers are third-party services we neither control nor
moderate.

### App Store (last)

Guideline 1.2 demands the same four things Google does - filtering, reporting with a timely
response, blocking, and published developer contact details - and enforces them harder, with 5.2
(intellectual property) close behind. Sideloading is not a realistic escape hatch: outside the EU it
does not exist, and inside it the alternative-distribution path is not worth it for a project this
size. iOS therefore gets the strict build permanently, which is also why it goes last: everything it
needs is already built for Play.

## 10. Status - what is done and what is left

The running answer to "what is still left on licensing". Keep it current; the work list with the
reasoning behind each item is `LICENSING_ENFORCEMENT_PLAN.md`.

### Done

The whole SDK-side model and the check that uses it: unspecified-by-default resource licensing,
`PermissionGrant` (Option B, with scope/expiry/proof), content hashes, `NoLicenseSourceType` on
`NoSpecifiedLicense`, `PublishProfile` with its four presets, the `TrustedSource` roster, size
limits (per resource / per data file / per level, `PublishPayload` carrying the measurements), and
`PublishReadinessAnalyzer` with its meta-only and full passes - plus tests for all of it.

**Hashing at import** (Stage 1's second item) is done too: `ContentHashUtils` (SHA-256, stored as
`"sha256:<hex>"`), `ResourceMetaSync` in `GameEditor` - which creates the resource's licensing
record as it is imported, since that is the only moment the bytes exist to be digested - and the
three `OpLevelAdd*Resource` operations recording it undoably. Deleting a resource deliberately
leaves its record: the record holds paperwork a human typed, and an orphaned one is only advice.

### Stage 1 - before publishing opens (the update after 1.0.0)

This is the stage that writes **data**, and data written once levels are published cannot be repaired later by
changing code. That is what makes it first rather than merely next.

- **Editor UI for the new fields.** `ResourceMetaEditorView` knows nothing about
  `ResourcePermissions` or `ResourceHashes` yet: it needs the grant list (grantor through the
  existing author widget, scope dropdown, dates, proof URL and text) and read-only hashes with a copy
  button. Plus `OpMetaResourcePermissionAdd`/`Remove`/`Update` and `OpMetaResourceHashes` shaped like
  `OpMetaLevelLicense` so undo works, with tests in `GameEditor/Tests`.
- ~~Hash on import~~ - done, see above. Still open within it: **Reimport does not re-hash** (it
  bypasses the operation buffer, so an undoable update needs the operations above), and a
  `DirectUrl` resource gets no digest at all.
- **Publish gate in the editor.** A panel that runs `PublishReadinessAnalyzer` against a chosen
  profile and lists errors and reviews with jump-to-resource; the same call blocks the upload button.
- **Age rating required from day one.** Follows from the gate: the Workshop flow must use a profile
  with `RequireAgeRating`, or the catalogue fills with `Unrated` levels whose authors have moved on.
- **Permission request template** reachable from the editor - a button beside the grant list that
  copies the template from `DocsPublic/en/notes/ugc-licensing-policy.md` with the resource name filled in.

### Stage 2 - with OWS

Server-side check with the same analyzer (`HasErrors` rejects, `NeedsManualReview` queues), the
moderation queue itself, takedown lookup by hash, and report/block. The last one is built here rather
than later so both store submissions inherit it.

### Stage 3 - Google Play

`CreateStrict()` as the store build's profile, the `BH_ALLOW_NOWS` define with NOWS compiled out of
the binary, a separate `applicationId` for the full build distributed from GitHub, a catalogue served
from moderated levels only, and the IARC questionnaire / Data safety form / EULA gate.

### Stage 4 - App Store

Guideline 1.2 is satisfied by what Stage 2 builds plus published contact details. The one thing to
re-check at submission: no GPL-family code anywhere in the build, including whatever a level might
carry as a text or bytes resource.

### Outside the stages

- **Curated resource library** - the GD Music Library equivalent. What makes a mobile catalogue
  possible, and the reason levels built on it port between channels unchanged.
- **In-build credits** for the game's own third-party assets (Icons8 icons, the Figma UI concepts).
  The `CREDITS.md` files live under `Assets/Art/` and never reach a player. It is also
  item 5 of `LICENSING-CLIENT.md`'s run-up table - the same work satisfies both.
- **`THIRD-PARTY-NOTICES.md`**, `LICENSE-ASSETS` and `TRADEMARK.md` - required for a store release
  and again for opening the client; see `LICENSING-CLIENT.md` §4.
- **ToS/EULA text, DMCA contact, and the moderation SLA** that Apple's "timely" implies. Text, not
  code.
