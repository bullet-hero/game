# Avatar feel pass - health readability, dash, knockback, mouse release, Zen

## Context

Post-1.0.0 playtest notes from the author (six gameplay items). Decisions taken in conversation:

| # | Item | Decision |
|---|---|---|
| 1 | Health reads poorly on the body | Keep the 5x5 shatter grid (it is "effective"), but trimmed: lost cells become **ghost cells** (dim, not gone), so the body always shows the full square and HP reads as "lit out of 25", JSaB-style amount |
| 2 | Dash minimum threshold | Floor drops from one body (0.5 u) to **epsilon** |
| 3 | Mouse release keeps the avatar walking | **Remove `CursorReturn`** - release always stops. Folds into the UserSettings bump already in progress (gen 2 `Tutorial`, uncommitted in the SDK submodule) |
| 4 | Dash flash | Body tints toward a **new skin colour `colorDashBody`**, default derived from the player's body colour, bluer |
| 5 | Knockback distance | **10 u → 7.5 u**: `DamageTime` 0.2 → 0.15 s, `KnockoutSpeed` stays 50 |
| 6 | Zen has no collisions | Zen = collisions + full damage response (knockback, shield, effects, hits in stats), lives never spent. "No collision" becomes its **own option**: menu UI + `--no-collision`, part of the `RunProfile` key. Menu background bot getting knocked back and Zen hits counting - both accepted |
| - | "чувствительность наклона" | Out of scope |

Step 0 for the executor: copy this plan to `Docs/Plans/AVATAR_FEEL_PLAN.md` (house convention, `Docs/Plans/README.md`), rename with `_COMPLETED` at the end.

## 1. Health: ghost cells over a trimmed shatter

- `Assets/Code/Services/Shared/Avatars/ShatterGridMath.cs` - the per-cell alpha (L177-185) now returns a **lit amount** in [0,1] instead of a vanish alpha. Trim the shatter: reduce noise/tear weights (L58-76) so the lit/ghost boundary is a clean erosion front, keep rank-by-seed, keep the fade band. Add `GhostAlpha`/ghost blend constant next to `FadedAlpha` (L84).
- `Assets/Code/Services/Shared/Avatars/AvatarData.cs` `SetCells` (L564-613): a body cell is never deactivated by health any more; colour = lerp(ghost colour, `_skinBackgroundColor`, lit). Ghost colour = body colour pulled toward `AvatarRingStyle`'s dim (`AvatarRingStyle.cs` L34-37) - history says alpha-only encoding was invisible for the ring, so darken, don't just fade. **Shadow cells** keep today's behaviour (a ghost casts no shadow).
- `AvatarController.UpdateWholeness` (L847-868) and `MinWholeness` (L186-193): keep; revisit `MinWholeness` only if 1 HP looks unreadable by eye.
- `Shatter Effect` off path (single square to `FadedAlpha`) unchanged.
- Fix stale comments in passing: "64 cells"/"8x8"/"128 objects" (`ShatterGridMath.cs` L26, `AvatarData.cs` L47/L53, `Services/Game/CLAUDE.md` L186, `Services/Shared/Avatars/CLAUDE.md`), hitbox 0.4 → 0.3 (`AVATAR_HUD_HISTORY.md` L17-19, avatars CLAUDE.md).
- Tests: `Assets/Code/Services/Shared/Tests/ShatterGridMathTests.cs` - lit amount monotone in wholeness, count of fully-lit cells matches rank order, all cells present at wholeness 0.

## 2. Dash floor → epsilon

- `Assets/Plugins/BH.SDK/Rules/AvatarRules.cs:75` `MinDashFraction` → a small epsilon constant (e.g. `1e-4f`), rewrite comment :57-71 (why: author decision, a near-cursor tap should still dash).
- `AvatarMovement.ResolveDashFraction` (:129-135) / `StartDash` (:251-254) keep their shape; check that a near-zero fraction gives ≥ 0 duration and the `ExposedSinceDash` gate still limits spam to every other sampled frame.
- `AvatarController.Dash` (:434-454) - no change beyond the constant.
- Warm bot uses the floor (`WarmBake.cs` :812, :903, :1128-1132, :1467, :1548-1552; `WarmMath.cs:475-477`) - verify it still behaves (reach search may now consider tiny dashes; cap work if it explodes).
- Tests: `UnityExtensions/Tests/AvatarDashReachTests.cs` (:80, :90-94, :165, :181, :194), `GamePlayer/Tests/WarmMathTests.cs:862` - rewrite to the new floor.

## 3. Knockback 10 u → 7.5 u

- `AvatarRules.cs:144` `DamageTime` 0.2 → 0.15; comment :129-138 gets the new rationale (7.5 u = full dash length; 6 u by speed was rejected as a nudge, this keeps the speed). `DamageTimeout` (1 s) unchanged → `BotCorpusTests.cs:78-89` untouched.
- `WarmBake.cs:1161-1166` comment, `ReflexBotSettings.cs:237-249`, `PickReflexTargetJob.cs:101-112` - update any "10 u" wording/assumptions.
- Tests: `AvatarRulesTests` (DamageTime pin), `TheDamageTimeout_OutlastsTheKnockback`, `AvatarMovementTests.cs` :277-354, `AvatarMovementStateTests.cs` :80-164, `AvatarPausedClockTests.cs`, `AvatarDashGateTests.cs:160`.

## 4. Mouse release stops - remove `CursorReturn`

> **Reversed after execution, inside the same unreleased generation 2.** `CursorReturn` came back PER
> DEVICE: `KeyboardMouseControlsSettings.CursorReturn` (default on) and
> `TouchscreenControlsSettings.CursorReturn` (default off), so what releasing a pointer does is a
> setting, not a rule. `Docs/Issues/CONTROLS_HISTORY.md` has the reason; the steps below are what
> was executed first.

- `ControlService.RestCursor` (`Assets/Code/Services/Shared/Controls/ControlService.cs` :518-545): always the return branch (target = avatar, `FromDirection(zero, dash)`), delete the chase branch. Touch goes through the same path - intended.
- Remove the member from `Assets/Plugins/BH.SDK/Models/SettingGroups/Controls/CommonControlsSettings.cs` (:44-47, :61), its key from `Models/Names.cs`, `Tests/MockData.cs`, the toggle from `Assets/Code/Services/Root/Views/Controls/ControlsCommonView.cs` (:55, :65) and its `.uxml`, the UI string keys (en/ru yaml + `localization-sync` skill).
- **Versioning - fold into the unreleased gen 2 bump** (`Versions/V1/UserSettingsV1.cs`, `UserSettingsV1ToV2.cs`, `Tests/UserSettingsMigrationTests.cs`, all uncommitted now). The V1 snapshot must freeze the old controls shape: follow `Versions/README.md` - a `CommonControlsSettingsV1` (and whatever parent chain up to `UserSettingsV1` the generator needs), migrator drops the field. Update the `Tutorial` summary in `ModelGenerations.cs` to name both changes. Do NOT take generation 3 for this.
- `Docs/Issues/CONTROLS_HISTORY.md`: record the removal and why. `DocsPublic/*/docs/1_game/3_controls.md` if it mentions the option.
- Tests: migration test that a V1 file with `CursorReturn=false` loads; a `ControlService` test (if one exists for `RestCursor`) that release zeroes input.

## 5. Dash tint

- `AvatarSkinState.cs` (:28-34, defaults :74-84): new `colorDashBody`. Code default derived from `colorBackground`: OKLab hue moved toward the dash trail's 263° (comment :55-65), slightly lighter. Reuse the existing OKLab helper (grep; don't write a new one).
- Asset `Assets/Settings/Game/AvatarSettings.asset` `_fallbackSkin` needs the value - **ask the author** before writing it (unity-assets rule), or set through the Editor with permission.
- `AvatarController.Settings` (:906-949): `dashTintFadeTime` (cosmetic, not `AvatarRules`). `AvatarRunData.cs` (next to `renderDashEffect` :46, default ~:124): `dashTint` [0,1]. `AvatarController.UpdateAvatar` (~:654-657): 1 while `inDash`, fading after.
- `AvatarData.SetRun` (:472): body colour = lerp(`_skinBackgroundColor`, `colorDashBody`, dashTint) before `SetCells`; shadow untouched. Works with ghost cells (tint the lit colour).
- Record in `AVATAR_HUD_HISTORY.md` that dash tint is a deliberate exception to "body does not change colour" (damage flash stays removed).

## 6. Zen with damage + separate No collision

- `Assets/Code/Services/Shared/GameCycleService.cs` `ProcessDamage` (:94-105): if `Immortality` → honour `DamageTimeout`, emit `_gameDamage`, `BlockDamage(AvatarRules.DamageTimeout)`, skip decrement/death. Check `HitboxRingMath` immortal path (24 segments) and `GetAliveProgress` stay fine with `LifeCount == 0`; the grid (§1) must not erode in Zen.
- New `NoCollision` on `LevelPlayerInfo` (`Assets/Code/GamePlayer/Models/LevelPlayerInfo.cs`): `GameAvatarService.cs:160-161` passes radius 0 to `UpdateOverlap` when set (same mechanism as i-frames).
- `RunProfile` (`Assets/Plugins/BH.SDK/Models/Statistics/RunProfile.cs`) gains `NoCollision` in its key → **this is an existing on-disk model: Statistics domain bumps to gen 3** (`ModelGenerations` new constant, `Current` moves, snapshot + migrator defaulting false), per `Docs/VERSION-BUMP.md`. If the executor finds the last-chosen lives option persisted in `UserSettings`, a persisted no-collision choice folds into gen 2 like §4.
- Launch arg `--no-collision`: `Assets/Code/Services/Shared/Launch/LaunchArgsParser.cs` (near :151-153, :317-319), `Docs/LAUNCH-ARGUMENTS.md`, `DocsPublic/{en,ru}/docs/1_game/12_launch-arguments.md`.
- UI: toggle next to the lives selector in the menu level view (key family `menu_levelview_options-*`), and in level settings next to `settings_level-settings_zen-option` if the lives choice lives there too. New keys + hint in `DocsPublic/game/{en,ru}.yaml`, `hint_menu_level-lives` rewritten (`kostya-churakov-style` skill for hint text), `localization-sync` skill. Read `Assets/Addressables/CLAUDE.md` first. `.uxml/.uss` placement per `.claude/rules/ui-toolkit.md`.
- `GameResultView.cs:144-160`: show no-collision in the run's mode line.
- `BackgroundBotService.cs:195-198` comment becomes true - no change.
- Tests: `GameCycleService` Zen hit → damage emitted, lives unchanged, no death; timeout respected. RunProfile equality/migration tests.

## Docs (every language, DocsPublic first per its rule 5)

- `DocsPublic/{en,ru}/docs/1_game/6_avatar.md`: shortest dash row (:26, :41-45, :65-69, :111), knockback distance, body = ghost grid (:87-98), dash tint.
- `7_damage.md` (:13 shove 7.5 u / 0.15 s, :26-29 Zen takes hits, :31), `2_playing-levels.md:72`, `0_quick-start.md:29`, `10_statistics.md` (Zen hits, no-collision profile), `3_controls.md`.
- `Docs/Architecture/AVATAR_MOVEMENT.md` (constants table + fix stale `SpawnTime` 0.2→0.3 at :85), `Docs/Issues/*MOVEMENT_HISTORY*` new section for both constant changes.
- `compare-translations` skill on each touched page.

## Consequences the author owns

- **Bot corpus re-baseline**: dash floor and knockback both change a frozen balance constant → corpus runs before/after are not comparable (MOVEMENT_HISTORY §19). Run it in the ParrelSync clone.
- SDK changes → `roslyn-rebuild` not needed (no Roslyn source touched) but a Unity refresh is; `sv`/`mg` bumps via `version-bump` skill when releasing.

## Verification

- Headless SDK: `dotnet test Assets/Plugins/BH.SDK/Tests/BH.SDK.Tests.csproj` (migration, RunProfile, AvatarRules).
- Unity MCP, Pinpoint assemblies after `refresh_unity` + domain reload: SDK UnityExtensions tests, `Services.Shared` tests, `GamePlayer` tests (Warm). Report numbers; confirm the total moved.
- By hand (author):
  1. Play any level with 3+ lives; take hits → cells go dark, square outline stays whole, count of lit cells readable at a glance; 1 HP obvious.
  2. Dash with cursor right next to the avatar → dash fires; body flashes bluer, fades.
  3. Take a hit → shove ≈ one full dash length.
  4. Mouse Absolute/Relative with hold: release button → avatar stops dead (`Stop On Release`, on by default). Touch walks on by default (`Stop On Lift` off).
  5. Zen: hits knock back, shield ring shows, no death; result screen counts hits. No-collision toggle / `--no-collision`: bullets pass through, stats filed under separate profile.
  6. Old `settings.json` from 1.0.0 with `CursorReturn` loads without errors.

## Outcome (2026-09-28)

Executed. Deviations, each agreed with the author mid-execution:

- **No-collision statistics folded into generation 2, not 3.** `LevelStatistics` moved to
  `ModelGenerations.Tutorial` alongside `UserSettings` (gen 2 was still unreleased), with
  `Versions/V1/LevelStatisticsV1` + `RunProfileV1` and `LevelStatisticsV1ToV2`. `RunProfileV1` is a
  hand-written struct like the live one; `BlobPrimitives`/`JsonPrimitives` carry its codecs, so the
  Roslyn generator needed no change and no rebuild.
- **Dash floor = `AvatarRules.ArrivedDistance` of reach** (the epsilon with a meaning: a target
  nearer than that is one the avatar already stands on).
- **Ghost cells**: `GhostDarken` 0.6 towards `AvatarRingStyle.HitboxDim`, `GhostAlpha` 0.45; weights
  trimmed to 0.8 / 0.12 / 0.08. Tunable by eye.
- **`AvatarSettings.asset`** got `colorDashBody`, `dashTintFadeTime`, `dashTint` written through the
  Editor with the author's permission. `AvatarSkinState.GetDashBody` still falls back to the default
  for a zero colour.
- A parallel session reshaped the controls snapshot (`CommonControlsSettingsV1` etc.) on top of this
  plan's; the migrator's controls half is theirs now.

Closed after the first report, with the author's permission:

- The 15 keys the YAML no longer has (`settings_controls-common_cursor-return` and 14 from the
  parallel controls rework) were removed from the string table - scripted `RemoveEntry` rather than
  the menu item, whose confirmation dialog would block the Editor under MCP.
- `Services.Shared.Tests`' `GameCycleServiceTests` pins Zen (hit emitted, no life spent, no death,
  timeout honoured) and the lives path; `LevelPlayer` is only read by `Initialize`, so a null one
  is enough.

Left open: the bot corpus re-baseline (both constants moved) - the author's run.
