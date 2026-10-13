# Portuguese localization plan

**Goal**: the game ships Brazilian Portuguese under the code `pt` as a seventh translated UI language: a fully
translated `DocsPublic/game/pt.yaml`, the public site in Portuguese (`DocsPublic/pt/`, `frontend/pt.yaml`), hint
links on `/pt/`, and the same test locks `es`/`ko` have.

## Context

- Template: commit `674c6dfc` ("add spanish translation") and `Docs/Plans/SPANISH_LOCALIZATION_PLAN_COMPLETED.md` -
  read it including its execution record; every trap there applies. Portuguese is **the Spanish run with `es` -> `pt`**:
  no fonts step, nothing CJK. The Korean plan (`KOREAN_LOCALIZATION_PLAN_COMPLETED.md`) carries the generic traps.
- Scope decided by the author: plumbing + full UI translation + full site. Variant: **Brazilian Portuguese, code `pt`**
  (no region in the locale, YAML, URL; `você`, Brazilian vocabulary and spelling, post-1990 orthographic agreement).
- Already there, measured (no change needed):
  - `Assets/Code/Core/Services/LocalizationService.cs:59` maps `SystemLanguage.Portuguese` -> `"pt"`.
  - Fonts: every Latin source in `Assets/Art/Fonts/Sources` (JetBrains Mono, Roboto, AdventPro, ComicRelief, Oi, Play,
    PressStart2P, RubikStorm, Tiny5) covers `ã õ ç â ê ô à á é í ó ú ü º ª` and capitals (fontTools cmap check).
    No font, atlas, `PanelTextSettings` or `CJKFallbackStack` change.
  - Smart Format `PluralRules.cs:100` has `{"pt", DualOneOther}` = the `en` rule: `pt` copies `en`'s three-form shape
    (`{0:plural:sem faixas|1 faixa|{} faixas}`). The explicit zero form also sidesteps CLDR `pt` treating 0 as `one`.
  - `Intl.PluralRules('pt')` categories: `one many other` (checked in node) - for `frontend/pt.yaml`.
  - `batches.py` is generic (`batches.py pt split|merge|sheet`); `split` needs `pt-glossary.md` first.
  - `HanScript.Tag("pt")` null. SDK level text has no language list - nothing in BH.SDK changes. No Rule 11 bump, no asmdef.
- `LocalizationStyleTests` collisions: no `«»`/`“”` (straight quotes), no `–`/`—`, no `;`, no line ending in `.`.
  `IsCjk` must NOT include `pt`.
- `HintSiteLinksTests` flips to `/pt/` the moment `DocsPublic/pt/` exists: translate the UI with `/en/` links, switch
  once the site lands (F7).
- **Permissions (Rule 7)**: Unity mutations (locale/table creation, `execute_code`, `CommunityLink_docs.asset`, Play
  mode) need the author's OK; `Import/Export Strings` and test runs are standing exceptions. Ask once per group (C1-C2,
  F8 asset edit, G), proceed with the rest meanwhile. Never commit (Rule 2), DocsPublic included.

## Decisions (defaults)

| Question | Default |
|---|---|
| Address | `você` with 3rd-person verb forms; no `tu`, no `vocês` for the player; imperative `Clique`, `Arraste`, `Selecione` |
| Buttons, menu items | Infinitive (`Salvar`, `Aplicar`, `Excluir`) - Brazilian software convention; command tooltips in `editor_*` infinitive too (the `es` run's final choice) |
| Capitalisation | Sentence case everywhere, even where `en` is Title Case |
| Vocabulary | Brazilian: `arquivo`, `tela`, `salvar`, `excluir`, `mouse`, `celular`/`telefone`, `baixar`, `configurações`; never PT-PT `ficheiro`, `ecrã`, `guardar`, `rato`, `telemóvel`, `transferir` |
| Loanwords | Glossary decides; prefer what Unity's PT-BR UI and BR osu!/Geometry Dash communities use (`camada`, `quadro-chave`, `linha do tempo`, `prefab`, `hitbox`) |
| Punctuation | Straight quotes; `...` as `en`; house rules as `en`: no closing `.`, no `;`, no dashes (spaced ` - `) |
| Five labels | Match `en`'s exact label set from TEXT-STYLE §2, same colours, bold, colon inside `<b>` (e.g. `Recomendação:` `Dica:` `Bom saber:` `Aviso:` `Cuidado:` - confirm against §2 and the `es` set) |
| `More:` | `Mais:` |
| Plurals | `en` shape: zero/one/other |
| Gender | Rephrase around gendered adjectives addressing the player (`pronto/pronta`) |
| Native name in dropdown | `CultureInfo` output (expected `Português (pt)`), pinned by test after checking in the Editor |
| Stores | Steam: one `Steam (pt)` block posted to "Portuguese - Brazil" only. Google Play: `<pt-BR>` |

## Files

Created:
- `Assets/Addressables/Localization/Portuguese (pt).asset`, `Assets/Addressables/Strings/Strings_pt.asset`
  (+ Addressables group `Localization-String-Tables-Portuguese`)
- `DocsPublic/game/pt.yaml`, `DocsPublic/game/pt-glossary.md`, `DocsPublic/frontend/pt.yaml`, `DocsPublic/pt/**`

Modified (main):
- `Assets/Code/Services/Shared/Build/SiteLinks.cs` (`SiteLanguages`), `Assets/Settings/Build/CommunityLink_docs.asset`
- Tests: `Shared/Tests/{LanguageLabelsTests,HanScriptTests}.cs`, `Services/Shared/Tests/{LocalizationGlossaryTests,
  SiteLinksTests,CommunityLinkUrlTests}.cs`
- `Assets/Addressables/TEXT-STYLE.md`, `Helpers/Localization/{README.md,review_prompt.md,batches.py docstring}`
- Docs in step H

## Steps

Each step mirrors the same-letter step of the Spanish plan; only what differs is spelled out.

### B. Code and tests
- `LanguageLabelsTests`: `pt`, `pt-BR`, `pt-PT` -> verify real `CultureInfo` output via a test run, then pin.
- `HanScriptTests`: `pt` -> `Tag` null. `LocalizationStyleTests`: no change.

### C. The `pt` locale (Unity)
1. *(permission)* `Locale.CreateLocale(new LocaleIdentifier("pt"))` -> `Portuguese (pt).asset`, `AddLocale`,
   `FallbackLocale` -> `English (en)`. Copy what the ES run did; one `execute_code`, `SaveAssets`, verify on disk.
2. *(permission)* `StringTableCollection` `e8e08775e57045841a1ff26de2b75100` `.AddNewTable(new LocaleIdentifier("pt"))`;
   `Strings_pt.asset` in its own Addressables group; `AddressableAssetSettings.asset`, `Localization-Locales.asset` updated.
3. `Export Strings (table → YAML)`: `pt.yaml` has every key of `en.yaml`, empty; other YAMLs line-set identical.
4. Pinpoint assemblies `Shared.Tests`, `Services.Root.Tests`, `Services.Shared.Tests` green.

### D. House style, glossary
1. `TEXT-STYLE.md` `## 12. Portuguese (Brazil)`, same table shape as §11, from the Decisions table; section 1's
   punctuation bullet points to 8-12.
2. `DocsPublic/game/pt-glossary.md`: shape of `es-glossary.md` (`| en | pt | kind | note |`), same `en` column, notes in
   Portuguese. Strict cells = what every inflected form shares (watch `ção`/`ções`, `-al`/`-ais`, accent loss in plurals:
   `camada(s)` fine, `coleção`/`coleções` -> `coleç` or `loose`).
3. `LocalizationGlossaryTests`: `[TestCase("pt")]`; check the shared `Exempt` list.
4. `Helpers/Localization/{review_prompt.md,README.md,batches.py docstring}`: name `pt` beside `es`; TEXT-STYLE §12.
5. Tests green with `pt.yaml` empty.

### E. Translate the UI (`pt.yaml`)
Spanish loop with `batches.py pt`: split; subagent drafts with glossary + §12 + `en` + `ru` (+ `es` as a Romance
cross-check for length/term choices); short labels no wider than `en` (PT-BR runs ~25-30% longer). Scratch checker per
batch: parity/style/glossary tests plus `«»`/`“”`, closing `.`, Title Case, PT-PT markers (`ficheiro`, `ecrã`, `rato`,
`guardar` as save, `telemóvel`, `tu` verb forms, `estás a` + infinitive). Merge -> `Import Strings` -> the five
localization tests green per batch. Label consistency pass. Independent review + back translation (`Temp/pt/back_NN.yaml`,
merge before the Editor closes). `sheet` -> `Temp/pt/review.csv`. Coverage 100%.

### F. The site in Portuguese (`DocsPublic/`)
Follow `DocsPublic/CLAUDE.md`, load `bullet-hero-text-style` first.
1. `bullet-hero-text-style/SKILL.md`: a **Portuguese (`pt`, Brazil)** bullet next to Spanish; style points into every
   language's `style-guide` page (table column included).
2. `frontend/pt.yaml`: every key of `frontend/en.yaml`, plural keys `one`/`many`/`other`; `meta.locale` `pt-BR`.
3. `pt/tags/*.md` - one per tag of `es/tags/`.
4. `pt/` pages: mirror every `en/` file at the same path, from `en` with `ru` cross-check, folder-sized subagent
   batches; keep links, code, `{{v:…}}`, `{{ui:…}}`, tags, filenames; anchors rewritten by position; UI labels in
   inline code take their `pt.yaml` value. Then `compare-translations` per folder.
5. Language lists: `DocsPublic/CLAUDE.md`, `README.md`, `compare-translations/SKILL.md`, `game/README.md`, the notes
   pages enumerating languages in every language (`grep -rl "es-glossary\|Español\|Spanish" DocsPublic/en`),
   `notes/ai.md`. After touching `zh/`, rerun `Helpers/Localization/zh_hant.py`.
6. Frontend: `pnpm lint && pnpm build`, `0 unresolved wiki link(s)`; restore `content/` after.
7. Link switch in `pt.yaml` `/en/` -> `/pt/`, link texts -> Portuguese page titles, `Import Strings`, `HintSiteLinksTests` green.
8. `SiteLinks.SiteLanguages` += `"pt"`; *(permission)* `CommunityLink_docs.asset` += `pt` ->
   `https://bullethero.space/pt/docs` through the Editor (`.claude/rules/unity-assets.md`, revert-and-reimport trap);
   `SiteLinksTests` `pt`, `pt-BR` -> `/pt/download`; `CommunityLinkUrlTests` += `pt`.

### G. In-game check *(permission: Play mode)*
`settings.json` `"lang":"pt"`, restore after. Screenshots: main menu, settings tabs, editor (inspector, timeline tab
abbreviations, hierarchy, palette), a hint, sandbox, dropdown. Look for clipping (main risk), missing `ã`/`ç`, English
leftovers, PT-PT words. If the bullet-hero MCP is connected, drive editor/sandbox through it (ES run could not).

### H. Documentation (repo side)
- `Docs/Architecture/LOCALIZATION.md`: source list, file tree, ship list, fallback sentence, `## 9f. Portuguese (`pt`)`.
- `Assets/Addressables/CLAUDE.md`, `Assets/Code/Services/Root/CLAUDE.md`, `Assets/Code/Shared/Localization/CLAUDE.md`
  where they list locales.
- `.claude/skills/changelog/SKILL.md`: `Steam (pt)` block + table row ("Portuguese - Brazil"), `<pt-BR>` in the
  Google Play tag list and text, `pt` in the shipped-language sentence, a voice bullet, the DocsPublic changelog list.
- Rename plan -> `_COMPLETED` with an execution record (+ items for the author: open term choices, `en` source issues).

## Verification

- After B, C, D, each E batch, F7-F8: Pinpoint assemblies `Shared.Tests`, `Services.Root.Tests`,
  `Services.Shared.Tests`; refresh and wait for the domain reload first; report real numbers.
- Coverage: non-empty `pt` values / total keys = 100%.
- Site: frontend build clean; `/pt/docs`, `/pt/docs/game/controls`, a `5_changelog` page, a tag page open.
- G screenshots to the author.
- **Author by hand**: Play with `"lang":"pt"` and with system language Portuguese (`"lang"` empty) - menu -> settings
  -> editor -> a hint -> `Mais:` link opens `bullethero.space/pt/…`; dropdown shows `Português (pt)`; scan buttons and
  tabs for clipping; site pages in a browser.

## Out of scope
- Native review (author, from `review.csv`); a separate `pt-PT` variant; store listings; old `CHANGELOG.md` blocks;
  frontend repo changes (`nginx.langs.conf` is build-generated); relaxing `LocalizationStyleTests`; `en` wording fixes
  (list them); the Japanese plan's pending step G.

## Execution record (2026-10-13)

**Done: B-H. The native review is the author's (`review.csv`).** The `Import Strings` run waited for the parallel
German session's `de` locale (the import refuses every file while a YAML has no table); it ran once that landed.

Ran in parallel with the German and French sessions (their plans carry the shared rules): no `Export` after C3,
shared files edited additively, `Temp/pt/check_pt.py` (a scratch copy of the parity, style and glossary tests plus
European-Portuguese markers) instead of a test run per batch.

- **B.** `LanguageLabelsTests` `pt`/`pt-BR`/`pt-PT` -> `Português (...)`, `HanScriptTests` `pt` -> null.
- **C.** Locale `Portuguese (pt)` with `FallbackLocale` -> `English (en)`, table `Strings_pt` in its own Addressables
  group. Export: `pt.yaml` 3631 empty keys, no other YAML moved. Tests 2243/2243.
- **D.** TEXT-STYLE §12; `pt-glossary.md` (346 rows, same `en` column as `es`, 40 strict; stems `nív`, `chave`,
  `do tempo`, `suaviza`, `encaix`; Collection loose as in `es`).
- **E.** 41 batches by 11 subagents; label consistency pass (25 values); review by 5 fresh subagents (12 + 10 + 20 +
  18 + 11 fixes: terms, agreement, quoted labels, calques); back translation of all 511 hints from the Portuguese
  alone, 23 flags, 18 rewritten. Advice is `sugestões`, collection entries `itens`, curve keys `quadro-chave`.
  Coverage 3631/3631. `Temp/pt/review.csv`: 3631 rows, 511 back translations, 132 reviewer notes.
- **F.** 153 pages + `frontend/pt.yaml` (`one`/`many`/`other`, `meta.locale` `pt-BR`) by 10 subagents into a staging
  folder, moved in at once with the link switch so `HintSiteLinksTests` never saw a half site. 37 anchors rewritten
  by position (one left: the `#Anchor` example in `writing-pages`). 104 hint links to `/pt/`, 25 link texts
  retitled to the page title, plus the publishing help URL. `Preparar a faixa de áudio` is the track page's title so
  the hint links keep the strict Track row. Portuguese in the language lists of `ai`, `writing-pages` and
  `style-guide` in every language (table column included), `zh-Hant` regenerated. Frontend: `pnpm lint` 0,
  `pnpm build` 0 (without the unfinished `fr/`), 1395 pages prerendered; `content/` restored.
- **F8.** `SiteLinks.SiteLanguages` += `pt`, `CommunityLink_docs.asset` += `pt` (through the Editor), tests added.
- **Import:** 10 files, only `pt` moved (3406 added + 225 changed = 3631); `de` and `fr` already matched the table.
- **G.** Play mode with `"lang"` = `pt`, then `de` and `fr` as the final check of all three (restored to `ru` after):
  log `Set UI locale: <code>` each time; main menu, settings General and Graphics, and the Graphics window hint render
  with accents, no clipping, the five-label colours and the `Mais:`/`Mehr:`/`Plus :` link; the dropdown reads
  `Português (pt)` / `Deutsch (de)` / `Français (fr)`. The editor and sandbox were not driven.
- **Tests:** `Shared.Tests` + `Services.Root.Tests` + `Services.Shared.Tests` 2261/2261, with `de` and `fr` in.
  Site with all three: `pnpm lint` 0, `pnpm build` 0, 1550 pages prerendered (155 each for `de`, `fr`, `pt`).

For the author:
- Steam Workshop is `Oficina Steam` (the glossary's Workshop = `Oficina`); unsure Steam's own pt-BR UI says so.
- `TOCAR` (tap) can read as "play" in Brazil; kept, as `es` keeps `TOCAR`.
- Decimals: pages mix `1,5` (Brazilian) and `1.5` (as `en`); the UI keeps `1.5`.
- Wider than `en`: `Arquivo compactado` (Archive), `Área de transferência`, `Anterior`/`Próximo`, `Ativado`/`Desativado`.
- `en` source issues met: `menu_quit-window_description` "Are you want to quit game?"; `sandbox_tutorial_idle_body`
  and `gv-1-1-0` say six steps, list five; `field_common_tilling` "Tilling"; `hint_level_play_body` "auto-level";
  `editor_publish-failure-help_*` "the developer" (singular); `hint_settings_interface-menu-background` carries
  history ("the older field"); `en/notes/terms-of-service.md` names `bullet-hero.com`; `3_advanced-hosting.md` vs
  `1_connecting.md` disagree on Workshop publishing; `7_publish-profiles.md` writes MiB literals that
  `3_advanced-hosting.md` takes from `values.yaml` as MB; several pages quote labels as plain code where a `{{ui:}}`
  key exists (`6_themes`, `16_library-and-collections`, `2_metadata-and-sharing`).
