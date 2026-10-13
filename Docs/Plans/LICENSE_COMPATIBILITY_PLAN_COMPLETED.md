# License compatibility - a level's license against its resources' licenses

## Goal

`PublishReadinessAnalyzer` checks that a level's own license is compatible with the licenses of the
audio it carries (NoDerivatives, ShareAlike, NonCommercial), and the builtin level `new-zero-demo`
records its track's real license and the artist's permission so that it passes that check.

## Context

Today every license is graded **alone**: the level's against `PublishProfile.AllowedLicenses`, each
resource's against the same list (`AnalyzeResourceLicense`). Nothing relates the two, so a level can
be CC BY-NC while its track is CC BY-SA (which demands the level be CC BY-SA) or CC BY-ND (which
forbids the level from existing in public at all), and the analyzer says nothing on a profile that
accepts those licenses (`CreateWorkshop`, any operator's own profile).

The legal facts the check rests on, read from the CC legal codes:

- **Music synced to moving images is always an adaptation.** CC 4.0 s.1(a): "where the Licensed
  Material is a musical work, performance, or sound recording, Adapted Material is always produced
  where the Licensed Material is synched in timed relation with a moving image". CC 3.0 s.1(a) says
  the same of "synching". A rhythm level is exactly that, so every audio resource is adapted.
- **ND forbids sharing an adaptation** (4.0 s.2(a)(1)(B); 3.0 s.3). An ND track in a published
  level is a breach unless the rights holder grants more.
- **SA fixes the adapter's license** (4.0 s.3(b)(1): same License Elements, this version or later;
  3.0 s.4(b): same License Elements, this version or a later one). So:
  `CC_BY_SA_4_0` → level `CC_BY_SA_4_0`; `CC_BY_SA_3_0` → `CC_BY_SA_3_0` or `CC_BY_SA_4_0`;
  `CC_BY_NC_SA_4_0` → `CC_BY_NC_SA_4_0`; `CC_BY_NC_SA_3_0` → `CC_BY_NC_SA_3_0` or
  `CC_BY_NC_SA_4_0`. Two SA tracks whose target sets do not intersect cannot share a level.
- **NC without SA does not bind the adapter's license**, but the level as a whole is still
  non-commercial; a level that advertises commercial use is misleading, not in breach. Advice only.
- **An image or other non-audio resource placed unmodified is a collection, not an adaptation**, and
  the analyzer cannot tell whether it was modified. Non-audio resources are out of this check.

This is **not** the "rights table" `Assets/Plugins/BH.SDK/Docs/PUBLISHING.md` refuses to build. That
bullet is about *acceptability*, which stays a property of the service and lives only in the
profile. Compatibility between two licenses is a fact of their texts, the same for every service, so
it is SDK code. Step 6 rewrites that bullet so the two are not confused again.

**Permission wins.** A resource with an active `PermissionGrant` (`ResourceMeta.TryGetActivePermission`)
gets no compatibility finding: the grant is the rights holder's own terms, and the existing
`AnalyzePermissions` / `AnalyzeResourceLicense` path already turns it into a review by a person.

**Severity** follows the existing "a tolerant service asks rather than refuses" split:

| Profile | `AllowedLicenses` | `AllowUnknownLicense` | Compatibility findings |
|---|---|---|---|
| `CreateOpen()` | empty | - | none (local use is nobody's business, LICENSING-STRATEGY s.2) |
| `CreateWorkshop()` | listed | true | `Warning` |
| `CreateStandard()`, `CreateStrict()` | listed | false | `Error` |

`LevelLicenseOmitsNonCommercial` is `Advice` on every non-open profile.

This replaces the Workshop's "ND is accepted knowingly, a takedown answers it" with a warning. That
note itself said "revisit with the licensing policy"; this is the revisit.

**No format change.** `PublishRule` and `PublishIssue` are never serialized (a report is built in
memory and shown), and the new `LicenseElements` enum is not a model. Rule 11 does not apply. Check
step 1 below anyway before writing anything.

### The builtin level, as audited on 2026-10-14

`Assets/StreamingAssets/levels/new-zero-demo/metadata.json`:

- Level license `103` = `CC_BY_NC_4_0`. Matches the public UGC policy (every user level is CC BY-NC).
  **Keep it.**
- Track "1up Muncher" by Dunderpatrullen, `license_type` `105` = `CC_BY_ND_4_0`. **Wrong version**:
  https://www.newgrounds.com/audio/listen/827441 states CC BY-ND **3.0** (`CC_BY_ND_3_0` = `111`).
- Under ND alone the level is a breach (synced = adaptation). What makes it legal is the artist's
  public statement on the same page, which is Option B of the UGC policy:
  > Feel free to use our music for FREE in your non-commercial projects as long as proper credits
  > are given in the level name, graphics, video upload title and / or description. With a link to
  > the original source, i.e. YouTube link or Spotify URL.

  Bullet Hero is non-commercial (LICENSING-STRATEGY s.1), so it is covered, and so is a player who
  copies the builtin level. `permissions` is empty today; it must record this.
- Credit: the card's featured music line names the artist; the link to the source is not shown
  anywhere a player reads. The description gets it.
- The English name is `"New zero demo\t"` - a stray tab.

`Assets/StreamingAssets/levels/tutorial/metadata.json`: the level logo (`resource_type` `9`) states
no license (`NoSpecifiedLicense`) and no author.

**The builtin files are generated.** `BuiltinLevelBaker.Sync` copies each level from the author's
working copy in `persistentData/levels/<Source Level Id>/` into `Assets/StreamingAssets/levels/`.
Editing StreamingAssets directly is overwritten by the next Sync. Edit the working copy.

## Files

Created:

- `Assets/Plugins/BH.SDK/Publishing/LicenseTerms.cs` - `LicenseElements` and the CC fact table.
- `Assets/Plugins/BH.SDK/Tests/Publishing/LicenseTermsTests.cs`

Modified:

- `Assets/Plugins/BH.SDK/Publishing/PublishRule.cs` - four members.
- `Assets/Plugins/BH.SDK/Publishing/PublishReadinessAnalyzer.cs` - the compatibility pass.
- `Assets/Plugins/BH.SDK/Tests/Publishing/PublishReadinessAnalyzerTests.cs` - its cases.
- `Assets/Plugins/BH.SDK/Docs/PUBLISHING.md` - the two bullets named in step 6.
- `Docs/LICENSING-STRATEGY.md` - one line in s.3.
- `DocsPublic/game/en.yaml` (+ every other language via the `localization-sync` skill) - rule strings.
- `DocsPublic/<lang>/notes/ugc-licensing-policy.md` - every language.
- `persistentData/levels/<new-zero-demo source id>/metadata.*` and the tutorial's - then Sync.

## Steps

### 1. Confirm nothing here is on disk

`grep -rn "PublishRule\|PublishIssue" Assets/Plugins/BH.SDK --include=*.cs` outside `Publishing/`
and `Tests/`. Expected: no `JsonProperty`, no converter, no serializer registration. If a report is
serialized anywhere, **stop**: a new `PublishRule` member is then an enum variant on disk and takes a
generation (Rule 11), which this plan did not budget.

### 2. `LicenseTerms.cs`

In namespace `BH.SDK.Publishing`, no UnityEngine, BCL only (the SDK is a future server DLL):

```csharp
/// <summary> The Creative Commons license elements a typical license carries. </summary>
[Flags]
public enum LicenseElements : byte
{
    None = 0,
    Attribution = 1,
    ShareAlike = 2,
    NonCommercial = 4,
    NoDerivatives = 8,
}

/// <summary> What the CC legal codes say about combining licenses - facts, not a service's policy. </summary>
public static class LicenseTerms
{
    /// <summary> The CC elements of a typical license; false for anything that is not Creative Commons
    /// (CC0 is CC with no elements and returns true). </summary>
    public static bool TryGetElements(TypicalLicenseType type, out LicenseElements elements);

    /// <summary> The licenses an adaptation of a ShareAlike work may carry; empty when the license is
    /// not ShareAlike. </summary>
    public static IReadOnlyList<TypicalLicenseType> ShareAlikeTargets(TypicalLicenseType type);
}
```

Fill `TryGetElements` with a `switch` over every CC member of `TypicalLicenseType` (`CC0_1_0` and
`100`-`112`). `ShareAlikeTargets` returns exactly the four mappings listed in Context, and an empty
array otherwise. The 4.0 "BY-SA Compatible License" clause (GPLv3 one-way) is deliberately not
listed: GPL is absent from every shipped profile for an unrelated reason (PUBLISHING.md).

### 3. `PublishRule` members

Append after `CollectionReferenceMissing = 24`, under a comment header in the file's style
("LICENSE COMPATIBILITY - a level's license against its audio's"):

- `ResourceForbidsAdaptation = 25` - an audio resource is ND and no permission stands in. Args: type,
  name, its license.
- `LevelLicenseShareAlikeMismatch = 26` - an audio resource is SA and the level's license is not one
  of its targets. Args: type, name, its license, the accepted level licenses `TypicalLicenseType[]`.
- `ResourceShareAlikeConflict = 27` - two SA audio resources have disjoint targets; no level license
  satisfies both. Args: type, name, license, second type, second name, second license.
- `LevelLicenseOmitsNonCommercial = 28` - an audio resource is NC and the level's typical license is
  not. Args: type, name, its license.

### 4. The analyzer pass

In `PublishReadinessAnalyzer`, a private `AnalyzeLicenseCompatibility(meta, profile, now, issues)`
called once after the per-resource loop, skipped entirely when `profile.AllowedLicenses.Count == 0`.

1. Collect the audio records: `ResourceMeta` with `ResourceType.Audio` whose license is a
   `TypicalLicense`, whose `TryGetElements` is true, and which hold **no** active permission at `now`.
   Use the same `path` (`DescribeResource`) and display name the per-resource loop uses.
2. `severity = profile.AllowUnknownLicense ? RuleGroup.Warning : RuleGroup.Error`.
3. For each record with `NoDerivatives`: emit `ResourceForbidsAdaptation` only when
   `profile.AllowsLicense(type)` is true (otherwise `ResourceLicenseNotAllowed` already speaks for it).
4. Take the records with `ShareAlike`. Intersect their `ShareAlikeTargets`. Empty intersection with
   two or more records: one `ResourceShareAlikeConflict` naming the first two whose sets are
   disjoint, and skip 5.
5. Otherwise, for each SA record: when `meta.LevelLicense` is a `TypicalLicense` not in its targets,
   or a `CustomLicense`, emit `LevelLicenseShareAlikeMismatch`. A `NoSpecifiedLicense` level is left
   to `LevelLicenseNotAllowed`.
6. For each record with `NonCommercial` and no `ShareAlike`: when the level's license is a
   `TypicalLicense` whose elements lack `NonCommercial` (including non-CC ones, which have none),
   emit `LevelLicenseOmitsNonCommercial` as `RuleGroup.Advice`.

Message strings in English, in the voice of the existing ones ("The license of audio '{name}', ...").

### 5. Tests

`LicenseTermsTests.cs` - copy the header, usings and the three attributes from
`PublishReadinessAnalyzerTests.cs` (`[Author(Metadata.Author.Vertoker)]` and two
`[Category(Metadata.Category.*)]`, see `.claude/rules/tests.md`). Cases:

- every CC member of `TypicalLicenseType` has elements; `MIT`, `Proprietary`, `GPL_3_0` have none;
- each of the four SA mappings exactly; a non-SA license maps to empty.

`PublishReadinessAnalyzerTests.cs`, one case each, built with the file's existing helpers:

- Workshop, level `CC_BY_NC_4_0`, audio `CC_BY_ND_3_0`, no grant → one `ResourceForbidsAdaptation`, `Warning`.
- Same with an active grant → no `ResourceForbidsAdaptation`.
- Standard, audio `CC_BY_ND_3_0` → `ResourceLicenseNotAllowed` and **no** `ResourceForbidsAdaptation`.
- Workshop, level `CC_BY_NC_4_0`, audio `CC_BY_SA_4_0` → `LevelLicenseShareAlikeMismatch`.
- Workshop, level `CC_BY_SA_4_0`, audio `CC_BY_SA_3_0` → no finding.
- Workshop, audio `CC_BY_SA_4_0` + `CC_BY_NC_SA_4_0` → one `ResourceShareAlikeConflict`, no mismatch.
- Workshop, level `CC_BY_4_0`, audio `CC_BY_NC_4_0` → `LevelLicenseOmitsNonCommercial`, `Advice`.
- Open profile, audio `CC_BY_ND_4_0` → no compatibility finding.
- A texture `CC_BY_ND_4_0` on Workshop → no compatibility finding.

Run headless first: `dotnet test Assets/Plugins/BH.SDK/Tests/BH.SDK.Tests.csproj --filter
"FullyQualifiedName~LicenseTermsTests|FullyQualifiedName~PublishReadinessAnalyzerTests"`. Expected:
all pass, the total grows by the cases added. Then the Pinpoint run in Unity (`Docs/TESTING.md`).

### 6. Strings and docs

- `DocsPublic/game/en.yaml`: for each new rule, `editor_publish-rule_<kebab>` (title) and
  `editor_publish-rule-detail_<kebab>` (detail, `{0}`.. in the Args order of step 3). The key shape
  is `PublishReportRows.Finding`/`Detail`. The detail says what to do: replace the track, change the
  level's license to `{3}`, or record the rights holder's permission in the resource's credits.
  Read `Assets/Addressables/CLAUDE.md` first, then use the `localization-sync` skill for the table and
  the other languages.
- `Assets/Plugins/BH.SDK/Docs/PUBLISHING.md`: rewrite the bullet "Which typical licenses are acceptable
  lives in the profile only" to separate acceptability (profile) from compatibility (`LicenseTerms`,
  fact); rewrite the Workshop bullet's "ND is accepted knowingly" sentence to the warning this plan
  adds.
- `Docs/LICENSING-STRATEGY.md` s.3, the bullet "Which licenses are acceptable is a property of the
  service": add one sentence that compatibility between a level and its resources is not, and is
  graded by `LicenseTerms` for every service.
- `DocsPublic/<lang>/notes/ugc-licensing-policy.md`, **every language**: the CC BY-SA bullet says it
  "requires the level's license to change to CC BY-NC-SA" - wrong, it requires CC BY-SA; fix it.
  Add, near Option B: a track synced to a level is an adaptation, so an ND track needs the artist's
  permission; and the game now flags ND and SA conflicts at publishing. Follow `DocsPublic/CLAUDE.md`.

### 7. The builtin levels' data

Each edit goes into the working copy; the author runs Sync (an Editor mutation - ask before running
it through MCP, Rule 7).

1. Read `Assets/Code/Core/Editor/Builtin/` settings asset for the `Source Level Id` of
   `new-zero-demo` and `tutorial`; the working copies are `persistentData/levels/<id>/`.
2. `new-zero-demo` working copy `metadata.*`, resource "1up Muncher":
   - `license` → `[1, {"license_type": 111}]` (`CC_BY_ND_3_0`);
   - `permissions` → one `PermissionGrant` (keys from `Models/Names.cs`): grantor = author
     `Dunderpatrullen`, credit `Music`, url `https://dunderpatrullen.nu/`; scope `AnyLevel` (`3`);
     `granted_at` and `expires_at` unset; `proof_url`
     `https://www.newgrounds.com/audio/listen/827441`; `proof_text` the quoted statement in Context,
     verbatim.
3. Same file, level `name` en: drop the trailing `\t`.
4. Same file, level `desc`, both `en` and `ru`: append a line
   `Music: Dunderpatrullen - 1up Muncher, https://www.youtube.com/watch?v=O0hY7MmafuQ`
   (ru: `Музыка: Dunderpatrullen - 1up Muncher, https://www.youtube.com/watch?v=O0hY7MmafuQ`).
5. `tutorial` working copy, the `LevelLogo` record: `license` → `CC_BY_NC_4_0` (`103`), one author
   `vertoker`, credit `Author`, url `https://vertoker.net/`. **Assumption: `logo.png` is the author's
   own work.** If the author says otherwise, stop and ask what it is.
6. Author runs Sync. Check the result:
   `python -c "import json;m=json.load(open('Assets/StreamingAssets/levels/new-zero-demo/metadata.json',encoding='utf-8-sig'))['v'];r=[x for x in m['resources_meta'] if x['resource_type']==3][0];print(r['license'],len(r['permissions']),repr(m['name'][1]['strs'][0]['v']))"`
   Expected: `[1, {'license_type': 111}] 1 'New zero demo'`.

## Verification

- Step 5's `dotnet test` and the Pinpoint Unity run, with real numbers reported.
- Broad run is not needed (one SDK file pair and one analyzer); `LocalizationStyleTests` and any
  test that enumerates `PublishRule` keys must pass in the Pinpoint-assemblies run of the SDK and
  `Services.GameEditor` assemblies.
- By hand (the author): open the `new-zero-demo` working copy in the level editor, open the publish
  report. Against **Workshop**: no `ResourceForbidsAdaptation` (the grant suppresses it), a review
  finding for the permission. Remove the grant temporarily, re-open the report: one
  `ResourceForbidsAdaptation` warning with the new localized title. Restore the grant.
- By hand: the builtin level's card in the menu shows the name without a gap at the end and the
  description ends in the music credit with the link.

## Out of scope

- Non-audio resources. Whether an image was modified is not recorded anywhere; adding a "modified"
  flag to `ResourceMeta` is a model change (Rule 11) and a separate plan.
- GPL-family resources and the CC 4.0 "BY-SA Compatible License" list.
- Enforcing the level's **own** ND/SA on copies (a copied builtin or a forked level inheriting and
  locking its license). Worth a plan of its own; the public policy fixes every user level at CC BY-NC
  today, so nothing produces such a level yet.
- Changing which licenses any shipped profile accepts.
- An editor UI for entering a `PermissionGrant` (there is none; step 7 edits the file).
- What happens if the game is ever monetised: the builtin track's permission is non-commercial only,
  and it would have to be replaced or licensed. Recorded here, not acted on.

## Execution record (2026-10-14)

Executed in full. Deviations, each small and factual:

- **Permission check uses `TryGetUsablePermission`**, not `ResourceMeta.TryGetActivePermission`: the
  analyzer's own path already requires scope + proof + active, and the compatibility pass follows it.
- **`CollectionReadinessAnalyzer` filters the four new rules out.** It forwards every `meta.resources`
  finding of the level analyzer; a collection is not an adaptation, so compatibility is judged in the
  level that syncs the track. Not foreseen by the plan.
- **`PublishProfile.CreateWorkshop`'s comment and `Publishing/CLAUDE.md`** also said "ND accepted
  knowingly" and were updated with `PUBLISHING.md`.
- **The fr detail string needs U+00A0 before `:`** (`LocalizationStyleTests`).
- **Sync also carried a newer `level.blob`** of `new-zero-demo` from the working copy (2026-10-12),
  run with the author's permission.

Tests: headless SDK suite 2166/2166 (20 new). Unity `BH.SDK.Tests` (categories 1-4) passed except two
`ContentStoreTests` teardown failures on a temp directory that passed on rerun (112/112 in the
affected fixtures); `Services.Shared.Tests` localization/YAML 41/41; `Services.GameEditor.Tests`
publish/workshop 5/5.
