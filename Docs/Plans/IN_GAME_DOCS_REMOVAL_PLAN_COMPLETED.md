# Remove the in-game guide — plan

## Goal

The level editor carries no documentation of its own: the Guidelines tab, `GuideCatalog`, the
glossary tooling, the 97 `guide_*` keys and the 32 `term_*` keys are gone. Hints — the tooltip and
the `?` window — stay, and every hint link that pointed at a guide article now opens that article on
the site.

## Context

The author's decision: players and level authors look for guides on the internet, and the game is
not self-sufficient anyway, so a second copy of the documentation inside it is clutter. The guide
now lives in `DocsPublic/<lang>/docs/2_editor/` and is published on https://bullethero.space/. An
earlier variant, parsing that markdown inside the game, was dropped for the same reason: its whole
cost (parser, bake, renderer, window) buys a worse copy of the site.

**Hints stay. Both kinds:** the tooltip and the `?` window (`hint_*_header` / `hint_*_body`). They
answer "what is this thing I am looking at", in place, and that context is exactly what a site
cannot give. Two changes to them:

- **Links to the guide become links to the site.** A hint names the article that goes deeper, and
  the reader already has the context. `HintWindowView.OnLinkClicked`
  (`Assets/Code/Services/Root/ViewsUnmanaged/HintWindowView.cs`, ~142-161) already opens any
  `https://` target in the browser, so no code changes.
- **A hint that restates an article is kept and rewritten.** It becomes the in-place core (what
  this panel is, what to do here) and ends in a link to the article. It never grows a copy of the
  article.

**The glossary tooling goes too.** It generated `guide_reference_glossary` from `Terms.tsv` and
audited `term_*` usage (`Tools/Localization/Rebuild Glossary`, `Audit Terms`). In the author's
words it did not prove itself. The public term list is the site's glossary page,
`DocsPublic/<lang>/docs/2_editor/7_reference/1_glossary.md`, and `PUBLIC_DOCS_FACTS_PLAN_COMPLETED.md`
step 7 makes it complete. **That step must be done before this plan deletes `Terms.tsv`.**

What exists today:

- **Tab:** `Assets/UI Toolkit/UXML/Editor/EditorSettingsScreen.uxml`.
  - The button `name="guidelines"` (~48).
  - The `guidelines-view` block (~177-192): header Label, `HintTooltipButton
    key="hint_editor-settings_guidelines"`, a comment, the `guidelines-list` ScrollView and the
    `guidelines-placeholder` Label.
- **Style:** `Assets/UI Toolkit/UXML/Editor/EditorSettingsStyle.uss` ~22-45 (`.guidelines-*`).
- **Code:**
  - `Assets/Code/Services/GameEditor/Views/EditorSettingsView.cs:120` —
    `_buttonGroupWrapper.Add(Root, "guidelines", "guidelines-view")`.
  - `Assets/Code/Services/GameEditor/EditorScope.cs:288` — `RegisterViewUnmanaged<GuidelinesView>`.
  - `Assets/Code/Services/GameEditor/ViewsUnmanaged/GuidelinesView.cs`.
  - `Assets/Code/Services/GameEditor/Models/{GuideCatalog,GuideArticle,GuideSection}.cs`.
  - `Assets/Code/Services/GameEditor/Tests/GuideCatalogTests.cs`.
  - `Assets/Code/Services/Editor/Localization/GlossaryTool.cs` and `Terms.tsv`.
  - `Assets/Code/Services/Editor/Localization/LocalizationKeyAudit.cs` — `GuideKeyPrefix` /
    `GuideSectionPrefix` (~40-41), guide derivation (~207-218).
  - `Assets/Code/Services/Shared/Tests/LocalizationStyleTests.cs` — `NoGuideSummary_CarriesMarkup`
    (~147).
- **Keys:**
  - 97 `guide_*`.
  - 32 `term_*`.
  - `settings_editor-settings_guidelines`, `-guidelines-2`, `-guidelines-placeholder`.
  - `hint_editor-settings_guidelines` and whatever `_header`/`_body` the table holds for it.
- **Guide links in hints,** measured in `Strings.csv`: 85 non-guide keys carry 149
  `<link="guide_…">`, always shaped `<link="guide_x"><color=#59A6FF>Title</color></link>`. They sit
  in `More: …` / `Подробнее: …` lines and in 3 `- <link…>` lines per language. Hint-to-hint links
  (`<link="hint_…">`, 14) and https links (35) are not touched.
- `Assets/Art/Sprites/Vector/Guidelines.svg` is also used by
  `Assets/UI Toolkit/UXML/Levels/LevelView.uxml`, so it stays.

**Guide key → site path.** The site strips the `N_` prefix from every segment. The language is
`en` or `ru` after the domain: an `en` value uses `/en/`, an `ru` value uses `/ru/`.

| guide key | path after `https://bullethero.space/<lang>/` |
|---|---|
| guide_start_what-is-level | docs/editor/basics/what-is-a-level |
| guide_start_first-level | docs/editor/basics/first-level |
| guide_start_mental-model | docs/editor/basics/how-the-editor-thinks |
| guide_start_frames-and-time | docs/editor/basics/frames-and-time |
| guide_resources_what-you-need | docs/editor/resources/level-needs |
| guide_resources_audio | docs/editor/resources/preparing-the-track |
| guide_resources_images-fonts | docs/editor/resources/images-and-fonts |
| guide_resources_folder-and-backups | docs/editor/resources/level-folder-and-backups |
| guide_licensing_overview | docs/editor/rights/licensing-basics |
| guide_licensing_two-options | docs/editor/rights/legal-resource-paths |
| guide_licensing_where-to-take | docs/editor/rights/where-to-get-resources |
| guide_licensing_resource-meta | docs/editor/rights/resource-record |
| guide_licensing_publish-readiness | docs/editor/rights/publish-readiness |
| guide_licensing_permission-letter | docs/editor/rights/asking-permission |
| guide_craft_readability | docs/editor/craft/readability-and-fairness |
| guide_craft_rhythm | docs/editor/craft/rhythm-and-structure |
| guide_craft_difficulty | docs/editor/craft/difficulty-curve |
| guide_craft_composition | docs/editor/craft/composition-and-camera |
| guide_craft_color-themes | docs/editor/craft/color-and-postprocessing |
| guide_performance_budget | docs/editor/performance/level-budget |
| guide_performance_mobile | docs/editor/performance/mobile-devices |
| guide_performance_afterbeat-import | docs/editor/performance/afterbeat-import |
| guide_workflow_pipeline | docs/editor/workflow/order-of-work |
| guide_workflow_reuse | docs/editor/workflow/reuse |
| guide_workflow_speed | docs/editor/workflow/speed-and-shortcuts |
| guide_workflow_safety | docs/editor/workflow/not-losing-work |
| guide_workflow_bot | docs/editor/workflow/bot-playtest |
| guide_workflow_sharing | docs/editor/workflow/sharing-by-hand |
| guide_reference_glossary | docs/editor/reference/glossary |
| guide_reference_metadata | docs/editor/reference/metadata-and-sharing |

Before using the table, confirm the routing rule on a local site build (step 4). If a DocsPublic
file has been renamed since this plan was written, the file name wins.

## Files

**Deleted** (each with its `.meta`):
- `GuidelinesView.cs`
- `GuideCatalog.cs`, `GuideArticle.cs`, `GuideSection.cs`
- `GuideCatalogTests.cs`
- `GlossaryTool.cs`, `Terms.tsv`

**Created:** `Assets/Code/Services/Shared/Tests/HintSiteLinksTests.cs`.

**Modified:**
- `EditorSettingsScreen.uxml`, `EditorSettingsStyle.uss`, `EditorSettingsView.cs`, `EditorScope.cs`
- `LocalizationKeyAudit.cs`, `LocalizationStyleTests.cs`
- The string table, through the `localization-sync` skill
- `Docs/Issues/GUIDE_HISTORY.md`
- `Assets/Code/Services/GameEditor/Models/CLAUDE.md`
- `Assets/Code/Services/Root/ViewsUnmanaged/CLAUDE.md` ("Hints")
- `DocsPublic/CLAUDE.md` ("Future")
- `DocsPublic/{en,ru}/docs/2_editor/7_reference/14_editor-settings.md`, if it describes the tab

## Steps

1. **Precondition.** `PUBLIC_DOCS_FACTS_PLAN_COMPLETED.md` step 7 is done: the glossary page holds every
   `Terms.tsv` term, in en and ru. If it is not done, stop.

2. **Remove the tab.**
   - UXML: delete the `guidelines` button and the whole `guidelines-view` element. Follow
     `.claude/rules/ui-toolkit.md`, and leave no `--` inside any comment you touch (memory
     `uxml-comment-double-dash`).
   - USS: delete the `.guidelines-*` rules and their comment block.
   - `EditorSettingsView.cs:120`: delete the line. Check that the button group still opens on a tab
     that exists.
   - `EditorScope.cs:288`: delete the registration.
   - Delete the view, the model and the test files.

3. **Remove the glossary tooling and the guide code.**
   - Delete `GlossaryTool.cs` and `Terms.tsv`. That removes both `Rebuild Glossary` and
     `Audit Terms`.
   - `LocalizationKeyAudit.cs`: remove the guide prefixes and the derivation.
   - `LocalizationStyleTests.cs`: remove `NoGuideSummary_CarriesMarkup`.
   - Check:
     `grep -rn "Guide\(Catalog\|Article\|Section\)\|GuidelinesView\|GlossaryTool\|Terms.tsv\|guide_\|term_" Assets/Code`
     returns nothing. Rewrite any comment that still names them.

4. **Point guide links at the site** (en and ru). Use the `localization-sync` skill: edit the table
   through `execute_code` with the author's permission, then re-export.
   - First confirm the routing rule: build the site locally (`DocsPublic/CLAUDE.md`,
     "Verification") and open two rows of the table.
   - In every value of a non-`guide_*` key, replace `link="guide_<x>"` with
     `link="https://bullethero.space/<lang>/<path>"`, taking `<path>` from the table and `<lang>`
     from the column (en or ru).
   - Keep the visible text and the `<color=#59A6FF>` wrapper as they are.
   - A `guide_` key missing from the table → stop and report.
   - Check: `grep -c 'link=""guide_' Assets/Addressables/Strings/Strings.csv` returns 0, and the
     `link=""hint_` count (14 in en; measure ru before starting) is unchanged.

5. **Rewrite hints that restate an article.**
   - Run one read-only agent per DocsPublic section (`1_basics` … `7_reference`), at most 7.
     Prompt each with: "For every `hint_*_body` in `Assets/Addressables/Strings/Strings.csv` (en),
     decide whether it restates a page in this section — same subject, and most of its content is
     also on the page. Return the hint key, the page and one line on what overlaps. Ignore hints
     that only share a term."
   - Rewrite each hint returned, in en and ru.
     - Keep what belongs to the panel in front of the reader: what it is, what to do here, one
       warning if it matters. Drop anything that explains beyond that.
     - End with `More: <link="https://bullethero.space/en/…">…</link>` and
       `Подробнее: <link="https://bullethero.space/ru/…">…</link>`, unless such a line is already
       there.
     - The voice follows the `kostya-churakov-style` skill; the markup follows
       `Assets/Addressables/TEXT-STYLE.md`.
   - Fact rule: a hint may not contradict the page. If they disagree, the code decides. Fix
     whichever is wrong; fixing the page means `compare-translations`.
   - Report the list of rewritten keys, and the character count before and after for each, to the
     author.

6. **Remove keys**: the 97 `guide_*`, the 32 `term_*`, the three `settings_editor-settings_guidelines*`
   and `hint_editor-settings_guidelines*`.
   - Use `execute_code` with the author's permission: `SharedData.RemoveKey` for each key, then
     `SaveAssets`. Then re-export `Strings.csv` per the skill.
   - `LocalizationTableTests` must still pass.

7. **Test `HintSiteLinksTests`** (EditMode, rule 8 attributes).
   - For every value in the table whose link targets `https://bullethero.space/`: strip the
     language segment, map the route back to a file under `DocsPublic/<lang>/` by matching each
     segment against a directory or file name with its `N_` prefix removed, and assert the file
     exists.
   - Assert the language segment equals the value's locale.
   - A missing `DocsPublic/` fails with "DocsPublic submodule is not checked out".
   - This is what stops a DocsPublic rename from silently turning a hint into a 404.

8. **Docs.**
   - `GUIDE_HISTORY.md` status line: "Closed on <date>: the in-game guide was removed, the guide is
     `DocsPublic/<lang>/docs/2_editor`; hints link to its pages on the site. Waves 8+ cancelled."
     The body stays as the record.
   - `Services/GameEditor/Models/CLAUDE.md`: delete the "author's guide" section.
   - `Services/Root/ViewsUnmanaged/CLAUDE.md` "Hints": hints link to other hints (a key) or to the
     site (https). A site link is checked by `HintSiteLinksTests`. A hint is the in-place core and
     never a copy of an article.
   - `DocsPublic/CLAUDE.md`, replace "Future → In-game docs" with: "The game does not embed these
     pages. Its hints link to `docs/2_editor` pages by URL, and `HintSiteLinksTests` in the game
     repo fails on a renamed or removed target. Renaming such a page is fine, but tell the game
     side."
   - `14_editor-settings.md` (en and ru): remove any description of the Guidelines tab.

## Verification

- Refresh Unity and wait for the domain reload. Then run Pinpoint assemblies (`Docs/TESTING.md`)
  for `Services.GameEditor.Tests` and `Services.Shared.Tests`.
  - `HintSiteLinksTests`, `LocalizationTableTests`, `LocalizationStyleTests` and
    `LocalizationCoverageTests` pass. Report the numbers.
  - `total: 0` with an empty console → read `Library/Bee/tundra.log.json`.
- `Tools/Localization/Audit Keys` → no errors.
- Manual, for the author:
  1. Editor → Editor Settings: no Guidelines tab, the other tabs switch, and the screen opens on
     its default tab.
  2. `?` on the timeline, en: "More: …" opens `bullethero.space/en/docs/editor/…` in the browser.
     Same in ru → `/ru/`.
  3. One rewritten hint from step 5's list reads short and ends in its link.
  4. A hint-to-hint link still opens the other hint.

## Out of scope

- A docs button or tab anywhere in the game.
- Rewriting hints that do not restate an article.
- The string-table migration to YAML: `PUBLIC_STRINGS_PLAN.md`, which runs after this plan.
- Committing (rule 2).

## Execution notes (2026-09-25)

Executed and verified. Where the run left the letter of the plan:

- **Step 4 count.** The measured count was 88 guide links per language (176), in the 85 keys the plan
  named; the plan's 149 was counted differently. All 30 table rows resolved to DocsPublic files; the
  routing rule was confirmed on that day's site build (`dist/en/docs/editor/basics/...`).
- **Step 5 scale.** The seven agents returned 94 of the 105 `hint_*_body` entries - 75 of them only
  because `7_reference` was written from the hints. The author chose to treat all 94: 61 were
  rewritten, 33 only had their link converted. A hint-to-hint link count therefore dropped 14 -> 13
  (`hint_level_history_body` now ends in its site link instead of `hint_level_raw`).
- **Facts fixed on the way** (the code decided): easing belongs to the incoming key (hint and the
  glossary row were wrong); rule findings DO have repairs, only graph findings do not
  (`LevelRulesService.FixOne/FixAll`; hint and `10_level-settings` were wrong); autosave does write
  on its timer; anchors do decide what plays; `Folder (protected level)` was missing from
  `13_export-and-protection`; colour has six variants. The pages' "the in-game hint says the
  opposite" notes were removed with the contradiction.
- **Beyond the Files list**, because each still described the removed code: `LocalizationKeyFormat`
  lost `Summary`/`SummarySuffix` and its test; `LocalizationCoverageTests` lost the `guide_` scope
  (kept identical to `LocalizationKeyAudit.Scopes`); `Assets/Addressables/CLAUDE.md` (sections 8-10),
  `TEXT-STYLE.md` (links, section 7), `Services/Shared/CLAUDE.md`, `Docs/Bots/README.md` and the
  `kostya-churakov-style` description were rewritten to match.
- The Google Sheet was pushed after the export, so a later pull does not bring the guide back.
