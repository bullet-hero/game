# SHARE_DESTINATIONS_PLAN

## Context

The Publication tab today is a Steam-only form: a profile dropdown (Standard/Strict/Open), a "Check"
button that grades the level against a profile nobody chose on purpose, visibility, changelog, Publish.
In a non-Steam build it is a dead page. Meanwhile the ways a level actually leaves the editor - archive
export (folder/zip/tar.gz, protected, encrypted) and Afterbeat export - sit on the **Dangerous** tab,
and a collection's zip/tar.gz export sits on the Library collection page as two loose buttons.

The author wants ONE sharing flow:
- The user picks a **destination** (how the thing leaves): Archive, Afterbeat, Steam Workshop.
  Picked through a **modal with search** (future-proof for more destinations), not a dropdown.
- Each destination has **its own UI and its own check**, run automatically. A standalone "Check"
  button is useless and goes.
- **Archive is always available**, for every shareable subject. Afterbeat: level only, desktop only
  (any desktop build, not only Steam). Steam Workshop: only in a Steam build, always the Standard rules
  (profile dropdown removed). **OWS is not available and must not be named anywhere in the UI.**
- Shareable **subjects**: the open level (Publication tab), a collection (Library collection page),
  and a single internal resource - theme, shape, effect, prefab (Library rows). A single resource
  archives as a one-entry collection carrying its closure.

Also two small layout fixes (items A and B below), independent of the main work - do them first.

Binding rules: Rule 2 (never commit), Rule 3 (English in repo, no em/en dash), Rule 5 (no new asmdef -
everything lands in existing assemblies), Rule 6 + `.claude/rules/ui-toolkit.md` (USS placement),
Rule 8 (test attributes), `Assets/Addressables/CLAUDE.md` for every string, busy slot for every write,
DocsPublic in en/ru/zh.

---

## A. Library collections page: New / Import on a second row

`Services/GameEditor/ViewsUnmanaged/LibraryView.cs`: the header (l.174-187) holds `_title` + `_toolbar`;
`BuildCollections` (l.471-477) puts New collection, Import archive, Open folder, Refresh into `_toolbar`,
which crowds the title.
- Add `_actions` (`library-actions`) as a sibling of the header in `content`, between header and
  `_chips`. `Rebuild` clears it with `_toolbar`; hide it (`DisplayStyle.None`) when it has no children.
- `BuildCollections`: New collection + Import archive go into `_actions`; Open folder + Refresh stay in
  `_toolbar`. Other pages keep using `_toolbar` only (unchanged behaviour).
- `EditorSettingsStyle.uss` (library section): `.library-actions { flex-direction: row; flex-wrap: wrap;
  flex-shrink: 0; }` - left-aligned, buttons keep `btn1` sizing.

## B. Narrow URI-type dropdown in Level Settings resource tabs

`LevelSettingsScreen.uxml` l.591, 625, 654: `resources-{textures,fonts,audios}-uri-type` carry inline
`style="width: 220px; flex-shrink: 0;"`. UITK sizes the popup to the field's `worldBound.width`, so
"Файл на устройстве" is clipped and a horizontal scroller appears.
- Replace the inline style on all three with class `resources-uri-type`; add to `LevelSettingsStyle.uss`
  `.resources-uri-type { width: 360px; flex-shrink: 0; }` (fits the longest of en/ru/zh at the screen's
  font size; adjust by measuring the ru string if still clipped).
- No global popup rule: `GenericDropdownMenu` sets width inline and a global min-width would push
  right-edge dropdowns' popups off screen.

---

## C. Share destinations

### C.1 Subject and destination model (Services.GameEditor, `Services/Share/`)

- `ShareSubject` (immutable): `Kind` (`Level | Collection | Resource`), plus the payload for the kind:
  current level (from `GameData`), a `CollectionEntry`, or a library/collection entry of one of the
  four internal kinds (kind + guid + the `LevelResources`/collection it lives in). `DisplayName`.
- `IShareDestination`:
  - `string Id`, `string NameKey`, `string DescriptionKey`, icon
  - `bool IsAvailable` (build/platform capability) and `bool Supports(ShareSubject)`
  - `IShareSession Open(ShareSubject, VisualElement host)` - builds the destination's own UI into
    `host`, runs its check immediately and on every relevant change, exposes `CanRun`,
    `IObservable<Unit> Changed`, `UniTask Run(CancellationToken)` (takes the busy slot itself), and
    `Dispose` (unsubscribes, clears host).
- `ShareDestinationRegistry` (registered in `EditorScope`): the list of destinations, filtered by
  `IsAvailable && Supports(subject)`. **OWS gets no class, no key, no entry.**

### C.2 The three destinations

| Destination | Available | Subjects | Its UI | Its check (automatic) | Run |
|---|---|---|---|---|---|
| `ArchiveDestination` | always where `FileSystemService.CanSaveFile` (+`CanPickFolder` for folder mode) | Level, Collection, Resource | format dropdown: level - `LevelExportMode.DisplayOrder` (folder, tar.gz, zip, protected, encrypted) + passphrase row when `IsProtected()`; collection/resource - zip, tar.gz | level: `PublishReadinessAnalyzer` with the **local** ("Sharing by hand") profile - licensing of shipped media; protected/encrypted needs a non-empty passphrase. Collection/resource: the collection readiness the Library page already runs (license set, media present, closure complete) | level: `LevelArchiveService.ExportAsync` (moved code from `LevelDangerousView.ExportArchive` l.359-408, incl. interop report). Collection: the code of `LibraryView.ExportArchive` l.579-604 moved here. Resource: `CollectionExportPlanner` over the entry's source into a `MemoryContentStore` collection named after the resource, then `CollectionArchive.PackAsync` to the picked stream |
| `AfterbeatDestination` | `ABFolderService.IsSupported` (`CanUseRawPaths` = desktop, any channel) | Level | none beyond a line saying what gets written (`level.vgd` folder) | dry run of the Afterbeat conversion into memory, showing the interop report rows (what will be lost) before writing. **If the converter cannot run without writing to disk, STOP and report** - do not fake the check | `ABFolderService.PickAndWriteAsync` (moved from `LevelDangerousView.ExportToAfterBeat` l.504-534) |
| `SteamWorkshopDestination` | `WorkshopPublishService.IsAvailable` (Steam build only) | Level, Collection | visibility, changelog, derived tags (read-only) | level: `PublishReadinessAnalyzer` with the **Standard** profile, fixed; protected level refused. Collection: what `LibraryView.BuildPublish` (l.846-925) runs now | `WorkshopPublishService.PublishLevel` / `PublishCollection`, progress, `PublishReportRows.ShowResult`, `OpenItemPage` on `NeedsAgreement` |

Reuse: `PublishReportRows.Fill/ShowResult`, `BusyButtonView`, `LocalizedEnumDropdown`,
`ABInteropSurface`, the interop report view. `WorkshopPublishService.Profiles` stays in the service
(SDK tests use profiles) but the UI stops offering a choice.

### C.3 The destination picker (search modal)

`SearchPickerView` (`Inspector/Contextual/SearchPickerView.cs`, host in `EditorPickers.uxml`, which is
above every screen since the last change - so it opens over Level Settings AND the Library tab).
It resolves items through `SearchSourceRegistry` by domain, so:
- add `SearchDomain.ShareDestination` and `ShareDestinationSearchProvider` (name + description as
  searchable text, icon), registered in `SearchSourceRegistry` like the other providers. The provider is
  given the current subject before `Open` (the registry filters by it).
- no filters/chips for this domain; no "create".
- open via `SearchPickerRequest.For(SearchDomain.ShareDestination, current, onPicked, titleKey:
  "editor_share_pick-title")`.

### C.4 `ShareView` - one component, three hosts

`ViewsUnmanaged/ShareView.cs` (plain class, not a registered view): given a subject and a host element,
draws:
1. row: label "Способ" + a button showing the chosen destination's name (`btn1`, arrow icon) -> picker
2. the destination's host (session UI + its report)
3. the action button (label from the destination: Export / Publish), enabled by `CanRun`, busy-slotted
4. status line

Default destination: Archive; the last choice is remembered per subject kind for the session.
Destination switch disposes the old session.

Hosts:
- **Publication tab** (`LevelPublicationView`): rewritten to host `ShareView` for the level. Profile
  dropdown, Check button, `_unavailable` label go. Tab stays named "Publication".
- **Library collection page**: Export zip / Export tar.gz buttons and the inline `BuildPublish` section
  are replaced by one "Share" button opening a `library-modal` window hosting `ShareView` for that
  collection. Workshop (read-only) collections: Archive only (Steam refuses non-owned, already).
- **Library rows of themes/shapes/effects/prefabs**: a "Share" row button (`RowButton`) opening the same
  modal for that entry (Archive only - Workshop and Afterbeat do not support `Resource`).

### C.5 Dangerous tab cleanup

`LevelDangerousView` + `LevelSettingsScreen.uxml` l.987-1026: remove the Afterbeat export row and the
archive export block (header, mode dropdown, status, button, passphrase row, hint), their fields,
`BusyButtonView`s and handlers. Keep protect-level password, copy level, format dropdowns.
Reuse the existing string keys where the new UI says the same thing (`settings_level-settings_export-mode_*`,
`editor_afterbeat_*`, `editor_export_*`); keys that end up unused are listed in the final report -
deleting them from the table needs `Remove Keys Missing From YAML`, which needs the author's permission.

### C.6 Strings, hints, docs

- New keys in `DocsPublic/game/{en,ru,zh}.yaml` (prefix `editor_share_`): pick-title, destination label,
  names/descriptions of the three destinations, share button, run labels, "no destination available".
  Remove `editor_publish_profile*` usage from UI (keys stay until the author allows removal). Then
  `localization-sync` Import.
- `hint_level_publication` rewritten (kostya-churakov-style), en/ru/zh.
- DocsPublic en/ru/zh: the Publication tab reference page, `2_metadata-and-sharing.md` ("Sharing a level"),
  the Dangerous tab page (exports moved), `16_library-and-collections.md` (Share button, single-resource
  archive). Afterbeat export page: now reached from Publication, desktop only.
- Repo docs: `ViewsUnmanaged/CLAUDE.md` (ShareView + destinations), `Services/GameEditor/CLAUDE.md` index
  if it lists services.

---

## Verification

- Compile clean (`read_console`, Bee log if `total: 0`).
- Tests (new, `Services.GameEditor` tests assembly, three attributes each):
  - registry: non-Steam build lists Archive (+Afterbeat on desktop) and never Steam; Resource subject
    lists Archive only; no destination id contains "ows".
  - resource archive: exporting a prefab that uses a custom shape + texture produces a collection archive
    whose unpacked read (`CollectionReader`) holds prefab, shape and media.
  - archive level check: protected mode with empty passphrase -> `CanRun` false.
- Pinpoint assemblies run + `StringsYamlParityTests`; SDK `dotnet test` if SDK touched.
- By hand (Play mode is the author's):
  1. Level Settings -> Textures: URI dropdown shows "Файл на устройстве" unclipped, no scroller.
  2. Editor -> Library -> Collections: New / Import on the second row, Open folder / Refresh right of title.
  3. Level Settings -> Publication: "Способ: Архив" by default; press it -> search modal over the screen,
     typing filters; non-Steam desktop build shows Архив + Afterbeat only; Android shows Архив only.
  4. Archive -> Zip protected with empty passphrase -> button disabled; fill -> export works.
  5. Afterbeat -> report shows before export; export writes `level.vgd`.
  6. Steam build: Steam Workshop -> Standard report, publish, same item updated on second publish.
  7. Dangerous tab no longer has export blocks.
  8. Library -> collection -> Share -> modal, Archive zip works; Library -> Themes -> row Share -> archive
     imports back as a collection holding that theme.

## Out of scope

OWS in any form; new archive formats; changing `PublishReadinessAnalyzer` rules; sharing textures/fonts/
audio alone (they already live only in collections - share the collection); removing unused string keys
without permission.
