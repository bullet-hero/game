# TEXT-STYLE.md — how UI text in this project is written

Every string in the string table follows this. Read it before writing a hint, a guide article or a
tooltip, and read `CLAUDE.md` beside it for where the strings live and how they are synced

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
  reader understand this game faster - "in Project Arrhythmia an object also lives on a stretch of
  time, but the hierarchy is arranged differently" explains, "we are more flexible than the
  competition" does not
- **Punctuation** follows the author's style file: a spaced hyphen ` - ` instead of an em dash,
  straight quotes instead of guillemets, no semicolons, and no full stop closing a line, a paragraph
  or a list item. A full stop BETWEEN sentences on one line stays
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
one means a search and replace over `Strings.csv` and a push. That is the price of having colour at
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

**Another window's BASE key** - it opens here, in the same window:

```
<link="guide_craft_readability"><color=#59A6FF>Читаемость и честность</color></link>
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
  the public `DocsPublic/en/notes/ugc-licensing-policy.md`, the SDK repository from the root `CLAUDE.md`. A site the policy
  names without an address stays plain text
- **Link to the article, not to the section.** A section heading is a plain entry with no window
  behind it, so a link to `guide_section_craft` opens a "Missing hint" window
- **Only from a body.** A summary is one line in a list and is never rich-text-clickable there
- **A window hint may link into the guide too**, and 66 of them do - one `More:` line at the foot,
  pointing at the article that answers the question the panel raises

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

## 7. Article shape

A guide article is 2 to 4 minutes of reading, which in practice is 2000 to 3000 characters per
language. Its three entries are `_header`, `_summary` and `_body` (see `CLAUDE.md`, "`guide_` is the
hint system's opposite half")

- **The summary is one line, plain text, no markup.** It is drawn in a list, where a colour would
  fight the row's own styling and a link would not be clickable
- **The body opens with the answer, not with a preamble.** The first paragraph says what the thing is
- **Bold carries structure, colour carries kind.** `<b>` opens a paragraph's subject, the five
  labels say what a paragraph is for, and the technical colour marks names. Nothing else is coloured
