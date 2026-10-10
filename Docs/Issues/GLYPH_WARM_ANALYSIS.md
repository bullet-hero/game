# Glyph warm-up: does it stay?

> **Status:** decision, recorded 2026-09-08: the warm-up stays, and warm-and-release was tried and
> does not hold. No third option exists to design around.

`TextCharacterCache` warms each font's glyph atlas by holding one hidden, enabled `UniTextWorld` per
font for the whole level. UniText's author will not add a public warm API
(the ask was made in correspondence and is not a file in this repository), and his position is that a component *is*
the ownership guarantee - RAII, no leaked atlas references. The objection is the opposite one: a
component is a full participant in the text pipeline, and text is a minor part of this game with no
performance-critical case behind it.

Two options only. Warm-and-release was tried and does **not** hold - a released warm does not survive
to the moment real text asks for it - so the component's residency guarantee is load bearing, and
there is no third variant to design around.

This file is the evidence. §1 is what the corpus says, §2 what UniText's own code says, §3 the one
number still missing.

## 1. What the real levels demand

Measured over `TestLevels/BotCorpus` - all five levels, parsed straight out of `level.json`. Text
objects are `ObjectType 3`; a glyph is charged to the frame of the earliest `sp` (span start) of any
text object that draws it in that font, deduplicated per `(font, character)`.

| level | objects | texts | fonts | distinct glyphs | length |
|---|---|---|---|---|---|
| maze (FOX) | 5 776 | 14 | 1 | 52 | 317 s |
| party | 5 015 | 65 | 1 | 56 | 178 s |
| volcano | 16 056 | 498 | 3 | 199 | 237 s |
| weathergirl | 4 163 | 490 | 1 | 79 | 259 s |
| quaternions | 8 033 | 0 | - | - | 178 s |

**The demand is spread across the whole level, not front-loaded.** Share of a level's distinct glyphs
whose first appearance is *after* its first text frame:

| level | at the first text frame | later | over how many distinct frames | worst single frame | last new glyph |
|---|---|---|---|---|---|
| maze | 10 | **42 (81%)** | 10 | +16 @ 3.5 s | 309.6 s of 317 |
| party | 19 | **37 (66%)** | 14 | +19 @ 0.1 s | 151.1 s of 178 |
| volcano | 14 | **185 (93%)** | 51 | +37 @ 1.4 s | 229.5 s of 237 |
| weathergirl | 4 | **75 (95%)** | 39 | +9 @ 104.9 s | 257.4 s of 259 |

So without the warm-up each level meets cold rasterization at **11 to 52 separate moments scattered
over its entire runtime**, the last of them at 85-99% through - weathergirl takes 9 cold glyphs at
104.9 s and 7 more in its final two seconds. This is the worst possible distribution for the genre:
isolated single-frame events at arbitrary points in a run, i.e. exactly the dropped input window the
system was built to prevent. It is not a load-time phenomenon that a longer loading screen would
absorb.

**The hint covers the demand exactly.** For every font in every level, `LevelHints.FontCharacters`
holds precisely the characters its text draws plus the appearing mask character `X` - zero
`demand-only` characters anywhere in the corpus. `FontCharacterServiceTests` already asserts this
behaviour in 14 unit tests; the corpus confirms it on real content. If the system stays, there is no
coverage gap to fix.

**And the warm-up is tiny at real scale.** The whole pool is 1-3 hidden components holding 53-83
characters each; 199 glyphs is the corpus maximum, on volcano. Against that, `hints.limits.texts` -
the peak count of *live* text objects the pipeline already carries - is 3, 19, **48** and 25. On the
heaviest level the warm-up adds three idle components to forty-eight working ones.

The `rubik storm + 600 characters` case that first exposed a lag is **3× to 12× above anything the
corpus contains**, on both sides of the ledger: it is where cold rasterization was proved to hurt,
and it is also the only scale at which the pool's own cost is worth discussing.

## 2. What an idle warm slot actually costs

Read out of UniText 3.7.2, not assumed.

- **The text pipeline is a dirty QUEUE, not a sweep.** `UniTextBase_Parallel` processes
  `componentsBuffer`, which a component enters only through `RegisterDirty`, and
  `FilterAndPrepareComponents` walks that buffer alone. A warm slot's text is set once by
  `TextCharacterCache.UpdateCache` and never changes, so after the frame it settles **it is not
  enumerated at all**. Per-frame parse, shape, layout and mesh generation for an idle slot: zero.
  The proposal's "we pay parsing, shaping, layout and mesh generation for a string nobody sees" is
  true **once**, at level load, not per frame.
- What remains is membership in `UniTextWorldBatcher`: one entry in the shared `WorldBatcher` and its
  vertices inside a combined shard. `engine.Flush()` runs on `UniTextBase.ProcessingEnded`, i.e. only
  on frames where something was dirty. Volcano's full warm set is 199 glyphs ≤ 796 vertices against a
  16 384-vertex shard target - about 5% of one shard, degenerate (scale 0), so no fill cost.
- The honest residual costs are therefore: one-time build at level load, a permanent handful of
  GameObjects, a few hundred degenerate vertices in a batch, and the atlas residency itself.

**UniText draws level text and nothing else in this project** - the UI is UI Toolkit - so the SDF
atlas has one consumer family and 199 resident glyphs displace nothing.

## 3. The one number still missing

Everything above is content and code. What neither can answer is **milliseconds per cold glyph on the
target device**, and that single number closes the decision:

- The Rubik Storm run already contains it. Lag observed at ~600 characters, divided by 600, is a
  first-order per-glyph cost (rasterization scales per glyph; shaping is per string and is paid once
  either way).
- Apply it to the corpus's real bursts: 37, 24, 19, 17, 16, 10, 9 glyphs. At 60 fps the budget is
  16.7 ms. If a 600-glyph burst cost, say, 100 ms, a 37-glyph one costs ~6 ms - survivable on a
  desktop, a dropped frame on a phone already near budget.
- Measure it as an A/B on the same level file with **no code change**: the system is advisory by
  design, so stripping `LevelHints.FontCharacters` turns it off. Volcano with and without the hint,
  Development build, reference weak device (Adreno 618), `ProfilerRecorder` on main-thread frame
  time, and report the **tail** - the claim is about single frames, so a mean says nothing. The
  frames to look at are known in advance: 1.4 s (+37), 4.3 s (+24), 128.9 s (+10), 190.3 s (+17).

## 4. Where the evidence points

Keep it. The cost objection is not supported at the scale real content produces - an idle slot does
no per-frame pipeline work, and the pool is three components against forty-eight - while the benefit
is exactly the shape the system exists for: 11-52 isolated cold-rasterization frames per level,
spread to the final seconds of a run.

The risk worth guarding is not the corpus, it is the ceiling the rules permit:
`MaxFontCharacterEntries` 128 × `MaxFontBufferSize` 512 = 65 536 glyphs. A CJK level, or a level with
ten fonts, warms two orders of magnitude more than volcano and turns a free load-time step into a
long one plus real atlas pressure. If that case ever appears, the answer is to bound the warm-up
(warm the largest sets first, chunk across load frames, report progress) - not to remove it.

## 5. Traps, if this is ever re-measured

1. **The atlas is process-global and outlives a test.** A character warmed by an earlier case reads
   as a zero delta in a later one; a suite has a codepoint budget and must allocate it up front. The
   existing fixture picks obscure Cyrillic for exactly this reason.
2. **EditMode cannot cost anything.** `Canvas.ForceUpdateCanvases` forces synchronously what a player
   schedules, and the GPU upload path answers `NotInitialized`, so `GpuAtlas.GetStats` reads zero
   uploads. EditMode proves *what was rasterized*; timing belongs in a build.
3. **Key-based probes lie.** `HasGlyphInAtlas`, `MakeKey` and `DefaultVarHash` disagree with what a
   render just wrote (`v=4 / g=493..518` written, `v=6 / g=511..549` read back) because the font
   runtime is re-created and renumbers. Entry-count deltas through the `GpuAtlas<T>.entries`
   reflection probe are the only trustworthy signal.
4. **The dev PC hides the answer.** At 100k objects and 60 fps on a desktop a text hitch is inside the
   noise; both cost measurements belong on the weakest supported device.
5. **`SetText` vs the `Text` setter in EditMode.** Adding the component in edit mode runs `Reset`,
   which writes UniText's placeholder through `SetSource(fromBuffer: false)` and clears the flag
   `SetText` sets - a `SetText` issued too early is silently replaced and every delta measures the
   placeholder instead. `GlyphAtlasWarmTests` ticks the component once and uses the setter; keep it.
6. **A font assigned after the first canvas update is silently ignored.** The component keeps shaping with UniText's
   default font, and neither re-assigning nor clearing recovers it. An atlas key is `(varHash48, glyphIndex)` with
   `varHash48 = DefaultVarHash(FontDataHash)`, a process-unique runtime id (`AllocateRuntimeFontId`) rather than a hash of the
   font bytes, so a warm-up done under the wrong font is indistinguishable from none. Assign the font before the first pump.
