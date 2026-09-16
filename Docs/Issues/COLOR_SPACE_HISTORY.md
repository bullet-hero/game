# Colour space

> **Status:** decision in force, recorded 2026-09-11: the project renders in Gamma, deliberately.
> Not a change that was made - a default that was examined and kept. Reversing it repaints every
> existing level.

**The project renders in Gamma, and that is a decision rather than a default.** It was a default
until `PRE_RELEASE_STRUCTURAL_ANALYSIS.md` §5 asked the question: nothing in `Docs/` or
`Assets/Code` mentioned colour space at all, Unity 6's URP templates ship Linear, and switching
after content exists changes how every level looks with no per-level way to re-tune it. This file is
the answer, the evidence behind it, and the price of reversing it.

`ProjectSettings/ProjectSettings.asset` → `m_ActiveColorSpace: 0` is the whole setting. Unity has no
per-platform override for it, so that one line is the entire authority.

## Why Gamma

- **The colour path is pass-through from end to end, and that is only correct in Gamma.** There are
  **zero** occurrences of `GammaToLinear`, `LinearToGamma`, `SRGBToLinear` or `LinearToSRGB` in
  `Assets/Code` and in the SDK. An authored colour reaches the framebuffer as the number the author
  typed: it arrives in the shader as a DOTS-instanced `float4` (`_ColorBL/BR/TL/TR`), the four
  corners are lerped in the vertex stage, the fragment does `texColor * color`, and that is the
  output. In Linear every one of those numbers would need converting somewhere.
- **Nothing here is what Linear is for.** Both shape shaders are `Unlit` — there is no lighting in
  this game at all. HDR is off on every platform by its own decision (root `CLAUDE.md`), and URP's
  colour grading is `m_ColorGradingMode: 0` (LDR) to match. `GraphicsSettings.asset`'s
  `m_LightsUseLinearIntensity: 0` is consistent with the same answer. Linear buys correct lighting
  and correct tonemapping; this project performs neither.
- **The editor IS the product.** An author picks a colour and sees exactly that colour, in the
  viewport, in the picker and in the file. The same applies to the shape of a gradient: the four
  corners are interpolated in the authored space today, and interpolating them in linear instead
  produces a visibly different ramp from the same four numbers. Gamma is what makes the format's
  numbers mean what the editor shows.
- **Mobile is first-class and the measured bottleneck is the fragment stage.** `SHADER_HISTORY.md`
  measures an Adreno 618 spending 95-97% of GPU time shading fragments. sRGB conversion on every
  texture sample and every framebuffer write is cheap silicon, but it is paid in exactly the budget
  that has nothing left.
- **Afterbeat interop reproduces the source game only while colour handling matches.** Levels come
  in from a Unity game through `Interop/AfterBeat`; a colour imported from one is the same number
  displayed differently the moment the two projects disagree about the space.

## What Gamma costs, stated honestly

**Alpha blending of overlapping translucent content is mathematically wrong in Gamma**, and this
game is the case where that shows: the menu background alone draws 1000 shapes at alpha 0.1-0.3, and
dense bullet overlap is the genre. Linear blending of the same content is smoother and generally
darker. This is a real loss and the only one — it is not a readability regression so much as a
different look, and authors tune alpha against what they see either way.

Bloom is applied to gamma-encoded values, so it spreads harder than its physical equivalent. With
HDR off the effect is already an approximation, so this changes a look rather than a correctness.

## The audit — everything colour-space dependent, and how it stands

Every item below was checked against the Gamma answer. All are consistent; the last one was not, and
was fixed.

| What | State | Verdict |
|---|---|---|
| `ProjectSettings.asset:49` | `m_ActiveColorSpace: 0` | the single authority, Gamma |
| `GraphicsSettings.asset:77` | `m_LightsUseLinearIntensity: 0` | consistent (and moot — no lights) |
| `UniversalRP.asset:79` | `m_ColorGradingMode: 0` (LDR) | the mode that matches Gamma; HDR grading is the Linear-space one |
| `Unlit2D_Opaque` / `Unlit2D_Transparent` | colour in as instanced `float4`, lerped per corner, `texColor * color` out | no conversion, which is what Gamma requires |
| `ReleaseOpaque.mat` / `ReleaseTransparent.mat` | every colour property `(1,1,1,1)` | 1.0 is 1.0 in both spaces — neutral |
| `OverlayUIPanelService.cs` UI render texture | `GraphicsFormat.R8G8B8A8_UNorm` | non-sRGB, correct under Gamma; would need `_SRGB` under Linear |
| Texture import settings | exactly one asset in the project is non-sRGB — `UniText/Materials/UniTextNoise.png` | a data texture, correct in any space |
| `TextureDecoder.cs` blits | `RenderTextureReadWrite.sRGB` | no-op under Gamma, and the correct intent if it ever moves |
| `GeneratorExternalInputsService.ToPixelTexture` | **was** `RenderTextureReadWrite.Linear` | the one inconsistency — see below |

**The one finding.** `GeneratorExternalInputsService.ToPixelTexture` blits an author's image through
a temporary render texture and reads the pixels back to become level content. It asked for
`RenderTextureReadWrite.Linear` where `TextureDecoder` asks for `sRGB`. Under Gamma
`RenderTextureReadWrite` is ignored entirely, so there was no live defect and no output ever
differed — but the intent that conversion has to keep is *the byte in the author's image becomes the
byte in the object's colour*, and `Linear` is the option that would silently stop doing that the day
the project's colour space moved. Changed to `sRGB`, which is a no-op today and states the right
thing.

## The price of reversing this

Kept so the question can be re-priced without re-deriving it. Four items, and the last is the real
cost:

1. `m_ActiveColorSpace: 1` in `ProjectSettings.asset`.
2. `OverlayUIPanelService`'s descriptor → `GraphicsFormat.R8G8B8A8_SRGB`, or the whole UI composites a
   full gamma out of place.
3. A conversion point for content colour in both shape shaders. It belongs **after** the corner lerp
   in the vertex stage, not before it: converting the four corners first changes the gradient ramp
   authored levels already carry, converting the lerped result preserves it exactly.
4. A visual pass over every existing level, by hand. Nothing automated can answer whether the new
   blend of dense translucent overlap still reads, and that is the whole question.
