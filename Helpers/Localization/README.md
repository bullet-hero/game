# Localization helpers

Tooling for translating the UI strings (`DocsPublic/game/<code>.yaml`) in batches - `zh`, `ja`, `ko`, `es`, `pt`, `de` and `fr`. Built for the Chinese
translation (`Docs/Plans/CHINESE_TRANSLATION_PLAN_COMPLETED.md`); nothing here ships with the game.

Python 3, standard library only. Run everything from the repository root. Output goes to `Temp/<lang>/`,
which git ignores - and which **Unity deletes when the Editor closes**, so merge a translated batch
before closing it.

## `batches.py <lang>`

| Command | What it does |
|---|---|
| `split` | Writes `Temp/<lang>/batch_NN.md`: every key of `en.yaml` grouped by scope in the order `root menu game level sandbox` -> `settings` -> `cmd enum field op rule gen mod graph editor-settings` -> `editor` -> `hint`, cut at ~120 keys or ~8k chars of English. A key family (`hint_editor_timeline-*`) is never split unless it is bigger than a batch on its own. Each entry shows `en`, `ru` (the second source that disambiguates the English) and the current target value; each file opens with the glossary rows its English uses. |
| `merge <file>` | Reads a translated batch - the same YAML subset the string files use - and writes its values into `<lang>.yaml`: keys in ordinal order, one-line values quoted, multi-line values as `\|-` blocks, the file's own BOM and newline kept. Exactly what the game's Export writes, so Import then Export moves no bytes. Refuses (exit 1) a key that is not in `en.yaml` or a line outside the subset. |
| `sheet` | Writes `Temp/<lang>/review.csv` (UTF-8 with BOM, opens in Excel and Google Sheets): `key, en, <lang>, back_translation, reviewer_note`. Back translations come from `Temp/<lang>/back_*.yaml`, reviewer notes from `Temp/<lang>/notes.yaml`, both in the same YAML subset. |

The reader and writer are a copy of `Services.Editor`'s `StringsYaml`. If that class changes shape,
change this copy with it.

## The loop, per batch

1. `split` once (again only if `en.yaml` changed).
2. Translate `batch_NN.md` into `out_NN.yaml`, following `DocsPublic/game/<lang>-glossary.md` and
   `Assets/Addressables/TEXT-STYLE.md` (section 8 for `zh`, 9 for `ja`, 10 for `ko`, 11 for `es`, 12 for `pt`, 13 for `de`, 14 for `fr`). A new recurring term goes into the glossary first.
3. `batches.py <lang> merge Temp/<lang>/out_NN.yaml`.
4. In Unity: `Tools/Localization/Import Strings (YAML → table)`. An import refusing a line is a
   `merge` bug - fix the script, never the YAML by hand.
5. Run `Services.Shared.Tests` - at least `LocalizationParityTests`, `LocalizationStyleTests`,
   `LocalizationGlossaryTests`, `HintSiteLinksTests`, `StringsYamlParityTests`. Green before the next
   batch.
6. Review (`review_prompt.md`) by someone who did not write the batch, and a back translation from
   the translation alone into `back_NN.yaml`.

After the last batch, `sheet`, and hand `review.csv` to the native reviewer.

## `zh_hant.py`

Generates every Traditional Chinese copy from its Simplified one, whole: `game/zh.yaml` ->
`game/zh-Hant.yaml`, `frontend/zh.yaml` -> `frontend/zh-Hant.yaml`, `zh/` -> `zh-Hant/`. OpenCC's
`s2twp` profile (Taiwan vocabulary); the one dependency outside the standard library is
`pip install opencc`. The UI strings go through `batches.py`'s writer, so Import then Export
moves no bytes. Rerun it after any change to a `zh` source, then `Import Strings`; never edit the
output by hand.

## `review_prompt.md`

The reviewer's checklist as a ready prompt: paste it into any model (another vendor's is the point -
GPT, DeepSeek, Qwen) together with one `batch_NN.md` and its `out_NN.yaml`.
