    Three numbers in this project are versions someone deliberately raises: the client (`gv`), the SDK as
a library (`sv`) and the model format's generation (`mg`). This file is the procedure for each — every
file to touch, in order, and how to know it worked.

It is not the design record. `Assets/Plugins/BulletHeroSDK/Docs/VERSIONING.md` says what each axis
means, why `mg` is one integer, and which three OTHER numbers in this codebase look like versions and
are not. Read that if the question is "which number is this"; read this one if the question is "I want
to raise it, what do I do".

### Which axis am I raising?

| I changed… | Axis | Typical part |
|---|---|---|
| anything a player will see or run — features, fixes, content | `gv` | minor for features, patch for a hotfix |
| the SDK's public API — a type, a signature, a member's meaning | `sv` | major breaks, minor adds, patch fixes |
| the on-disk SHAPE of a model — a key renamed, a member added, moved or removed, a new enum variant | `mg` | `Current + 1` for the domain that moved, see below |

They are independent. A release usually moves `gv` alone. An SDK refactor moves `sv` alone. `mg`
moves on its own schedule: once per model change, never for a release on its own.

---

## `gv` — the client

### 1. Raise it in the Editor, not in the file

**Project Settings > Player**, the `Version` field (`PlayerSettings.bundleVersion`). Do NOT
hand-edit `bundleVersion` in `ProjectSettings/ProjectSettings.asset` while the Editor is open: it
holds that asset in memory and the next `SaveAssets` writes the old value back over yours.

**Claude does this through `unity-mcp`'s `execute_code`, and the author has granted standing
permission for exactly this call** - it is the one exception to Rule 7's "mutation needs permission"
for the gv bump, and it needs no asking each time. Both numbers move in the one snippet, since that
is what makes step 2 impossible to forget:

```csharp
UnityEditor.PlayerSettings.bundleVersion = "1.0.1";
UnityEditor.PlayerSettings.Android.bundleVersionCode = 39;   // the OLD one plus one
UnityEditor.AssetDatabase.SaveAssets();
```

The permission covers this and nothing else - no other menu item, no Play mode, no other editor
mutation. Read both values back in the same snippet and report them.

### 2. Raise the Android version code — ALWAYS, in the same edit

**`PlayerSettings.Android.bundleVersionCode` goes up by one every time `gv` moves.** Not "when an
Android build is planned" — always, in the same edit, so the two can never be out of step.

It is a single integer shared by Google Play, RuStore and the free Android build, it must strictly
increase, and a number that has been uploaded once can never be reused. Deciding per release whether
this is "an Android build" is exactly how it gets forgotten, and the failure surfaces at upload time
against a store that has already seen that number — long after the commit it belonged to. An unused
integer costs nothing; a burnt one costs a re-tag.

### 3. Apple build numbers, before an App Store upload

| Channel | Field | API |
|---|---|---|
| App Store (iOS) | Build | `PlayerSettings.iOS.buildNumber` |
| App Store (macOS) — `Spec_MACOS_APPSTORE` is a real channel | Build | `PlayerSettings.macOS.buildNumber` |

These are **separate from the version string** too, but unlike Android's they are monotonic only
WITHIN one version string — a new `gv` may start over from the same number. So they move when an
upload is actually being prepared, not on every bump. Steam, VK Play and the independent builds need
none of these.

### 4. Close the changelog entry

`CHANGELOG.md` in the repo root has an `[Unreleased]` section that was filled while the work was
happening: rename it to the version and the date, open a fresh empty one above it. The `changelog`
skill is the format - what goes on the heading line, what earns a line at all and how one is written.
That file covers the CLIENT; the SDK keeps its own and nothing crosses over

This step sits next to the bump because that is the only place it gets remembered

### 5. Commit, then tag

The tag goes on the commit where the new value **first appears**, and is lightweight:

```
git tag gv1.0.0 <sha>
```

Many historical tags already exist, `gv0.0.0` through `gv1.0.0` (there was never a `gv0.11.0` - the value went from 0.10.1 straight to 0.11.1). Pushing them is the author's
call, and nothing automated pushes tags.

### 6. Verify

- The Settings screen's top-right line reads `gv 1.0.0, sv …, mg …` (clicking it copies the line).
- `Services.Shared.Tests`' `SdkVersionAgreementTests` compares `Application.version` against
  `bundleVersion` and fails when the asset was edited behind the Editor.
- `PlayerSettings.Android.bundleVersionCode` went up. Nothing checks this for you.

---

## `sv` — the SDK as a library

Semver over the **public API of `BH.SDK`** — what the site, the server, external tools and modders
compile against. It is not about the file format, and it is not about the game.

### 1. Change all three copies to the same string

None of the three can see the others, so all three move together:

| File | What it feeds |
|---|---|
| `Assets/Plugins/BulletHeroSDK/SdkVersion.cs` | `SdkVersion.Value`, read at runtime |
| `Assets/Plugins/BulletHeroSDK/package.json` | a package manager |
| `Assets/Plugins/BulletHeroSDK/BH.SDK.csproj` — `<Version>` | the DLL a `dotnet build` stamps |

`SdkVersion.Value` stays **`static readonly`, never `const`** — a `const` is inlined into each
consumer at its own compile time, so a tool built against the old number would keep reporting it
after being handed a newer DLL.

### 2. Close the changelog entry

`Assets/Plugins/BulletHeroSDK/CHANGELOG.md`, the same rename `gv` does. That file carries the SDK's
own changes and only those - nothing is copied into the main repo's `CHANGELOG.md`, which covers the
client. Format and voice are the `changelog` skill

### 3. Verify

`SdkVersionAgreementTests` fails the moment one of the three moves alone. Run it:

```
run_tests(mode: "EditMode", test_names: ["BH.Services.Shared.Tests.SdkVersionAgreementTests"])
```

### 4. Tags — in the SDK's OWN repository

The SDK is its own git repository (`github.com/bullet-hero/sdk`) checked out at
`Assets/Plugins/BulletHeroSDK`. Its tags live there and are pushed from there — the main repo's own
`gv*` tags have nothing to do with them, which is why "push all tags" from the project root never
produces any:

```
cd Assets/Plugins/BulletHeroSDK
git tag sv1.0.0 <sha>
git push origin sv1.0.0
```

The commit to tag is the one where that value first appears in `SdkVersion.cs`, the same rule `gv`
follows.

**`sv` starts at 0.5.5 and there is no history before it** — `SdkVersion.cs` did not exist until the
commit that introduced it, so the library genuinely had no version to tag. `sv0.5.5` through
`sv1.0.0` exist.

**Correlating the two axes is a different mechanism entirely**, and it is worth stating so it is not
confused with tagging: what records which `sv` a given `gv` shipped against is the SUBMODULE POINTER,
not any tag. The main repo pins one SDK commit per commit of its own, so `gv0.6.0` answers "which
SDK" by itself.

That pointer is easy to destroy by accident, and has been once: staging a file that lives INSIDE
`Assets/Plugins/BulletHeroSDK` from the outer repo replaces the pointer with loose files, because a
gitlink cannot coexist with tracked files under its own path. The symptom is that GitHub renders the
folder as an ordinary directory while `.gitmodules` still lists it, and the other two submodules
still resolve. The repair, from the project root:

```
git rm --cached -r Assets/Plugins/BulletHeroSDK   # index only, the disk is untouched
git add Assets/Plugins/BulletHeroSDK              # writes the 160000 gitlink back
```

Commit the SDK and push it FIRST — the pointer records whatever commit is checked out, and a commit
that is not on the SDK's origin makes the link unclonable. Verify with
`git ls-files -s Assets/Plugins/BulletHeroSDK`, which must print one line starting `160000`.

---

## `mg` — the model format's generation

Until 1.0.0 the format changed in place and `mg` stayed at 1 for every domain; since the release,
every model change follows the procedure below (root `CLAUDE.md` Rule 11).

### After release: the full procedure

**Root and nested domains both migrate; what differs is only which reader does it.** A root domain's
envelope is read by `VersionedEnvelopeConverter`; a nested one by the generated codec's own read -
`IJsonModel.ReadEnveloped` in JSON, the generated `Read` of that domain in `.blob` - which resolves
the old generation to its snapshot through `VersionedTypeRegistry` and migrates it exactly as the
root reader does. Every nested domain carries its own `[ModelGeneration]` and its own `g`.

| | Domains | Read by |
|---|---|---|
| **Root** | `Level`, `LevelMeta`, `UserSettings`, `GameStatistics`, `LevelStatistics`, `ClipboardData`, `PublishProfile` - plus `ThemeData`, `EffectData`, `CompositeShape`, `Prefab` when they are a library file of their own | `VersionedEnvelopeConverter` (JSON), the root read (`.blob`) |
| **Nested** | `LevelSettings`, `GameLevel`, `AudioLevel`, `LevelResources`, `LevelHints` inside `Level`; `GameEvents`, `CameraEvents`, `PostProcessingEvents`, `PlayerEvents` inside `GameLevel`; and `ThemeData`/`EffectData`/`CompositeShape`/`Prefab` **again**, as entries of `LevelResources` | `ReadEnveloped` (JSON), the domain's generated `Read` (`.blob`) |

Both halves are pinned by tests: `EnvelopeShapeTests.ANestedDomainAtAKnownGeneration_MigratesRatherThanRefusing`
(JSON) and `BlobCodecTests.AV0NestedDomainInsideATodaysLevel_MigratesThroughTheBlob` (`.blob`), each
reading a `LevelSettingsV0` envelope inside a level of today.

Then, for the domain that is moving:

1. **Take `ModelGenerations.Current + 1`** - the ONE global counter, never "the next free number for
   that domain". Generations are assigned forward and never reused; other domains stay where they
   are. **Every change bumps**: a shape change, an appended member and a new enum variant
   (`ObjectType`, `FloatType`, `VectorType`, a licence form) alike - a file carrying a generation
   newer than a build knows is refused by that build (`NewerGenerationException`), so a change that
   did not bump would be read by an older build as a shape it does not have.
2. **Name it** in `Assets/Plugins/BulletHeroSDK/Versions/ModelGenerations.cs` — a new constant, and
   move `Current` onto it. No attribute may carry a bare digit.
3. **Freeze the old shape** as `Versions/V<old>/<Domain>V<old>.cs`, carrying
   `[ModelGeneration(ModelDomains.X, <old>)]` — its own old number, not the new one. Read
   `Versions/README.md` first: a nested property inside a snapshot stays typed as the **current**
   class, and a snapshot skips the `IModel<T>` contract.
4. **Write the migrator** at `Versions/V<old>/Migrations/<Domain>V<old>ToV<new>.cs`, deriving from
   `ModelMigration<From, To>`. One class, one `Migrate`.
5. **Raise the live type's attribute** to the new constant.
6. **Re-bake and re-save** — migration handles files that exist, but builtin levels and the corpus
   are better regenerated than migrated on every load:
   - re-bake the builtin levels (`Core/Editor/Builtin/BuiltinLevelBaker`), which carry envelopes;
   - re-save `TestLevels/BotCorpus` - it is not in git, so nothing restores it. `ValidationParityTests`
     may go red afterwards, because its baseline pins a finding count against the old content; read
     the diff before regenerating the baseline (delete `Docs/validation-baselines/<level>.txt` and
     re-run).

### Verify

```
run_tests(mode: "EditMode",
  test_names: ["BH.SDK.Tests.ModelGenerationsTests",
               "BH.SDK.Tests.VersionedTypeRegistryTests",
               "BH.SDK.Tests.EnvelopeShapeTests"])
```

- `ModelGenerationsTests` checks that `Current` really is the newest, that every domain is named once,
  and that no two types claim the same (domain, generation).
- `VersionedTypeRegistryTests` checks that the new generation resolves to its type and that the chain
  walks.
- Then the heavy fixtures, because a format change is exactly what they cover:
  `run_tests(assembly_names: ["BH.SDK.Tests", "Core.Tests"], category_names: ["5_extreme"])`.
- Open a level written at the OLD generation and confirm it still opens. Nothing else proves a
  migrator ran.

### What does NOT need a bump

**A wholly new model that touches no existing one** - say, avatar skins in a file of their own. It is
a new domain: a new `ModelDomains` constant and `[ModelGeneration]` at the named constant `Current`
points at that day (never `Current` itself, which moves under it later). No generation is taken, no
snapshot, no migrator - no file on anyone's disk has that shape, and a build that predates the domain
never opens it.

The line is "touches": the moment an EXISTING model gains a member pointing at it (`UserSettings`
remembering the chosen skin), a key, or an enum variant, that existing domain bumps by the full
procedure above. Adding a member to an existing model is never free, constructor default or not -
before 1.0.0 it was, which is why every domain sat at generation 1 through dozens of additive changes.

---

## Three numbers that are NOT these three

Raising them by analogy is the mistake this section exists to prevent.

- **`LevelMeta.LevelVersion`** (key `vrs`, a `System.Version`) — the **author's** version of their
  own level, not the format's. The game never RAISES it, but it does read it: every statistics record
  copies the value the level carried when the run happened, which is why `BestRun` and
  `LevelStatistics` carry the same field under the same key. Today nothing writes it either - no
  editor field exposes it and it stays at the constructor's `1.0` - so a level author has no way to
  raise it yet. That is a gap in the editor, not a version to bump here.
- **`BlobFormat.Generation`** — the `.blob` CODEC's byte layout, currently 1. Raise it when the
  encoding itself changes shape, never because a domain moved. It seeds the payload hash, so raising
  it invalidates every `.blob` immediately, which is the intent.
- **`ReflexRingKey.LevelVersion`** — an `int` the HOST raises whenever a level's content changed
  under a playhead that did not move (an edit, an undo, a history jump, a reseed), so the reflex bot
  drops its lookahead cache. The bot only reads it. Nothing on disk, and nothing to do with a
  release.
