# Editor settings: dead settings, the move to `UserSettings`, and the decomposition

> **Status:** built and shipped, 2026-09-07.

The record of one change with three halves. Read it before touching `EditorSettings`,
`CameraDragViewportSettings` or `GameEditorSettings` — most of what looks arbitrary in them is
recorded here rather than in a comment.

## Why this happened

An audit of every ScriptableObject config in the project asked one question of each field: *is this
tuning of the editor, or a preference of the person editing?* Three answers came back, and each is
one half of this change.

1. **Four settings were already dead** — either written by the settings screen and read by nobody,
   or read by the game and reachable from no screen.
2. **Twenty-one fields were the author's preference sitting in a project asset**, where a player
   cannot reach them at all. `MultiSelectRequiresHold` had already made that trip; the rest had not.
3. **`EditorSettings` had grown to 120 serialized fields on one flat object**, and
   `GameEditorSettings` to sixteen flat properties, which is where the audit's own findings were
   hardest to see.

## 1. The four dead settings

| What | Symptom | Fix |
|---|---|---|
| `GameEditorSettings.Camera.MinSize`/`MaxSize` | In the model, in the settings screen, written to `settings.json` — but `EditorInputCameraView` clamped against `CameraDragViewportSettings.MinSize`/`MaxSize` instead. The slider moved nothing. | The two SO fields are gone; the view reads the player's own. |
| `GeneralSettings.ResourceParallelLoadCount`/`ResourceWebTimeout` | Same shape: `RegistryManager` and `ResourceManager` read `ResourceSettings`, and `SettingsApplier` never pushed the player's values anywhere. | The two SO fields are gone; both services read `UserSettings.General`. |
| `GameEditorSettings.Player.ActiveDefault`/`ResetGizmos` | The opposite failure — read by `EditorAvatarService`, but no row in `SettingsScreen.uxml`, so unreachable. | Rows added. |
| `EditorSettings._searchDebounceDelay` | Referenced by nothing at all. | Deleted. |

**The lesson worth keeping**: a setting is not wired because a model property, a UXML row and a
`SettingsValues` handler exist. It is wired when something *reads* it. Three of these four had every
part but the last one.

## 2. What moved to `UserSettings.GameEditor`

The test applied to each field: *would two people editing the same level reasonably want different
values here?* Everything below answered yes.

- **Camera** — `Invert`, `MoveSensitivityX`/`Y`, `WheelMultiplier`, `ZoomToMouse`. Pan inversion and
  sensitivity are taste on a mouse and a different taste entirely under a finger.
- **Selection** — `LongPressDelay`, `LongPressMoveThreshold` (accessibility on touch),
  `ColliderOpacitySelection`, `ColliderOpacityView` (the symmetry `GridOpacity` already had).
- **Gizmos** — `Scale`. A handle sized for a mouse is too small for a thumb.
- **Timeline** — `SnapThresholdPx`, `EdgeHandlePx` (the same finger-versus-mouse decision),
  `GlobalLoop`, `LocalLoop`.
- **Interface** — `DirtyFieldDelay` (how long the inspector waits before committing a keystroke),
  `RotationDisplayUnit`, `LogValueClamps`.
- **Savings** — `HistoryLength`, from `LevelEditorSettings.OperationGraphLength`: memory against how
  far back an author can walk, the same trade `MaxAutosaveFiles` already offers.

### What deliberately did NOT move

- **Panel widths** (`LeftWidthPercent`/`RightWidthPercent`/`BottomHeightPercent`) stay a project
  constant. Typing a percentage into a settings screen is a worse answer than dragging a splitter,
  and the splitter is the feature that should own them when it exists.
- **The render scale** (`LevelPlayerSettings`) stays a per-device build constant, as
  `SettingsApplier`'s own header already argued.
- **Every asset reference** in `EditorSettings` — templates, icons, logos. Composition, not settings.
- **The timeline drawers' `Config`s** — dozens of layout numbers whose wrong value is a broken
  screen rather than a preference.
- **Gizmo, curve and shape-editor colours** — these are the UI's theme, and a theme belongs in USS,
  not in `settings.json`.
- **`GridLineThickness`, `GridMaxLinesPerAxis`, `ColliderViewMaxObjects`, `InframeSelectionLine*`** —
  each is bound to a contract (`ResourceSettings.InframeCapacity`, `BuildIdsJob`'s index space) that
  a player cannot be shown, let alone asked about.

## 3. The two decompositions

Both were asked for at once, and they are not the same problem.

- **`GameEditorSettings` (the SDK model)** became nine nested groups (ten since `Creation` was added
  on 2026-09-12 - see `Docs/Issues/OBJECT_SIZE_DEFAULTS_HISTORY.md`; an added group is additive and
  moved no generation). This one changes the on-disk
  shape of `settings.json`, so it bumped the domain — `(1,0)` to `(2,0)` — with a `UserSettingsV1_0`
  snapshot and a migrator beside it. Every additive change before this one avoided that cost; moving
  existing keys cannot. **Superseded on 2026-09-07**: snapshot, migrator and bump are deleted and the
  domain is back at `(1,0)` (root `CLAUDE.md` Rule 11 — pre-release, the format changes in place), so
  a `settings.json` predating the restructure reads its editor group back as defaults.
  (A generation is one integer since 2026-09-09, so that bump would read "generation 1 → 2" today —
  see `Assets/Plugins/BulletHeroSDK/Docs/VERSIONING.md`. What happened is unchanged.)
- **`EditorSettings` (the ScriptableObject)** became nested `[Serializable]` groups. Unity serializes
  by path, so this reset every value in `EditorSettings.asset` — the asset's YAML was transformed
  field by field rather than re-authored by hand, because several values in it differ from the code
  defaults (`_dirtyFieldDelay` was `0.05`, not `1`; `_rightWidthPercent` was `40`, not `25`;
  `_audioWaveformColor` was opaque white) and every object reference is a GUID no default can supply.

**Rejected**: splitting `EditorSettings` into separate `.asset` files. It reads cleaner on paper and
costs a rewrite of `EditorScope` plus roughly forty constructor signatures, for a benefit — six
inspector windows instead of one — that foldouts already deliver.

**Also rejected**: `partial class` alone. It splits the source and leaves the object flat, which
answers the file-length complaint and none of the structural one.

## 4. What the settings screen cost

The Game Editor tab went from fourteen flat rows to thirty-four under nine section headers, and every
one of those needs two table entries — a label and a `?` tooltip. Fifty-one keys were minted for this
change, which is the price this project's own settings surface charges per field and the reason
`SettingsValues` is the length it is: one field is six edits there (declare, `Q`, subscribe, handler,
refresh, pull) plus a row in the markup plus two rows in the sheet.

That price was paid again, exactly as quoted, for the four `Creation` fields: 24 edits in
`SettingsValues`, four markup rows, nine table entries (eight plus the section header). Nothing about
the estimate turned out to be wrong, which is the useful part of having made it.

Two things about that round trip are worth knowing before the next one:

- **Appending to `Strings.csv` in `utf-8-sig` writes a BOM into the MIDDLE of the file.** The first
  appended key silently became `﻿settings_game-editor_savings_title`, survived the push, and was
  dropped by the pull — the table came back one entry short of the fifty-one that went in, and
  nothing anywhere said why. Append in plain `utf-8`, or rewrite the whole file.
- **`level_serialize_mode` is not a localization key**, but it is shaped exactly like one and starts
  with a real scope word, so `LocalizationKeyAudit` reported the historical snapshot that quotes it.
  The `Versions/` tree is skipped now, for the reason the Afterbeat `Interop/` tree already was:
  those are wire names, ours or somebody else's, and neither is text to translate.

## 5. The rotation unit is the tab's only translated dropdown

`AngleDisplayUnit` moved from `Services.GameEditor` into the SDK, because the model that stores it
lives there now. Its dropdown goes through `LocalizedEnumDropdown` (choices written from
`enum_angle-display-unit_*`, value read back by INDEX) while the three serialize-mode dropdowns keep
their choices authored in the markup — "Json" is a format's name, not a word, and translating it
would invent a second name for something the file format already names.
