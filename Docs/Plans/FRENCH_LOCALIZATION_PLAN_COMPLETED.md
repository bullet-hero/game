# French localization plan

**Goal**: the game ships French (`fr`) as a seventh translated UI language: fully translated
`DocsPublic/game/fr.yaml`, the public site in French (`DocsPublic/fr/`, `frontend/fr.yaml`), hint links on `/fr/`,
the same test locks `es`/`ko` have.

## Context

- Author asked: "translate the game into French". Scope decided: **same as Spanish** - plumbing + full UI +
  full site. Register: **`tu`**. Punctuation: **U+00A0 before `? ! :`**.
- Template: `Docs/Plans/SPANISH_LOCALIZATION_PLAN_COMPLETED.md` + commit `674c6dfc` ("add spanish translation"). French
  is the Spanish run with `es` -> `fr`; read its execution record, every trap there applies. Step 0 of execution:
  save this plan as `Docs/Plans/FRENCH_LOCALIZATION_PLAN.md` (repo convention, English).
- Already there (measured):
  - `Assets/Code/Core/Services/LocalizationService.cs:57` maps `SystemLanguage.French` -> `"fr"`.
  - Smart Format `PluralRules.cs:132`: `{"fr", DualFromZeroToTwo}` - **0 and 1 are singular** (unlike `en`/`es`).
    Verify in B what a 3-form `{0:plural:zero|one|other}` does under this rule (write a test pinning it); if the
    zero slot is not honoured, `fr` plural values use the 2-form shape.
  - `SiteLinks.cs:18` `SiteLanguages` = `en ru ja ko es` -> add `fr` in F8.
  - No SDK change, no Rule 11 bump, no asmdef.
- To verify (step A, read-only): fontTools cmap of JetBrains Mono (`Style.uss:8`) and every UniText preset for
  `à â æ ç é è ê ë î ï ô œ ù û ü ÿ` + capitals (`À Ç É È Œ Ÿ` ...), `’`, U+00A0. Missing glyph -> stop and report
  (font change is the author's call), no `CJKFallbackStack` change expected.
- `LocalizationStyleTests` collisions: `«»` refused (use straight quotes `"..."`), no `;` (rephrase), no `–`/`—`,
  no line ending in `.`. Check how the test treats U+00A0 (trim, dash/space rules); `IsCjk` must NOT include `fr`.
- `HintSiteLinksTests` flips to `/fr/` once `DocsPublic/fr/` exists: translate with `/en/` links, switch in F7.
- **Permissions (Rule 7)**: Unity mutations (locale/table creation, `execute_code`, `CommunityLink_docs.asset`, Play
  mode) - ask once per group; Import/Export Strings and tests are standing exceptions. Never commit.

## Parallel run with Portuguese and German

Found at execution start: `PORTUGUESE_LOCALIZATION_PLAN.md` (mid-run) and `GERMAN_LOCALIZATION_PLAN.md` run in other
sessions. Their "Parallel run" rules apply here too: one Editor mutation at a time (check it is idle first), batch
`.cs` edits; `Import Strings` immediately before any `Export`, prefer Import-only (`batches.py fr merge` writes only
`fr.yaml`); shared files edited additively only, re-read right before each edit. Section numbers: `pt` 12/9f,
`de` 13/9g, **`fr` 14/9h**; renumber at the end if the order on disk differs.

## Decisions

| Question | Default |
|---|---|
| Address | `tu`; instructions imperative (`Clique`, `Fais glisser`, `Sélectionne`) |
| Buttons, menu items | Infinitive (`Enregistrer`, `Appliquer`, `Supprimer`) |
| Capitalisation | Sentence case; capitals keep accents (`É`, `À`) |
| Vocabulary | France French, understood in Canada/Belgium; `fichier`, `cliquer`, `appuyer sur` a key |
| Loanwords | Glossary decides; follow Unity FR UI / FR osu!/GD communities (`calque`/`couche` decided in glossary, `image clé`, `timeline`/`chronologie`, `prefab`, `hitbox`) |
| Punctuation | U+00A0 before `? ! :` (and `%`); straight quotes; `...`; `’` apostrophe vs `'` - pick one in glossary/TEXT-STYLE (default `'`, matches keyboard search); no `;`, no dashes, no closing `.` |
| Five labels | `Recommandation :` `Conseil :` `Bon à savoir :` `Avertissement :` `Attention :` (U+00A0 before colon, colon inside `<b>`), mapped to `en`'s exact set in TEXT-STYLE §2 |
| `More:` | `Plus :` |
| Gender | Avoid gendered adjectives for the player (`prêt/prête`): rephrase |
| Dropdown name | from `CultureInfo`: `Français (fr)` - confirm by test |
| Stores | Steam `Steam (fr)` block ("French"); Google Play `<fr-FR>` and `<fr-CA>`, same text |

## Steps (mirror Spanish B-H; only deltas listed)

- **A. Font check** (read-only, above).
- **B. Tests**: `LanguageLabelsTests` `fr`/`fr-FR`/`fr-CA`; `HanScriptTests` `fr` -> null; plural-rule pin for `fr`.
- **C. Locale** *(permission)*: `French (fr).asset`, FallbackLocale -> `English (en)`; `AddNewTable("fr")` on collection
  `e8e08775e57045841a1ff26de2b75100`, `Strings_fr` in group `Localization-String-Tables-French`; Export -> empty
  `fr.yaml`, others unchanged. Tests green.
- **D. Style + glossary**: `TEXT-STYLE.md` `## 14. French` (same table shape as §11); `DocsPublic/game/fr-glossary.md`
  (same `en` column as `es-glossary.md`, strict cells that survive inflection/elision - `l'`/`d'` prefixes!);
  `LocalizationGlossaryTests` `[TestCase("fr")]`; `Helpers/Localization/{review_prompt.md,README.md,batches.py}`.
- **E. Translate UI**: `batches.py fr split|merge|sheet`; subagent drafts with glossary + §14 + `en`/`ru`; French runs
  ~20-30% longer than `en` - shorten buttons/tabs/heads. Scratch checker adds: missing U+00A0 before `?!:`, plain
  space instead of U+00A0, `«»`, `vous` forms, closing `.`. Import -> tests after each batch. Review by fresh
  subagents + back-translation, `sheet` -> `Temp/fr/review.csv`. Coverage 100%.
- **F. Site**: `bullet-hero-text-style` French bullet; `frontend/fr.yaml` (`Intl.PluralRules('fr')` categories:
  `one many other`); `fr/tags/*`; `fr/` mirrors every `en/` page; language lists (`DocsPublic/CLAUDE.md`, README,
  `compare-translations`, `game/README.md`, notes pages, every `style-guide`, `notes/ai.md`), rerun `zh_hant.py` after
  touching `zh/`; `pnpm lint && pnpm build`, 0 unresolved wiki links, restore `content/`. F7 link switch `/en/` ->
  `/fr/` + retitle link texts; F8 `SiteLanguages` += `fr`, *(permission)* `CommunityLink_docs.asset` += `fr`,
  `SiteLinksTests`/`CommunityLinkUrlTests`.
- **G. In-game** *(permission: Play mode)*: `"lang":"fr"`, screenshots of menu, settings, editor, hint, dropdown;
  check clipping (main risk), accents, U+00A0 rendering (no box glyph, no orphan `?`). Restore `lang`.
- **H. Docs**: `LOCALIZATION.md` (lists + `## 9h. French`), `Assets/Addressables/CLAUDE.md`, Root/Localization
  `CLAUDE.md` locale lists, `.claude/skills/changelog/SKILL.md` (Steam fr, `<fr-FR>`/`<fr-CA>`); rename plan
  `_COMPLETED` with execution record.

## Verification

- Pinpoint assemblies `Shared.Tests`, `Services.Root.Tests`, `Services.Shared.Tests` after B, C, D, each E batch,
  F7-F8 (refresh + wait for domain reload; real numbers).
- Coverage non-empty `fr` / total = 100%; frontend build clean; `/fr/docs`, a changelog page, a tag page open.
- **Author by hand**: Play with `"lang":"fr"` and system language French (`"lang"` empty): menu -> settings ->
  editor -> hint -> `Plus :` link opens `bullethero.space/fr/...`; dropdown `Français (fr)`; scan for clipping.

## Out of scope

Native review (author, from `review.csv`); `fr-CA` variant; store listings; frontend repo changes; relaxing style
tests for `«»`; `en` wording fixes (listed for the author); Japanese plan's pending step G.

## Execution record (2026-10-13)

**Done: A-F, H. Not run here: the test runs and G - the author moved them to the session that closes all
parallel runs. Native review is the author's.**

- **A.** Every Latin face in `Assets/Art/Fonts/Sources` has the French letters and U+00A0; none has U+202F.
- **B.** `LanguageLabelsTests` `fr`/`fr-FR`/`fr-CA` -> `Français (...)`, `HanScriptTests` `fr` -> null,
  `LocalizationStyleTests.CheckFrench`: no plain space before `? ! :`, a plural formatter with exactly two forms
  (Smart Format's `DualFromZeroToTwo` ignores the form count, so a third is never shown).
- **C.** Locale `French (fr)` with `FallbackLocale` -> `English (en)`, table `Strings_fr` in
  `Localization-String-Tables-French`, all 3631 values written from `fr.yaml` by `execute_code` - not through
  Import/Export, so the other runs' YAMLs were not read or rewritten. The GUID this plan names
  (`e8e08775...`) is `Strings Shared Data`, not the collection: get the collection by name (`Strings`).
  Until the table existed `fr.yaml` was staged outside `DocsPublic/game` (a YAML with no table blocks every Import).
- **D.** TEXT-STYLE §14, `fr-glossary.md` (346 rows, 41 strict; Collection is `strict`, unlike `es`: `collections`
  contains `collection`). Strict cells: Keyframe `clé`, Anchor `ancr`, Snap `aimant`. Timeline stays `timeline`.
- **E.** 41 batches by subagents through a scratch checker (parity, style, glossary, U+00A0, two-form plurals,
  `vous`). Review by 5 fresh subagents: 2 + 21 + 17 + 13 + 34 fixes (meaning, gender agreement with a `{0}` of
  unknown gender, label quotes in hints, 44 English labels unified). Back translation of all 511 hints compared
  to `en`: no meaning error. Coverage 3631/3631.
- **F.** 153 pages + `frontend/fr.yaml` (`one`/`many`/`other`) + the French bullet in `bullet-hero-text-style`.
  35 anchors rewritten to French headings by position (the `#Anchor` example in `writing-pages` stays), 24 link
  aliases set to the French page titles, 69 inline-code UI labels set to their `fr.yaml` values. A subagent's
  `re.sub` wrote `\x01` for `:` in 10 reference pages and the glossary - found and repaired; the checkers now refuse
  control characters. `Préparer la piste audio` is the page title (strict Track). F7: 103 hint links on `/fr/`,
  19 link texts retitled, the publishing help URL. F8: `SiteLanguages` += `fr`, `CommunityLink_docs.asset` += `fr`.
  Frontend `pnpm build` not run.
- **H.** `LOCALIZATION.md` (lists, `## 9h. French`), `Assets/Addressables/CLAUDE.md`, changelog skill
  (`Steam (fr)`, `<fr-FR>`, `<fr-CA>`), Helpers.

For the closing session / the author:
- Run Pinpoint assemblies `Shared.Tests`, `Services.Root.Tests`, `Services.Shared.Tests`; G (Play with `"lang":"fr"`).
- `de/notes/{ai,cookie-policy,style-guide,translating,writing-pages}.md` got French added to their language lists
  by this run, against the author's later instruction not to touch other runs' languages; the revert was refused
  by the permission classifier. Pre-edit copies: the session scratchpad `snap/de/`. Decide with the German run.
- `zh/notes` pages changed (French in the lists): `Helpers/Localization/zh_hant.py` has not been rerun.
- `fr/docs/1_game` and others quote a few UI strings as plain text that have no `{{ui:}}` key (`Jouer`, quick-start
  `Play`) - candidates for placeholders in every language.
- `en` source issues met: `field_common_tilling` "Tilling"; `menu_quit-window_description` grammar;
  `sandbox_tutorial_idle_body` "Six steps" lists five; `level_resources_texture-kind` "seeds" trips strict Seed
  (exempt); `hint_settings_interface-stats-alignment-y` vs its tooltip (0 top vs 0 bottom);
  `hint_settings_graphics-resolution` "the display own resolution"; `gen_section_additional/main` read like key names.
- Open choices: Timeline kept as `timeline`; Ease `lissage`; key navigation `Avant`/`Après` (`Préc.` would end in `.`).
