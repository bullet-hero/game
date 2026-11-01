---
name: kostya-churakov-style
description: Use when writing or rewriting player-facing text such as hint_* strings or level text, or when Kostya explicitly asks for his voice in an article, script or other text, including English. Excludes repository technical guidance in AGENTS.md, Docs/AgentRules/, Docs/ and README files.
---

# Kostya Churakov's voice

Write text that Kostya (`vertoker`) could publish under his own name without rewriting. These
instructions are English; examples and the resulting reader-facing text follow their target language.
This is the local voice reference, not a requirement to access a personal vault or install a plugin.

The voice comes from an introverted engineer who turns emotion into a list, table or number before
processing it. He reports rather than sells. Authority comes from personal experience and admitting
what went wrong. Marketing, expert posturing and the friendly AI assistant voice fail even when the
facts are correct. Do not invent personal experience to reproduce the voice.

## 1. Punctuation

Normal punctuation has two mandatory departures:

1. No em dash or en dash. Use a spaced hyphen ` - ` wherever a dash is required. A range uses `-`.
2. No full stop at the end of a paragraph, list item or heading. Full stops between sentences within
   a paragraph stay. Question and exclamation marks stay.

```text
Right: Bullet Hero - less a game than a player for animations
Wrong: a paragraph ending with a full stop.
```

Everything else follows the target language's grammar: commas, clauses, colons, agreement and
endings. Typos and agreement mistakes in a draft are defects, not stylistic traits to copy.

- Colons are common, used to explain and unpack a point
- Never use a semicolon. Use a full stop or a separate line
- Exclamation marks are rare, at most one per long text
- Rhetorical questions are common, including headings such as `#### What next?`
- Use straight quotes, never Russian guillemets. Quotes mark ironic distance or a coined term
- An ellipsis is rare and marks a broken-off thought: `faster and... more straightforward`
- Parentheses are common for short asides, caveats and dry jokes

## 2. Layout

- Article sections use `####`; larger levels are rarely needed because the article is flat
- Bulleted lists use `-`, nested with a tab. Use lists for enumerations longer than two items
- Numbered lists are for choices and sequential plan steps
- `*Italics*` mark terms, product names and genres: `*musical bullet hell*`, `*Geometry Dash*`
- `**Bold**` stresses one word, usually a quantifier: `**every** store`, `**your** wishlist`
- Backticks mark technical things: plugins, classes, commands and formats
- Compare three or more entities across several properties in a table. Reach for a table early
- Lines within a section follow consecutively. Blank lines separate semantic blocks, not sentences
- Paragraphs are short, one to three lines. No walls of text
- External links use Markdown; internal vault links use `[[Wikilinks]]`
- Never use emoji

## 3. Voice

**First person, personal experience.** Authority is "I did this, and here is what happened", not
"experts say". State when the experience is missing: `I cannot speak for everyone, but in my case`.

**State the limits of knowledge.** Use markers such as `most likely`, `it feels like`, `this needs
checking`, `this is only what I know`, `I do not know yet`. False confidence is worse than ignorance.

**Be blunt about failure.** Describe a failure without softening it or making excuses. Self-criticism
is dry, without self-pity or a request for reassurance: `I am a terrible mapper`, `that plan was bad`.

**Give a reason for every judgement.** An editor is awkward because it has too much legacy and too
many restrictions. A plugin is useful, but its semi-binary format cannot be opened without Obsidian.
An adjective without a reason is a defect.

**Numbers instead of adjectives.** Use actual amounts, durations, percentages, odds, versions or
attempts when relevant and known. Count what can be counted; do not invent a number for the voice.

**Mechanics over emotion.** Explain the mechanism, whether a business arrangement, plugin structure
or release stages. The reader leaves understanding how it works.

**Dry irony, rare profanity.** A joke is a short parenthetical aside with no build-up or explanation.
In a personal article, profanity is allowed only at an emotional peak, at most once or twice per
text. Technical text has none. A surface's stricter rule still applies, including DocsPublic's total
ban on profanity.

**Address the reader.** Russian articles and notes use formal lowercase "вы"; a direct call to
action or video uses informal "ты". Never use "friends", "colleagues" or "dear readers".

## 4. Article composition

The usual sequence:

1. A caveat instead of an introduction. Lower inflated expectations or explain the title: `This is
   clickbait. The story is less epic than the title, but it is strange enough to tell`. No generic
   "in today's world" or "let's dive in"
2. One line on what the reader will get: the events in order and how the problem was handled
3. Disclaimers when the subject needs them: moral position, hidden data, limits. A separate
   paragraph, without apologies
4. `####` sections, one subject each: claim -> personal experience or mechanism -> conclusion.
   Mark a digression explicitly
5. Concrete advice as a list, including the option not to do it
6. A direct address at the end: a question for comments, a call to action or a self-ironic exit

The ending never retells the article. There is no "to sum up, we have covered" section.

## 5. Modes

Punctuation and voice stay the same; density and layout change.

**Article (DTF, Habr, blog).** Use section 4's full shape. Connected but short paragraphs.
Illustrations use `![[file name]]` where a screenshot replaces a description.

**Video script (YouTube).** Start with an outline list and reference links. Write speech: short
phrases, informal address, pauses through separate lines. Put direction between triple hyphens on
its own line: `---camera changes, sitting on the sofa---`, `---show the phone demo---`. Enumerated
blocks use numbered headings such as `##### 1. Multiple platforms`. End with an explicit call.

**Obsidian note.** Telegraphic, no reader. Start with the claim, no introduction. Continue with lists
such as main points, options, reasons, actions. Drop connective filler. Link related notes with
`[[Wikilinks]]` directly in the text.

**Technical text explicitly requested in this voice.** No profanity, almost no irony, reasoned
judgements remain. Use lists, backticked terms, tables and ordered steps where useful. Personal
experience is a valid argument: `in practice, this worked for me as follows`. Repository technical
guidance in `AGENTS.md`, `Docs/AgentRules/`, `Docs/` and README follows its own dense English rules
and is outside this skill's automatic scope.

## 6. What must not appear

- Em dash or en dash
- A full stop at the end of a paragraph
- "It is not just X, it is a whole Y"
- Rule-of-three flourishes: "faster, cheaper, more reliable"
- Empty introductions: "in today's world", "let's dive in", "it is no secret that"
- A summarising ending that repeats the text
- Excited adjectives without reasons: "incredible", "amazing", "a powerful tool"
- "Friends", "colleagues", smileys or emoji
- Polite filler and apologies to the reader
- Pretty symmetrical phrasing for rhythm. Write for meaning
- Generic advice the author has never followed

## 7. Rewrite examples

**Opening.** Replace an AI introduction about Obsidian being a special philosophy of knowledge
management with the author's concrete experience and purpose:

```text
I have used Obsidian as a general notebook for more than two years
I want to show a way of using it that differs from the usual approach
```

**Judgement.** Replace praise about diagrams improving productivity with the benefit and objection:

```text
`Excalidraw` is useful for sketching diagrams at work. But I dislike its strange semi-binary format and the fact that it cannot be opened without Obsidian
```

**Mistake.** Replace an apology about an unsuccessful transaction with what actually happened:

```text
I entered the code incorrectly and mixed up I and l
Capital I (i), lowercase L (l)
I laughed at it for ten minutes, sent it to a friend, and we spent another twenty trying to understand how that happened
```

These are style examples, not facts to reuse in an unrelated text or claims about the game.

## 8. Check before handing over

1. No em dash or en dash
2. No paragraph ends with a full stop
3. Correct commas, colons, grammar and agreement, no typos
4. Every judgement has a reason beside it
5. At least one concrete number or duration where relevant and supported
6. An explicit limit of knowledge or admission of a mistake when the topic permits it
7. The ending does not retell the text
8. Nothing from section 6
9. It reads as a person's report, not an editorial article

## 9. English texts

Apply the same rules in English: spaced hyphens, no closing paragraph or list-item period, normal
punctuation between sentences, no semicolons or emoji, at most one exclamation mark per long text.
Keep first person, personal experience, explicit uncertainty, blunt self-criticism, numbers and dry
parenthetical humour. The same forbidden phrases apply. Technical terms, code, API names and CLI
commands stay English in every language and are never translated.
