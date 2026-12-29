# TEXT-STYLE.md - how UI text in this project is written

Every string in the string table follows this. Read it before writing a hint or a
tooltip, and read `AGENTS.md` beside it for where the strings live and how they are synced

The author's voice is `Docs/Skills/kostya-churakov-style`. This file is the part that is specific to
the GAME's own text rather than to prose in general

## 1. Voice

- **Second person, never first.** The text speaks to the author of a level, not about whoever wrote
  it. "Держите свои уровни в формате Json", never "Я держу свои уровни в Json"
- **Where the game itself has to be named, it is "the developers", plural.** Not "I", not a name.
  `Разработчики не поставляют ни одной текстуры`
- **No history and no changelog.** This is a technical guide, not a record of how the project got
  here. "It used to be X and now it is Y" belongs in `Docs/Issues/*_HISTORY.md` and in code comments,
  never in a string a player reads
- **No claims of being better than anything.** A comparison is allowed only where it makes the
  reader understand this game faster - "as in other editors of the genre, an object lives on a
  stretch of time, but the hierarchy is arranged differently" explains, "we are more flexible than the
  competition" does not
- **Punctuation** follows the author's style file: a spaced hyphen ` - ` instead of an em dash,
  straight quotes instead of guillemets, no semicolons, and no full stop closing a line, a paragraph
  or a list item. A full stop BETWEEN sentences on one line stays. Chinese and Japanese map these
  rules onto full-width punctuation - sections 8 and 9; Korean keeps the ASCII ones - section 10;
  Spanish, Portuguese and German keep them too and drop their own guillemets, quotes and dashes - sections
  11, 12 and 13; French does the same and keeps a no-break space before `? ! :` - section 14
- **Terms come from the public glossary**, `DocsPublic/en/docs/2_editor/7_reference/1_glossary.md`
  (and its `ru` twin), in every language. A new term is added there first

## 2. Labelled paragraphs

A paragraph with one concrete purpose opens with its label, coloured, and the label is one of
exactly five. Anything that is not one of these five is an ordinary paragraph with no label

| Label (ru / en) | What it opens | Colour |
|---|---|---|
| `Рекомендация:` / `Recommendation:` | do it this way | `#7FC97F` |
| `Подсказка:` / `Tip:` | a shortcut, a trick, a faster route | `#5EC8C8` |
| `Интересно:` / `Worth knowing:` | context that explains a decision | `#B48CE0` |
| `Предупреждение:` / `Warning:` | this will cost you time or quality | `#E8B04B` |
| `Внимание:` / `Caution:` | this destroys work or ships broken content | `#E86A5A` |

Written out:

```
<color=#7FC97F><b>Рекомендация:</b></color> держите уровни в формате Json
```

The label carries both the colour and the bold. The sentence after it is ordinary body text, and its
first letter is lowercased - the label opened the sentence

**At most two labels per article or hint.** A third stops reading as emphasis and starts reading as
decoration. A window hint's paragraph structure is identical in both languages, so a label is applied
by paragraph index and the two sequences are expected to match exactly

## 3. Colours

The runtime theme is dark (`--color-background1` is `rgb(26, 26, 26)`), and only the dark palette
ships, so every colour below is chosen to read on it. There is no light theme to check against

| Role | Colour | Notes |
|---|---|---|
| Recommendation | `#7FC97F` | green |
| Tip | `#5EC8C8` | teal |
| Worth knowing | `#B48CE0` | violet |
| Warning | `#E8B04B` | amber |
| Caution | `#E86A5A` | red |
| Technical name | `#D4B483` | tan - a file, a field, a format, a value |
| Link | `#59A6FF` | the same value as `--color-link` in `Style.uss` |
| Emphasis | `#DCE4E5` | `--color-foreground3`, one step brighter than body text |

**The cost of this is worth stating: a colour written into a string cannot be re-themed.** Changing
one means a search and replace over `DocsPublic/game/*.yaml` and an import. That is the price of having colour at
all, since rich text has no way to name a USS variable. Keep the set at these eight - a ninth colour
doubles the cost of every future change and stops reading as a system

## 4. Technical names

A file, a field, a format, an enum value or a number the editor shows gets the technical colour and
nothing else:

```
<color=#D4B483>level.json</color>
```

**There is no monospace option.** `<font="...">` is NOT supported by UI Toolkit's rich text unless
the font asset is registered with the text settings, and the project registers none - it renders the
tag literally. Colour is the whole affordance

## 5. Links

`<link="target">text</link>` carries one of two things, and `Services.Root`'s `HintWindowView` tells
them apart by the scheme:

**Another hint's BASE key** - it opens here, in the same window:

```
<link="hint_editor_timeline-local"><color=#59A6FF>Локальный таймлайн</color></link>
```

**An http(s) address** - it opens in the player's browser:

```
<link="https://freesound.org/"><color=#59A6FF>Freesound</color></link>
```

- **The colour is not optional, and it is the same for both.** Runtime UI Toolkit has no cursors and
  no text decoration, so colour is the only thing that says a run of text goes somewhere. A reader
  does not need to know which of the two kinds they are pressing
- **An address is written out in full, with its scheme.** A scheme-less one is opened by the OS as a
  relative path
- **Never invent an address.** Every one in the table today is copied from a file in this repository -
  the licence pages from the SDK's `TypicalLicenseType`, the resource sites from
  the public `DocsPublic/en/notes/ugc-licensing-policy.md`, the SDK repository from the root `AGENTS.md`. A site the policy
  names without an address stays plain text
- **A window hint ends in one `More:` line** (`Подробнее:` in ru) linking the public docs page that
  goes deeper: `https://bullethero.vertoker.net/<lang>/docs/editor/...`, the language being the value's own
  locale and the route the DocsPublic path with every `N_` prefix stripped. The hint is the in-place
  core - what this panel is and what to do here - and never a copy of the page.
  `HintSiteLinksTests` fails when the page is renamed or removed

## 6. What UI Toolkit's rich text actually supports

Measured on Unity 6000.5.3f1, in this project, by comparing the rendered width of a tagged string
against the same string plain:

**Works**: `<b>` `<i>` `<u>` `<s>` `<color=#rrggbb>` `<#rrggbb>` `<mark=#rrggbbaa>` `<link="id">`
`<size=120%>` `<sup>` `<sub>` `<nobr>` `<noparse>` `<indent=10%>` `<align=center>` `<lowercase>`
`<uppercase>` `<alpha=#80>` `<width=60%>` `<voffset=5>` `<cspace=1>`

**Does not work**: `<font="...">` - rendered literally

**Two traps that are not about tags:**

- **Angle brackets in ordinary text are eaten.** A placeholder written `<TRACK>` is parsed as an
  unknown tag and disappears. Use square brackets - `[TRACK]`
- **XML entities are not decoded.** A value carrying `&amp;` or `&quot;` reaches the screen as those
  literal characters, because the binding writes the entry through unchanged. Anything harvested out
  of `.uxml` attribute text has to be entity-decoded before it lands in the table

## 7. Hint shape

- **The body opens with the answer, not with a preamble.** The first paragraph says what the thing is
- **Bold carries structure, colour carries kind.** `<b>` opens a paragraph's subject, the five
  labels say what a paragraph is for, and the technical colour marks names. Nothing else is coloured

## 8. Chinese

`zh` is Simplified Chinese. Every rule above holds; this section says how the ones written for
Latin and Cyrillic punctuation map onto Chinese, and what Chinese adds. Terms come from
`DocsPublic/game/zh-glossary.md`, and a new recurring term is added there before it is used -
`LocalizationGlossaryTests` enforces its `strict` rows

| Rule | Chinese |
|---|---|
| Address | `你`, never `您` - the register of games and tools |
| Punctuation | full-width `，。：？！（）`, quotes `“”` |
| No full stop closing a line | no line closes with `。`. A `。` BETWEEN sentences on one line stays |
| No semicolon | no `；` - split into two sentences or use `，` |
| No dash | no `——` or `—` - use `，` or a new sentence |
| Ellipsis | `……` is allowed at a line end, like `...` |
| The five labels | `建议：` `提示：` `须知：` `警告：` `注意：` - same colours, same bold, the full-width colon inside `<b>` |
| Latin inside Chinese | no space added between hanzi and Latin or digits - UI Toolkit draws the text as written |
| Kept in Latin | product and format names (`Bullet Hero`, `JSON`, `BPM`), file extensions, keyboard keys |
| Technical names (`#D4B483`) | a UI label quoted in a hint is quoted from `zh.yaml`'s own value for that label; a field, file or format name that is not a UI label stays as in `en` |
| Links | `More:` is `更多：`, and the address keeps `/en/` - there is no `DocsPublic/zh/`, and `HintSiteLinksTests` expects `/en/` until there is |
| Length | a button or a field label is no wider than the `en` one, a hanzi counting as two Latin characters |
| Plurals | none: `{0:plural:no tracks\|1 track\|{} tracks}` is written `{0}个轨道`. Smart Format's plural rule for `zh` is `Singular` and always picks the FIRST form, so a translated multi-form plural shows "no tracks" for every number |

A labelled paragraph:

```
<color=#E8B04B><b>警告：</b></color>子物体的时段超出父级时，超出的部分不会播放
```

A window hint's last line:

```
更多：<link="https://bullethero.vertoker.net/en/docs/editor/basics/first-level"><color=#59A6FF>第一个关卡：路线</color></link>
```

## 9. Japanese

`ja` is Japanese. Every rule above holds; this section says how they map onto Japanese, the same way
section 8 does for Chinese. Terms come from `DocsPublic/game/ja-glossary.md`, and a new recurring
term is added there before it is used - `LocalizationGlossaryTests` enforces its `strict` rows

| Rule | Japanese |
|---|---|
| Register | hints, tooltips and other sentences in です/ます; a button, a field label, a menu item or a tab is a noun or the dictionary form (`設定`, `適用`, `削除`) - the register of the Japanese Unity and Blender editors |
| Loanwords | katakana with the trailing `ー` kept (`インスペクター`, `ユーザー`, `レイヤー`), as the Japanese Unity editor writes them |
| Punctuation | full-width `、。：？！（）`, quotes `「」`, a quote inside a quote `『』` |
| No full stop closing a line | no line closes with `。`. A `。` BETWEEN sentences on one line stays |
| No semicolon | no `；` - split into two sentences or use `、` |
| No dash | no `——` or `—` - use `、` or a new sentence |
| Ellipsis | `…` is allowed at a line end, like `...` |
| The five labels | `推奨：` `ヒント：` `補足：` `警告：` `注意：` - same colours, same bold, the full-width colon inside `<b>` |
| Latin inside Japanese | no space added between kana or kanji and Latin or digits - UI Toolkit draws the text as written |
| Kept in Latin | product and format names (`Bullet Hero`, `JSON`, `BPM`), file extensions, keyboard keys |
| Technical names (`#D4B483`) | a UI label quoted in a hint is quoted from `ja.yaml`'s own value for that label, inside `「」`; a field, file or format name that is not a UI label stays as in `en` |
| Links | `More:` is `詳細：`; the address names the site's `ja` pages once `DocsPublic/ja/` exists, `/en/` before that - `HintSiteLinksTests` checks it |
| Length | a button or a field label is no wider than the `en` one, a kana or kanji counting as two Latin characters - long katakana runs are where it breaks |
| Plurals | none: `{0:plural:no tracks\|1 track\|{} tracks}` is written `{0}個のトラック`. Smart Format's plural rule for `ja` is `Singular` and always picks the FIRST form |

A labelled paragraph:

```
<color=#E8B04B><b>警告：</b></color>子のスパンが親からはみ出すと、はみ出した部分は再生されません
```

A window hint's last line:

```
詳細：<link="https://bullethero.vertoker.net/ja/docs/editor/basics/first-level"><color=#59A6FF>最初のレベル：道筋</color></link>
```

## 10. Korean

`ko` is Korean. Every rule above holds, and unlike Chinese and Japanese, Korean keeps the ASCII
punctuation and the spaces between words, so most of them apply as written. Terms come from
`DocsPublic/game/ko-glossary.md`, and a new recurring term is added there before it is used -
`LocalizationGlossaryTests` enforces its `strict` rows

| Rule | Korean |
|---|---|
| Register | hints, tooltips and other sentences in 합니다체 (`-ㅂ니다`/`-습니다`), a question to confirm as `-하시겠습니까?`; a button, a field label, a menu item or a tab is a noun (`설정`, `적용`, `삭제`) - the register of the Korean Unity and Blender editors |
| Loanwords | Hangul transliteration as the Korean Unity editor writes it (`레이어`, `인스펙터`, `키프레임`) |
| Spacing | ordinary Korean word spacing (띄어쓰기); a space between Hangul and Latin or digits only where Korean puts one |
| Particles after a variable | a particle after `{0}` cannot know whether the value ends in a consonant: rephrase so no particle follows it, or write the paired form `을(를)`, `이(가)`, `은(는)`, `과(와)`, `(으)로`. Never a bare `를` or `가` after a placeholder. After a FIXED Latin name (`TAA`, `Rate`, `Steam`) the particle follows its Korean reading (`TAA는`, `Rate를`) |
| Punctuation | ASCII `. , ? ! : ( )` and straight quotes, as in `en` |
| No full stop closing a line | no line closes with `.`, as in `en`. A `.` BETWEEN sentences on one line stays |
| No semicolon, no dash | as in `en`: split into two sentences or use `,` |
| Ellipsis | `...` at a line end, as in `en` |
| The five labels | `권장:` `팁:` `참고:` `경고:` `주의:` - same colours, same bold, the colon inside `<b>` |
| Kept in Latin | product and format names (`Bullet Hero`, `JSON`, `BPM`), file extensions, keyboard keys |
| Technical names (`#D4B483`) | a UI label quoted in a hint is quoted from `ko.yaml`'s own value for that label; a field, file or format name that is not a UI label stays as in `en` |
| Links | `More:` is `자세히:`; the address names the site's `ko` pages once `DocsPublic/ko/` exists, `/en/` before that - `HintSiteLinksTests` checks it |
| Length | a button or a field label is no wider than the `en` one, a Hangul syllable counting as two Latin characters - Korean words run longer than kanji, so a label is often a shorter word, not a shorter spelling |
| Plurals | none: `{0:plural:no tracks\|1 track\|{} tracks}` is written `트랙 {0}개`. Smart Format's plural rule for `ko` is `Singular` and always picks the FIRST form |

A particle after a variable:

```
wrong: {0}를 삭제합니다       right: {0}을(를) 삭제합니다       better: 삭제할 항목: {0}
```

A labelled paragraph:

```
<color=#E8B04B><b>경고:</b></color> 자식의 구간이 부모를 벗어나면 벗어난 부분은 재생되지 않습니다
```

A window hint's last line:

```
자세히: <link="https://bullethero.vertoker.net/ko/docs/editor/basics/first-level"><color=#59A6FF>첫 레벨: 경로</color></link>
```

## 11. Spanish

`es` is neutral Spanish - one file read in Spain and in Latin America alike. Every rule above holds
as written; Spanish typography collides with three of them, and the house rule wins each time. Terms
come from `DocsPublic/game/es-glossary.md`, and a new recurring term is added there before it is
used - `LocalizationGlossaryTests` enforces its `strict` rows

| Rule | Spanish |
|---|---|
| Register | `tú`, singular, never `vosotros` or `ustedes`; an instruction is an imperative (`Haz clic`, `Arrastra`, `Selecciona`); a button, a menu item or a command is an infinitive (`Guardar`, `Aplicar`, `Eliminar`); a field label or a tab is a noun |
| Vocabulary | words both sides of the Atlantic read the same way: `archivo` not `fichero`, `equipo` or `PC` not `ordenador`/`computadora`, `teléfono` or `móvil` not `celular`, `hacer clic` on the screen and `pulsar` a key |
| Gender | no adjective that agrees with the player (`listo`/`lista`): rephrase around it |
| Capitals | sentence case everywhere, even where `en` is Title Case (`Fijar relación de aspecto`, not `Fijar Relación De Aspecto`); a capital keeps its accent (`Á`, `É`) |
| Loanwords | as the glossary decides - Spanish where the Spanish Unity editor and the rhythm-game communities use it (`capa`, `fotograma clave`, `línea de tiempo`), the English word where they keep it (`prefab`, `hitbox`) |
| Questions, exclamations | `¿…?` and `¡…!`, both marks, always |
| Quotes | straight `"…"`, never `«…»` - `LocalizationStyleTests` refuses guillemets |
| No dash | the dialogue dash and the inciso dash are refused like any em dash: a spaced hyphen ` - `, a comma or brackets |
| No full stop closing a line | no line closes with `.`, as in `en`. A `.` BETWEEN sentences on one line stays |
| No semicolon | as in `en`: split into two sentences or use `,` |
| Ellipsis | `...` at a line end, as in `en` |
| The five labels | `Recomendación:` `Consejo:` `Conviene saber:` `Advertencia:` `Precaución:` - same colours, same bold, the colon inside `<b>`, the sentence after it lowercased |
| Kept in Latin | product and format names (`Bullet Hero`, `JSON`, `BPM`), file extensions, keyboard keys |
| Technical names (`#D4B483`) | a UI label quoted in a hint is quoted from `es.yaml`'s own value for that label; a field, file or format name that is not a UI label stays as in `en` |
| Links | `More:` is `Más:`; the address names the site's `es` pages once `DocsPublic/es/` exists, `/en/` before that - `HintSiteLinksTests` checks it |
| Length | Spanish runs about a quarter longer than English: a button, a tab or a column head is no wider than the `en` one - a shorter word, not a truncated one |
| Plurals | the `en` shape: `{0:plural:sin pistas\|1 pista\|{} pistas}`. Smart Format's plural rule for `es` is the `en` one (`DualOneOther`) |

A labelled paragraph:

```
<color=#E8B04B><b>Advertencia:</b></color> si el tramo de un hijo sale del de su padre, la parte que sobra no se reproduce
```

A window hint's last line:

```
Más: <link="https://bullethero.vertoker.net/es/docs/editor/basics/first-level"><color=#59A6FF>Tu primer nivel: la ruta</color></link>
```

## 12. Portuguese

`pt` is Brazilian Portuguese - the code carries no region, the text is written for Brazil. Every rule
above holds as written; where Portuguese typography disagrees, the house rule wins. Terms come from
`DocsPublic/game/pt-glossary.md`, and a new recurring term is added there before it is used -
`LocalizationGlossaryTests` enforces its `strict` rows

| Rule | Portuguese |
|---|---|
| Register | `você` with third-person verbs, never `tu` and never `vocês` for the player; an instruction is an imperative (`Clique`, `Arraste`, `Selecione`); a button, a menu item or a command is an infinitive (`Salvar`, `Aplicar`, `Excluir`); a field label or a tab is a noun |
| Vocabulary | Brazilian, never European: `arquivo` not `ficheiro`, `tela` not `ecrã`, `salvar` not `guardar`, `excluir` not `eliminar`, `mouse` not `rato`, `celular` not `telemóvel`, `baixar` not `transferir`; `estar` + gerund (`está carregando`), never `estar a` + infinitive |
| Spelling | the 1990 orthographic agreement (`ideia`, `voo`, no trema) |
| Gender | no adjective that agrees with the player (`pronto`/`pronta`): rephrase around it |
| Capitals | sentence case everywhere, even where `en` is Title Case (`Fixar proporção da tela`, not `Fixar Proporção Da Tela`); a capital keeps its accent (`É`, `Ã`) |
| Loanwords | as the glossary decides - Portuguese where the Brazilian Unity editor and the rhythm-game communities use it (`camada`, `quadro-chave`, `linha do tempo`), the English word where they keep it (`prefab`, `hitbox`) |
| Quotes | straight `"…"`, never `«…»` or `“…”` - `LocalizationStyleTests` refuses guillemets |
| No dash | the travessão is refused like any em dash: a spaced hyphen ` - `, a comma or brackets |
| No full stop closing a line | no line closes with `.`, as in `en`. A `.` BETWEEN sentences on one line stays |
| No semicolon | as in `en`: split into two sentences or use `,` |
| Ellipsis | `...` at a line end, as in `en` |
| The five labels | `Recomendação:` `Dica:` `Vale saber:` `Aviso:` `Cuidado:` - same colours, same bold, the colon inside `<b>`, the sentence after it lowercased |
| Kept in Latin | product and format names (`Bullet Hero`, `JSON`, `BPM`), file extensions, keyboard keys |
| Technical names (`#D4B483`) | a UI label quoted in a hint is quoted from `pt.yaml`'s own value for that label; a field, file or format name that is not a UI label stays as in `en` |
| Links | `More:` is `Mais:`; the address names the site's `pt` pages once `DocsPublic/pt/` exists, `/en/` before that - `HintSiteLinksTests` checks it |
| Length | Portuguese runs about a quarter longer than English: a button, a tab or a column head is no wider than the `en` one - a shorter word, not a truncated one |
| Plurals | the `en` shape: `{0:plural:sem faixas\|1 faixa\|{} faixas}`. Smart Format's plural rule for `pt` is the `en` one (`DualOneOther`), and the explicit zero form keeps CLDR's "0 counts as one" out of the text |

A labelled paragraph:

```
<color=#E8B04B><b>Aviso:</b></color> se o intervalo de um filho sair do intervalo do pai, a parte que sobra não é reproduzida
```

A window hint's last line:

```
Mais: <link="https://bullethero.vertoker.net/pt/docs/editor/basics/first-level"><color=#59A6FF>Seu primeiro nível: o roteiro</color></link>
```

## 13. German

`de` is standard German as written in Germany - no Austrian or Swiss variant. Every rule above holds
as written; where German typography disagrees, the house rule wins. Terms come from
`DocsPublic/game/de-glossary.md`, and a new recurring term is added there before it is used -
`LocalizationGlossaryTests` enforces its `strict` rows

| Rule | German |
|---|---|
| Register | `du`, lowercase (`du`, `dein`, `dich`), never `Sie` and never `ihr` for the player; an instruction is an imperative (`Klicke`, `Ziehe`, `Wähle`); a button, a menu item or a command is an infinitive (`Speichern`, `Übernehmen`, `Löschen`); a field label or a tab is a noun |
| Vocabulary | the vocabulary of German software: `Datei`, `Einstellungen`, `Speichern`, `Maus`, `Bildschirm`, `herunterladen`; `ß` where the spelling has it (`Größe`, `groß`), never `ss` for it |
| Capitals | German sentence case: the first word and every noun capitalised, nothing else - never English Title Case (`Seitenverhältnis fixieren`, not `Seitenverhältnis Fixieren`). The capital `ẞ` is not used: several of the game's fonts lack it |
| Compounds | one word or hyphenated as Duden allows; the glossary fixes each recurring one once (`Leveleditor`, `Keyframe-Interpolation`). A hyphen joins an English word to a German one where one word would be unreadable |
| Loanwords | as the glossary decides - German where the German Unity editor and the rhythm-game communities use it (`Ebene`, `Zeitleiste`), the English word where they keep it (`Keyframe`, `Prefab`, `Hitbox`, `Beat`); a kept English noun is capitalised and takes a German article |
| Quotes | straight `"…"`, never `„…"`, `»…«` or `«…»` - `LocalizationStyleTests` refuses guillemets |
| No dash | the Gedankenstrich is refused like any em dash: a spaced hyphen ` - `, a comma or brackets |
| No full stop closing a line | no line closes with `.`, as in `en`. A `.` BETWEEN sentences on one line stays; an abbreviation (`z. B.`) is written out or moved away from the line end |
| No semicolon | as in `en`: split into two sentences or use `,` |
| Ellipsis | `...` at a line end, as in `en` |
| The five labels | `Empfehlung:` `Tipp:` `Gut zu wissen:` `Warnung:` `Vorsicht:` - same colours, same bold, the colon inside `<b>`; the sentence after it starts lowercase unless its first word is a noun |
| Kept in Latin | product and format names (`Bullet Hero`, `JSON`, `BPM`), file extensions, keyboard keys |
| Technical names (`#D4B483`) | a UI label quoted in a hint is quoted from `de.yaml`'s own value for that label; a field, file or format name that is not a UI label stays as in `en` |
| Links | `More:` is `Mehr:`; the address names the site's `de` pages once `DocsPublic/de/` exists, `/en/` before that - `HintSiteLinksTests` checks it |
| Length | German runs about a third longer than English, with long compounds, and UI Toolkit does not hyphenate: a button, a tab, a column head or a field label is no wider than the `en` one - a shorter word or an accepted abbreviation, not a truncated one |
| Plurals | the `en` shape: `{0:plural:keine Spuren\|1 Spur\|{} Spuren}`. Smart Format's plural rule for `de` is the `en` one (`DualOneOther`) |

A labelled paragraph:

```
<color=#E8B04B><b>Warnung:</b></color> ragt die Spanne eines Kindes über die seines Elternobjekts hinaus, wird der überstehende Teil nicht abgespielt
```

A window hint's last line:

```
Mehr: <link="https://bullethero.vertoker.net/de/docs/editor/basics/first-level"><color=#59A6FF>Dein erstes Level: der Weg</color></link>
```

## 14. French

`fr` is standard French as written in France, read the same way in Belgium, Switzerland and Canada. Every rule above
holds as written; where French typography disagrees, the house rule wins - except the space before `? ! :`, which
French keeps, as a no-break space. Terms come from `DocsPublic/game/fr-glossary.md`, and a new recurring term is
added there before it is used - `LocalizationGlossaryTests` enforces its `strict` rows

| Rule | French |
|---|---|
| Register | `tu`, never `vous` for the player; an instruction is an imperative (`Clique`, `Fais glisser`, `Sélectionne`); a button, a menu item or a command is an infinitive (`Enregistrer`, `Appliquer`, `Supprimer`); a field label or a tab is a noun |
| Vocabulary | the vocabulary of French software: `fichier`, `paramètres`, `enregistrer`, `souris`, `écran`, `télécharger`; `cliquer` on the screen and `appuyer sur` a key |
| Gender | no adjective that agrees with the player (`prêt`/`prête`): rephrase around it |
| Capitals | sentence case everywhere, even where `en` is Title Case (`Verrouiller le format d'image`, not `Verrouiller Le Format D'Image`); a capital keeps its accent (`É`, `À`, `Ê`) |
| Loanwords | as the glossary decides - French where the French Unity editor and the rhythm-game communities use it (`calque`, `image clé`), the English word where they keep it (`prefab`, `hitbox`, `checkpoint`) |
| Space before `? ! :` | a no-break space U+00A0, never a plain space (it lets the mark wrap onto its own line) and never none; the same before `%` after a number. `LocalizationStyleTests` refuses a plain space before `? ! :`. The narrow U+202F is not used: no font of the game has it |
| Apostrophe | the straight `'` (`l'objet`, `d'un niveau`), never `’` - search and the keyboard type the straight one |
| Quotes | straight `"…"`, never `«…»` - `LocalizationStyleTests` refuses guillemets |
| No dash | the incise dash is refused like any em dash: a spaced hyphen ` - `, a comma or brackets |
| No full stop closing a line | no line closes with `.`, as in `en`. A `.` BETWEEN sentences on one line stays |
| No semicolon | as in `en`: split into two sentences or use `,` |
| Ellipsis | `...` at a line end, as in `en` |
| The five labels | `Recommandation :` `Conseil :` `Bon à savoir :` `Avertissement :` `Attention :` - same colours, same bold, the U+00A0 and the colon inside `<b>`, the sentence after it lowercased |
| Kept in Latin | product and format names (`Bullet Hero`, `JSON`, `BPM`), file extensions, keyboard keys |
| Technical names (`#D4B483`) | a UI label quoted in a hint is quoted from `fr.yaml`'s own value for that label; a field, file or format name that is not a UI label stays as in `en` |
| Links | `More:` is `Plus :`; the address names the site's `fr` pages once `DocsPublic/fr/` exists, `/en/` before that - `HintSiteLinksTests` checks it |
| Length | French runs about a quarter longer than English: a button, a tab or a column head is no wider than the `en` one - a shorter word, not a truncated one |
| Plurals | TWO forms, never the `en` three: `{0:plural:{} piste\|{} pistes}`. Smart Format's rule for `fr` (`DualFromZeroToTwo`) picks the first form for 0 and 1 and the second for the rest, whatever the count of forms, so a third is never shown and `en`'s zero form has no slot - `0 piste` is correct French. `LocalizationStyleTests` checks the form count |

A labelled paragraph (the space inside `<b>` is U+00A0):

```
<color=#E8B04B><b>Avertissement :</b></color> si l'intervalle d'un enfant dépasse celui de son parent, la partie qui dépasse n'est pas jouée
```

A window hint's last line:

```
Plus : <link="https://bullethero.vertoker.net/fr/docs/editor/basics/first-level"><color=#59A6FF>Ton premier niveau : le parcours</color></link>
```
