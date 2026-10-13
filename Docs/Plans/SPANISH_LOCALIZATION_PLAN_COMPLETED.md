# Spanish localization plan

**Goal**: the game ships neutral Spanish (`es`) as a sixth translated UI language: a fully translated
`DocsPublic/game/es.yaml`, the public site in Spanish (`DocsPublic/es/`, `frontend/es.yaml`), hint links on `/es/`,
and the same test locks `ja`/`ko` have.

## Context

- Template: commit `143f0e88` ("add korean support") and `Docs/Plans/KOREAN_LOCALIZATION_PLAN_COMPLETED.md` -
  read it including its execution record; every generic trap there applies. Spanish is the Korean run **minus
  step A (fonts)** and minus everything CJK.
- Scope decided by the author: plumbing + full UI translation + full site. Variant: **neutral `es`** (one code,
  `tú`, vocabulary understood in Spain and Latin America).
- Already there, measured (no change needed):
  - `LocalizationService.cs:58` maps `SystemLanguage.Spanish` -> `"es"`.
  - Fonts: JetBrains Mono (UI, `Style.uss:8`) and every UniText preset cover `á é í ó ú ü ñ Á É Í Ó Ú Ü Ñ ¿ ¡`
    (fontTools cmap check). No font, atlas, `PanelTextSettings` or `CJKFallbackStack` change.
  - `LanguageLabels` goes through `CultureInfo` and capitalises: `es` -> `Español (es)`.
  - `HanScript.Tag("es")` null, `SettingsApplier.FrontHanFamily` untouched.
  - Smart Format `PluralRules.cs:63` has `{"es", DualOneOther}` = the `en` rule: `es` copies `en`'s three-form
    shape (`{0:plural:sin pistas|1 pista|{} pistas}`).
  - `batches.py` is generic (`batches.py es split|merge|sheet`); `split` needs `es-glossary.md` to exist first.
  - SDK level text has no language list - nothing in BH.SDK changes. No Rule 11 bump, no asmdef.
- `LocalizationStyleTests` rules Spanish typography collides with: no `«»` (straight quotes), no `–`/`—` (no
  dialogue dash), no `;`, no line ending in `.`. `¿ ¡` are not checked - required in `es`. `IsCjk` must NOT
  include `es`.
- `HintSiteLinksTests` flips the expected link segment to `/es/` the moment `DocsPublic/es/` exists: translate the
  UI with `/en/` links, switch once after the site lands (F7).
- **Permissions (Rule 7)**: every Unity mutation (asset creation, `execute_code`, Play mode) needs the author's
  explicit OK; `Import/Export Strings` and test runs are standing exceptions. Ask once per group (C1-C2, F8 asset
  edit, G), proceed with the rest meanwhile. Never commit (Rule 2), DocsPublic included.

## Decisions (defaults)

| Question | Default |
|---|---|
| Address | `tú`, singular only (no `vosotros`/`ustedes`); imperative `Haz clic`, `Arrastra`, `Selecciona` |
| Buttons, menu items | Infinitive (`Guardar`, `Aplicar`, `Eliminar`) - the Spanish software convention |
| Capitalisation | Sentence case everywhere, even where `en` is Title Case; capitals keep accents (`Él`, `Á`) |
| Vocabulary | Neutral: `archivo` (not `fichero`), `equipo`/`PC` (not `ordenador`/`computadora`), `hacer clic`/`pulsar` a key, `celular` avoided (`móvil`/`teléfono`) |
| Loanwords | Glossary decides; prefer what Unity's Spanish UI and the ES osu!/Geometry Dash communities use (`capa`, `fotograma clave`, `línea de tiempo`, `prefab`, `hitbox`) |
| Punctuation | `¿…?` `¡…!` required; straight quotes; `...` as `en`. House rules as `en`: no line closes with `.`, no `;`, no dashes (` - ` spaced hyphen) |
| Five labels | `Recomendación:` `Consejo:` `Conviene saber:` `Advertencia:` `Precaución:` - same colours, same bold, colon inside `<b>` (match `en`'s exact label set from TEXT-STYLE §2) |
| `More:` | `Más:` |
| Plurals | `en` shape: zero/one/other |
| Gender | Avoid addressing the player with gendered adjectives (`listo/lista`): rephrase |
| Native name in dropdown | `Español (es)` from `CultureInfo` |
| Stores | Steam: one `Steam (es)` block, posted to both "Spanish - Spain" and "Spanish - Latin America". Google Play: `<es-ES>` and `<es-419>`, same text |

## Files

Created:
- `Assets/Addressables/Localization/Spanish (es).asset`, `Assets/Addressables/Strings/Strings_es.asset`
  (+ Addressables group `Localization-String-Tables-Spanish`)
- `DocsPublic/game/es.yaml`, `DocsPublic/game/es-glossary.md`, `DocsPublic/frontend/es.yaml`, `DocsPublic/es/**`

Modified (main ones):
- `Assets/Code/Services/Shared/Build/SiteLinks.cs` (`SiteLanguages`), `Assets/Settings/Build/CommunityLink_docs.asset`
- Tests: `Shared/Tests/LanguageLabelsTests.cs`, `Services/Shared/Tests/{LocalizationGlossaryTests,SiteLinksTests,
  CommunityLinkUrlTests}.cs`
- `Assets/Addressables/TEXT-STYLE.md`, `Helpers/Localization/{README.md,review_prompt.md,batches.py docstring}`
- Docs in step H

## Steps

### B. Code and tests

No production code change besides `SiteLinks` (F8). Pin the decisions (three attributes each, `VeryEasy`):
- `LanguageLabelsTests`: `es` -> `Español (es)`, `es-ES` -> `Español (es-ES)`, `es-419` -> check (verify the real
  `CultureInfo` output in the Editor via a test run before fixing the expectation).
- `HanScriptTests`: `es` -> `Tag` null (a Latin locale never reorders Han).
- `LocalizationStyleTests`: no change (`es` is not CJK).

### C. The `es` locale (Unity)

1. *(permission)* `Locale.CreateLocale(new LocaleIdentifier("es"))` -> `Assets/Addressables/Localization/Spanish (es).asset`,
   `LocalizationEditorSettings.AddLocale`, `FallbackLocale` metadata -> `English (en)`. Confirm APIs with `unity_reflect`;
   copy what the KO run did. One `execute_code`: mutate, `SaveAssets`, verify on disk.
2. *(permission)* `StringTableCollection` `e8e08775e57045841a1ff26de2b75100` `.AddNewTable(new LocaleIdentifier("es"))`;
   check `Strings_es.asset` is in its Addressables group.
3. `Tools/Localization/Export Strings (table → YAML)` (`localization-sync` skill). Check: `es.yaml` has every key of
   `en.yaml`, all empty; other YAMLs unchanged except a possible sort-only diff (verify line-set identical).
4. Pinpoint assemblies `Shared.Tests`, `Services.Root.Tests`, `Services.Shared.Tests` green before D.

### D. House style, glossary

1. `Assets/Addressables/TEXT-STYLE.md`: `## 11. Spanish`, same table shape as §10 (Register, Loanwords, Punctuation,
   No full stop, No semicolon, No dash, Ellipsis, five labels, Kept in Latin, Technical names, Links, Length,
   Plurals) filled from the Decisions table; state `¿ ¡` required, `«»` and the dialogue dash refused by the test;
   one labelled-paragraph example, one `Más:` line. Section 1's punctuation bullet points to 8-11.
2. `DocsPublic/game/es-glossary.md`: same shape as `ko-glossary.md` (`| en | es | kind | note |`), same `en` column,
   notes in Spanish; keep every split `ru.yaml` makes; each `strict` term occurs in `en.yaml`. Strict match is
   case-insensitive whole word - pick strict `es` forms that survive Spanish plural/gender inflection, or make the
   row `loose`.
3. `LocalizationGlossaryTests`: `[TestCase("es")]` (cases are explicit, not discovered); check the shared `Exempt`
   list fits `es`.
4. `Helpers/Localization/review_prompt.md`, `README.md`, `batches.py` docstring: name `es` beside `zh`/`ja`/`ko`;
   TEXT-STYLE section 11 for `es`.
5. Tests green with `es.yaml` still empty.

### E. Translate the UI (`es.yaml`)

Same loop as the Korean run, with `batches.py es`:
1. `split`; labels first, hints last (the script's order).
2. Draft by subagent with `es-glossary.md`, TEXT-STYLE §11, `en` + `ru`. Short labels: aim for no wider than `en`
   (Spanish runs ~25% longer - abbreviate or pick shorter synonyms for buttons, tabs, column heads). New recurring
   term -> glossary first. Links keep `/en/`. Scratch checker per batch mirroring the parity/style/glossary tests
   plus: `?`/`!` without its opening `¿`/`¡`, `«»`, a closing `.`, Title Case, `vosotros` forms.
3. `merge` -> `Import Strings (YAML → table)` -> `LocalizationParityTests`, `LocalizationStyleTests`,
   `LocalizationGlossaryTests`, `HintSiteLinksTests`, `StringsYamlParityTests` green before the next batch.
4. Label consistency pass over all labels at the end.
5. Independent review per group of batches by fresh subagents: reviewer + back-translator (sees `es` only) into
   `Temp/es/back_NN.yaml`. Merge before the Editor closes (Unity wipes `Temp/`). Reject "use an em dash/guillemets"
   findings - the house rule wins.
6. `sheet` -> `Temp/es/review.csv`; list meaning-changing back translations for the author. Coverage = 100%.

### F. The site in Spanish (`DocsPublic/`)

Follow `DocsPublic/CLAUDE.md`; load its `bullet-hero-text-style` skill before writing pages.
1. `bullet-hero-text-style/SKILL.md`: a **Spanish (`es`)** bullet next to the Korean one (TEXT-STYLE §11 adapted to
   markdown), plus the quotes line. Carry the Spanish style points into every language's `style-guide` page
   (table column included), as the KO run did.
2. `frontend/es.yaml`: every key of `frontend/en.yaml`; plural keys need every `Intl.PluralRules('es')` category -
   verify with `node -e "console.log(new Intl.PluralRules('es').resolvedOptions().pluralCategories)"` (current CLDR
   has `one many other`).
3. `es/tags/*.md` - one per tag of `ko/tags/`.
4. `es/` pages: mirror every file of `en/` (152) at the same path, translated from `en` with `ru` as cross-check,
   by folder-sized subagent batches. Keep links, code, `{{v:…}}`, `{{ui:…}}`, tags and filenames; rewrite anchors
   to Spanish headings by position. Then `compare-translations` per folder against `en`.
5. Language lists: `DocsPublic/CLAUDE.md` (rules 2, 4, Layout), `README.md`, `compare-translations/SKILL.md`,
   `game/README.md` (file list + "Spanish follows es-glossary.md"), pages enumerating languages in every language
   (`grep -rl "ko-glossary\|한국어\|Korean" DocsPublic/en` - `notes/cookie-policy.md`, `notes/translating.md`,
   `notes/writing-pages.md`, each `style-guide`), `notes/ai.md` (Spanish translation is AI-made too). After touching
   a `zh/` page, rerun `Helpers/Localization/zh_hant.py`.
6. Frontend verification per `DocsPublic/CLAUDE.md`: `pnpm lint && pnpm build`, `0 unresolved wiki link(s)`;
   check `nginx.langs.conf` carries `es` (report if not - frontend repo is out of scope); restore the frontend's
   `content` submodule after.
7. Link switch: `es.yaml` `https://bullethero.space/en/` -> `/es/` (scripted, through `batches.py`'s writer or the
   table + Export), hint link texts -> Spanish page titles, `Import Strings`, `HintSiteLinksTests` green.
8. `SiteLinks.SiteLanguages` += `"es"`; *(permission)* `CommunityLink_docs.asset` += `es` ->
   `https://bullethero.space/es/docs` through the Editor (read `.claude/rules/unity-assets.md`; revert-and-reimport
   trap); `SiteLinksTests` `es`, `es-ES` -> `/es/download`; `CommunityLinkUrlTests` list += `es`.

### G. In-game check *(permission: Play mode)*

`settings.json` `"lang":"es"`, restore afterwards. `ScreenCapture.CaptureScreenshot`: main menu, every settings tab,
level editor (inspector, timeline incl. the tab abbreviations, hierarchy, command palette), a window hint, sandbox,
language dropdown (`Español (es)`). Look for: clipping and labels wrapping (Spanish is longer - the main risk),
missing accents, `?`/`!` without opening marks, English leftovers. Fix by shortening `es` values; touch `.uss` only
if `en`/`ru` are also wrong. Log: `Set UI locale: es`; no Han reorder (expected).

### H. Documentation (repo side)

- `Docs/Architecture/LOCALIZATION.md`: source list (:13), file tree (:41-55), ship list (:57), fallback sentence,
  `## 9e. Spanish` (glossary, §11 style, punctuation collisions with the test, plurals = `en` shape, links).
- `Assets/Addressables/CLAUDE.md` (`zh`, `ja`, `ko` -> + `es`), `Assets/Code/Services/Root/CLAUDE.md` summary line,
  `Assets/Code/Shared/Localization/CLAUDE.md` if it lists locales.
- `.claude/skills/changelog/SKILL.md`: `Steam (es)` block + table row (both Steam Spanish languages), `<es-ES>` and
  `<es-419>` in the Google Play box and text, `es` in the shipped-language sentence, a voice bullet, the DocsPublic
  changelog page list.
- Rename `Docs/Plans/SPANISH_LOCALIZATION_PLAN.md` -> `_COMPLETED` with an execution record.

## Verification

- After B, C, D, every E batch and F7-F8: Pinpoint assemblies `Shared.Tests`, `Services.Root.Tests`,
  `Services.Shared.Tests`. Refresh and wait for the domain reload before each run; report real numbers (EditMode
  "did not start within timeout" right after a run - fire it again).
- Coverage: non-empty `es` values / total keys = 100%.
- Site: frontend build clean; `/es/docs`, `/es/docs/game/controls`, a `5_changelog` page and a tag page open.
- G screenshots to the author.
- **Author by hand**: Play with `"lang":"es"` and with system language Spanish (`"lang"` empty) - menu -> settings ->
  editor -> a hint -> its `Más:` link opens `bullethero.space/es/…`; dropdown shows `Español (es)`; scan buttons and
  tabs for clipping; site pages in a browser.

## Out of scope

- Native review of `es.yaml` / `es/` (author: proofreader from `review.csv`).
- Separate `es-ES` / `es-419` variants.
- Store listings in Spanish; back-filling old `CHANGELOG.md` blocks; frontend repo changes.
- Relaxing `LocalizationStyleTests` for Spanish typography (`«»`, dialogue dash).
- Key renames or `en` wording changes found along the way - list them for the author.
- The Japanese plan's pending step G and its `_COMPLETED` rename.

## Execution record (2026-10-13)

**Done: B-H. The native review is the author's (`review.csv`).**

- **B.** `LanguageLabelsTests` `es`/`es-ES`/`es-419` -> `Español (...)` (as `CultureInfo` returns it), `HanScriptTests`
  `es` -> null.
- **C.** Locale `Spanish (es)` with `FallbackLocale` -> `English (en)`, table `Strings_es` in its own Addressables
  group. Export: `es.yaml` 3631 empty keys, no other YAML moved.
- **D.** TEXT-STYLE §11; `es-glossary.md` (346 rows, same `en` column as `ko`, 40 strict). One row changed kind:
  Collection is `loose` (the plural `colecciones` loses the accent). Strict cells shortened to what every inflected
  form shares: Keyframe `clave`, Timeline `de tiempo`, Snap `ajust`, Beat Segment `segmento`.
- **E.** 41 batches by subagents, each through a scratch checker mirroring the parity, style and glossary tests plus
  `¿¡`, guillemets and `vosotros`. Review by 5 fresh subagents (by scope): 8 + 86 + 14 + 11 + 22 fixes (meaning,
  term, label quotes, length, a uniform infinitive mood for command tooltips in `editor_*`). Back translation of all
  511 hints, compared to `en` by another subagent: 10 differences, 1 real error, fixed. Consistency pass: Workshop
  item `artículo del Workshop`, `Abrir en modo prefab`, `Caché de fuentes`, `TOCAR`. Coverage 3631/3631.
- **F.** 153 pages + `frontend/es.yaml` (`one`/`many`/`other`) by 10 subagents; 36 anchors rewritten to Spanish
  headings by position (one left: the `#Anchor` example in `writing-pages`). UI labels quoted as plain inline code
  take their `es.yaml` value, as `ru`/`ko` do. Spanish added to the language lists of the five notes pages in every
  language, `zh-Hant` regenerated. Links: 103 switched to `/es/`, 40 link texts retitled to the Spanish page title,
  plus the publishing help URL and one `<u>` link. `Preparar la pista de audio` is the page title (the glossary's
  Audio Track), so the hint links satisfy the strict Track row. Frontend: `pnpm lint` 0, `pnpm build` 0, 1085 pages
  prerendered, no unresolved wiki link; `content/` restored. `nginx.langs.conf` is generated by the build and gitignored.
- **F8.** `SiteLinks.SiteLanguages` += `es`, `CommunityLink_docs.asset` += `es` (through the Editor), tests added.
- **G.** Play mode with `"lang":"es"` (restored to `ru` after): log `Set UI locale: es`. Main menu, settings
  (General, Gráficos) render Spanish with accents and no clipping; the dropdown reads `Español (es)`. The editor and
  sandbox were not driven (no UI automation without the bullet-hero MCP).
- **Tests:** `Shared.Tests` + `Services.Root.Tests` + `Services.Shared.Tests` 2239/2239.

For the author:
- `mouse`: the file says `ratón` everywhere (Spain); Latin America says `mouse`. One word, flip all or none.
- `por defecto` (16 keys) vs the glossary's `predeterminado` (60).
- Command tooltips: `editor_*` are infinitives now; about 14 `settings_*` tooltips are still imperatives.
- Site vs UI: autosave is `Autoguardado` in the UI, `guardado automático` on the site (and in an anchor).
- `frontend/es.yaml` `meta.locale` is `es-ES`; decimals are commas on the site.
- `en` source issues the translators met: `menu_quit-window_description` "Are you want to quit game?";
  `sandbox_tutorial_idle_body` "Six steps" lists five; `field_common_tilling` "Tilling"; "Fillment";
  `hint_level_play_body` and `10_level-settings.md` name an "auto-level" option that does not exist;
  `hint_settings_interface-stats-alignment-y` contradicts its tooltip (0 top vs 0 bottom);
  `hint_settings_game-editor_body` vs `-autosave` disagree on overwriting the level;
  `4_server/3_advanced-hosting.md` still says publishing waits for a post-1.0.0 update.
- `es/docs/2_editor/5_workflow/7_ai-assistant.md` and `4_craft/7_pictures-from-shapes.md` were translated while
  another session was editing their `en` source - run `compare-translations` on both once that work lands.
