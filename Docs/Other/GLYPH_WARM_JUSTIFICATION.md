# Glyph atlas warm-up: why the system stays

The decision was made on numbers taken from real levels and from UniText 3.7.2's own sources. This
file is self-contained: the level context is given here, and §8 is enough to reproduce the
measurement.

**The verdict in three numbers.** Without the warm-up a corpus level meets cold rasterization on
**11-52 separate frames**, scattered across the whole run and reaching **99.4%** of its length. The
warm-up's cost on that same level is **3 idle components against 48 working ones** and **zero**
work per frame after the first. The system stays.

---

## 1. What the system is

`TextCharacterCache` (`Assets/Code/GamePlayer/Providers/`) creates one hidden text component per
font when a level loads, puts that font's whole character set into it and keeps the component
**enabled** for the level's lifetime. UniText rasterizes a hidden component's string in full -
measured, and pinned by `GlyphAtlasWarmTests` - so the frame a character first appears on stops
being the frame it is rasterized on.

**The slot is a canvasless `UniText`, and the "canvasless" is the load-bearing word.** It was a
`UniTextWorld` at scale 0 (alpha 0, rect 0×0, out of every camera's view), which is what UniText
3.7.2 rasterized in full and what 3.8.3 stopped rasterizing at all: a world text resolves its glyph
window by projecting a camera's view onto its own plane, that projection goes through
`Transform.InverseTransformPoint`, and under a zero scale it degenerates and the component's whole
rebuild collapses. Measured under 3.9.2 - a zero-scale `UniTextWorld` adds **zero** atlas entries at
any font size. A `UniText` with no `Canvas` above it owes nothing to a camera: its
`ProjectedEmPixels` is `+∞`, so it is never greeked below the legibility floor, and its
`ResolveDisplayBounds` is null, so collection is unbounded. It also draws less than the old slot did -
with no canvas there is no `CanvasRenderer` output at all. `CacheText.prefab` is no longer used.

The character sets are not computed at load: the editor writes them into the level file itself
(`LevelHints.FontCharacters`, built by the SDK's `FontCharacterService`). The hint is **optional by
design**: a level without one warms nothing and renders identically, simply paying for glyphs as
they first appear. That same property is a free A/B switch - see §6.

Related: the request to UniText's author for a public warm API (made in correspondence, declined -
not a file in this repository) and `Docs/Issues/GLYPH_WARM_ANALYSIS.md` (the method record and the
traps around re-measuring).

---

## 2. The corpus everything was measured on

`TestLevels/BotCorpus`, five levels, all 60 fps. These are the author's levels in full, not a
sample.

| level | objects | text objects | fonts | length | peak live texts |
|---|---|---|---|---|---|
| maze (FOX) | 5 776 | 14 | 1 | 316.6 s | 3 |
| party | 5 015 | 65 | 1 | 177.6 s | 19 |
| volcano | 16 056 | 498 | 3 | 236.6 s | 48 |
| weathergirl | 4 163 | 490 | 1 | 258.9 s | 25 |
| quaternions | 8 033 | 0 | - | 222.8 s | 0 |

"Peak live texts" is `LevelHints.Limits.texts`, the maximum number of text objects drawn at once -
what the text pipeline already carries with no warm-up at all.

The warm-up sets the editor writes: maze 53 characters, party 57, volcano 50 + 83 + 67 = **200**,
weathergirl 80, quaternions nothing. Volcano's text objects split across its fonts 408 / 60 / 30.

---

## 3. The benefit: without the warm-up, cold glyphs are spread across the whole run

A glyph is charged to the frame of the earliest appearance of any text object that draws it in that
font; deduplicated per (font, character).

| level | distinct glyphs | on the first text frame | **later** | frames with a cold glyph | worst burst | last cold glyph |
|---|---|---|---|---|---|---|
| maze | 52 | 10 | **42 (81%)** | 11 | +16 @ 3.5 s | 309.6 s = **97.8%** of length |
| party | 56 | 19 | **37 (66%)** | 15 | +19 @ 0.1 s | 151.1 s = **85.1%** |
| volcano | 199 | 14 | **185 (93%)** | 52 | +37 @ 1.4 s | 229.5 s = **97.0%** |
| weathergirl | 79 | 4 | **75 (95%)** | 40 | +9 @ 104.9 s | 257.4 s = **99.4%** |

Three conclusions, each about the *shape* of the distribution rather than its volume:

**This is not a load-time phenomenon.** Still cold ten seconds into the level: maze 20 glyphs across
8 events, party 23 across 12, volcano **95 across 43**, weathergirl **58 across 30**. A longer
loading screen absorbs none of it.

**The events are isolated and land at arbitrary points.** Median gap between them: volcano 2.6 s,
weathergirl 1.2 s, party 5.7 s, maze 10.4 s. The largest gap runs to 196 s (maze) - three minutes of
clean play and then the next one arrives. The share of affected frames is negligible (0.058% on
maze, 0.366% on volcano), and that is exactly the statistic where an average frame rate shows
nothing while the player loses an input window.

**The tail reaches the finish.** weathergirl takes 9 cold glyphs at 104.9 s and 7 more in its **last
one and a half seconds**; maze takes 2 at 309.6 s of 316.6; volcano takes 17 at 190.3 s and 3 at
229.5 s.

The large bursts, worth having in hand when measuring (level, second, +glyphs):
volcano 1.4 s +37, 4.3 s +24, 190.3 s +17, 0.0 s +14, 1.4 s +12, 128.9 s +10, 207.4 s +8;
party 0.1 s +19, 3.9 s +9; maze 3.5 s +16, 0.0 s +10; weathergirl 104.9 s +9, 29.2 s +8.

---

## 4. The cost: an enabled slot does no per-frame work

The main objection to the system - "a dummy component is a real component, it builds a degenerate
mesh over and over" - was read out of UniText 3.7.2's sources and turns out to be false for a
settled slot:

**The text pipeline is a DIRTY QUEUE, not a sweep over active components.** `UniTextBase_Parallel`
processes `componentsBuffer`, which a component enters only through `RegisterDirty`, and
`FilterAndPrepareComponents` walks that buffer alone. A slot's text is set once by
`TextCharacterCache.UpdateCache` and never changes, so from the frame it settles it is **not
enumerated at all**. Parsing, shaping, layout and mesh generation for a string nobody sees are paid
**once, at level load**, not per frame.

What remains:

| item | volcano (the corpus' worst) |
|---|---|
| components in the pool | **3** against **48** live text objects at peak (+6%) |
| per-frame work in the text pipeline | **0** (the slot is not dirty) |
| vertices submitted by the pool | **0** - a canvasless `UniText` has no `CanvasRenderer` output (it was ≤ 199 × 4 = 796 degenerate ones in `UniTextWorldBatcher`'s combined mesh while the slot was a zero-scale `UniTextWorld`) |
| resident glyphs in the SDF atlas | **200** |
| `engine.Flush()` | on `UniTextBase.ProcessingEnded`, i.e. only on frames where something was dirty |

Atlas residency displaces nothing: **in this project UniText draws level text and nothing else**
(the UI is entirely UI Toolkit), so the SDF atlas has one consumer - the very text the warm-up
exists for.

On scale, separately: the `Rubik Storm + 600 characters` case where the stall was first caught is
**3× to 12× above anything in the corpus**, on both sides of the ledger - cold rasterization and the
pool's own cost alike. No real level comes near it.

---

## 5. The character sets cover the demand exactly

For every font of every level, the set in `LevelHints.FontCharacters` matched the set of characters
that level's text actually draws, plus the mask character `X`. Uncovered characters: **zero across
the whole corpus.**

| level | font | in the hint | text demands | uncovered |
|---|---|---|---|---|
| maze | 1 | 53 | 52 | 0 |
| party | 1 | 57 | 56 | 0 |
| volcano | 3 | 50 | 49 | 0 |
| | 1 | 83 | 83 | 0 |
| | 5 | 67 | 67 | 0 |
| weathergirl | 1 | 80 | 79 | 0 |

The one-character difference is `amsk`, the appearing-effect mask character, drawn in place of
hidden characters and therefore obliged to be warm; `FontCharacterService` puts it there
deliberately, and `FontCharacterServiceTests` pins it (`Build_DefaultMaskIsIncluded`,
`Build_IncludesTheAppearingMask`, `Build_MaskLandsInEveryLanguage`). The corpus confirms the same on
real data.

So if the system stays, **there is no coverage gap** and nothing to fix.

---

## 6. The asymmetry that makes the decision unambiguous

| | without the system | with the system |
|---|---|---|
| when it is paid | 11-52 times per run, up to 99% of its length | once, at load |
| what it is paid with | a frame at an arbitrary moment of play | a one-off build of 1-3 strings + ~0 per frame |
| glyphs at a time | up to 37 | all 52-200 at once, behind the loading screen |
| what the player sees | a dropped frame = a dropped input window | nothing |

The one number still missing is **milliseconds per cold glyph on the target device**. It is not
needed for the decision - the system's cost is near zero whatever that number is - but it is needed
to know how much it would have hurt without one. It is obtained as:

- take the `Rubik Storm + ~600 characters` run already done and divide the observed stall by 600 -
  rasterization is linear in glyphs, shaping is per string and is identical either way;
- apply it to the corpus' real bursts (37, 24, 19, 17, 16, 12, 10, 9) against a 16.7 ms budget at
  60 fps;
- or measure it directly as an A/B on volcano **with no code change at all**: the system is
  advisory, so deleting `LevelHints.FontCharacters` from the level file switches it off. A
  Development build, a weak device (this project's yardstick is an Adreno 618), `ProfilerRecorder`
  on main-thread time, and read the **tail of the distribution**, not the mean. The frames are known
  in advance - 1.4 s, 4.3 s, 128.9 s, 190.3 s.

---

## 7. What to watch from here

The risk is not the corpus but the ceiling the rules permit:
`ResourceRules.MaxFontCharacterEntries` = 128 entries × `TextRules.MaxFontBufferSize` = 512
characters = **65 536 glyphs**. That is two orders of magnitude above volcano. A level with CJK
script, or with ten fonts, turns a free load-time step into a long one and creates real atlas
pressure.

The answer to that case is to **bound** the warm-up, not to remove it: warm the largest sets first,
chunk the work across load frames, report progress (`ILoadingProgress.ReportProgress` already
carries a fraction - the `Baking` stage uses it). Until such content exists, nothing needs doing.

The second thing worth remembering: the "warm and release" variant - free the slot right after
rasterization and rely on the entry surviving in the LRU until the first draw - **was tried and does
not work**. So an enabled component here is not redundancy but the only way to hold the entry, and
UniText's author is right about "a component as the ownership guarantee" in that respect.

---

## 8. Measurement method

The numbers in §2 - §5 come from parsing the `level.json` of the five `TestLevels/BotCorpus` levels
directly, with the game never launched:

- a text object is an element of `game.objs` with type `3`; its font is the `fnid` key, its content
  the `text` key (an `IString` union, from which every string value is taken, including every
  language of a localized text), its lifetime the `sp` key (`FrameSpan` - the first number is the
  start frame, its sign carries the anchor flag, so the absolute value is used);
- a glyph counts as demanded on the minimum start frame among all text objects containing it in that
  font; deduplicated per (`fnid`, character);
- seconds come from dividing by `settings.fps` (60 everywhere), the share of length from
  `settings.fdur`;
- the warm-up sets are read from `hints.fontchrs` (`fnid` + `chrs`), peak live texts from
  `hints.limits.texts`.

One caveat, and it errs **safe**: the model charges all of an object's characters to the frame its
span starts on. The `appr` (appearing) and `fill` (fillment) effects reveal characters gradually, so
the real events would be finer and more numerous still. No text object in the corpus uses either
track, so for this corpus the model is exact.

The UniText facts in §4 were read in
`Library/PackageCache/media.lightside.unitext@…/Runtime`:
`Core/Component/UniTextBase_Parallel.cs` (`componentsBuffer`, `RegisterDirty`,
`FilterAndPrepareComponents`, the `Canvas.preWillRenderCanvases`/`willRenderCanvases`
subscriptions), `Core/Component/UniTextWorldBatcher.cs` (`engine.Flush()` on `ProcessingEnded`, the
16 384 shard target).
