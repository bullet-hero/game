# Image loading: the author/player split, and the three Unity facts it is written against

> **Status:** built and shipped; recorded 2026-09-08. **Nothing here was measured on a device** -
> the numbers are memory arithmetic and format contracts - and three axes (`AlphaEdges`, a whole-level
> `MemoryBudget`, ASTC via KTX2/Basis) are deliberately not taken, each for a reason stated in
> "Still open".
A level's images used to load one way and one way only: decoded into whatever `ImageConversion
.LoadImage` picked, kept readable, never resized, never compressed, no mip-maps. The guide stated
that as a fact an author had to plan around ("width times height times 4 bytes, always"). This is
what replaced it, why the design is split the way it is, and what is still open.

## The question that started it

"The guide says textures load uncompressed - can they be compressed, and what are the options."
Answering it turned up three things worth separating:

1. **A whole copy nobody needed.** `LoadImage` defaults to `markNonReadable: false`, so every image
   kept a CPU copy beside the GPU one - twice the memory, for a readback nothing performed. The one
   consumer that reads a level texture's pixels (`GeneratorExternalInputsService`) goes through a
   blit and `ReadPixels`, which works on a non-readable source.
2. **An opaque PNG paying for transparency forever.** `LoadImage` picks the format from the
   CONTAINER: JPG becomes RGB24, PNG becomes ARGB32 whether or not it uses its alpha channel. And
   an alpha channel is exactly what `ShapeInstancesGroup.IsFormatOpaque` reads to decide the render
   path - so an ordinary opaque PNG was blended, with no early-Z, on content measured at 95-97% of
   GPU time in the fragment stage.
3. **No bound at all on what a level can cost.** No size cap, so one 8192 image is 256 MB before
   anything is drawn.

## The design: two halves that cannot express each other

**The author says what a picture IS. The player's device says what to do with pictures of that
kind.** Neither half can state the other's, and that is the whole point: a level has to play the
same on a phone and a workstation, so an author who could pin the memory format would be authoring
someone else's budget; a player must never be asked what a picture depicts.

- Author: `TextureResource.Kind` (SDK `TextureKind` - `Auto`/`Photo`/`Graphic`/`PixelArt`).
- Player: `UserSettings.Graphics.Textures` (`TexturesGraphicsSettings` - `Compression`/`SizeLimit`/
  `Mipmaps`), every field `Auto` by default, resolved per platform.
- They meet in exactly one place, `Core`'s `TextureLoadPlanner`, under two rules: **a kind may only
  ever restrict** (pixel art is never compressed, never mip-mapped, always point-sampled, however
  the player set those), and **the size cap may not be refused by any kind** - it is what bounds the
  worst case a level can inflict.

Auto resolves to: compress on mobile, not on desktop; cap at 2048 on mobile, 4096 on desktop;
mip-maps on everywhere. Both authored tiers stay untouched by any of it.

## What the tests measured, and what the code does about it

`Core.Tests`' `TextureDecodeContractTests` exists because the documentation states none of this
completely. All three were measured on Unity 6000.5.3f1, and all three shaped `TextureDecoder`:

| Fact | Consequence |
|---|---|
| `LoadImage` takes the format from the container - PNG always arrives with an alpha channel | An opaque PNG is repacked into RGB24, which is the one change here that is not a quality trade: same pixels, less memory, opaque render path |
| `Compress` picks BC1 or BC3 from whether the SOURCE had alpha | Repacking first is also what makes compression 8x instead of 4x on opaque images |
| `Compress` on a side that is not a multiple of 4 does **nothing at all** - and logs an error per texture | The decoder rounds a size to the nearest multiple of 4 before compressing, capped so rounding can never break the size cap |

Two more, pinned by the same file: `LoadImage` DOES keep the mip-chain the texture was constructed
with (so mip-maps cost no extra pass), and `markNonReadable: true` really does drop the CPU copy.

`ImageHeaderReader` answers "can this file be transparent at all" from 33 bytes of header - PNG
colour type plus a `tRNS` walk, JPEG never. Content is deliberately never scanned: that would be a
CPU read of every user image at load, which is the cost `Core`'s CLAUDE.md had already rejected when
it made the verdict format-only.

## What shipped

- SDK: `TextureKind` + `TextureResource.Kind`; `TexturesGraphicsSettings` + three enums, hung off
  `GraphicsSettings`. Both additive, both domains stay at `(1, 0)`.
- `Core`: `ImageHeaderReader`, `TextureLoadPlanner`, `TextureDecoder`; `ResourceContext` now carries
  the player's settings (a live reference) and the resource's kind, and `IResourceLoader.Load` takes
  the context. `LevelLoaderService` loads level logos under the same plan.
- Editor: a Kind dropdown on the resource row, `OpLevelTextureResourceKind` +
  `LevelResourcesService.SetTextureKind` (which reimports, since a kind is an input to LOADING).
- Settings screen: the three dropdowns, read when a level's resources load rather than pushed.
- The guide's images article and the mobile article were rewritten where they stated the old
  behaviour as fact.

## Stage 2: the other three axes, and one defect found on the way

The first version shipped ONE field on the author's side and THREE on the player's, which is the
thinnest form of the split that works at all. Four gaps closed here, every one additive with a zero
default, so no model generation moved and no migrator exists.

**A tiling texture was inexpressible.** `TextureResourceUV`'s tiling half has always reached the
shader as `_BaseMap_ST`, and `TextureDecoder` hard-coded `TextureWrapMode.Clamp` - the single write
site of a wrap mode in the whole project - so a tiling UV could only ever stretch one row of pixels
across whatever it was meant to repeat over. `TextureWrapKind` (`Clamp`/`Repeat`/`Mirror`) is the
author's alone: what lies outside an image is composition, and no device has an opinion about it.

**An opaque PNG with an unused alpha channel paid for blending forever.** The header proves a file
*cannot* be transparent and the decoder already stripped those; what nobody can prove cheaply is
that an alpha channel which EXISTS is 255 everywhere, since that needs every pixel read - the cost
`Core`'s CLAUDE.md rejected the first time round. `TextureAlpha` (`Auto`/`Opaque`) is therefore a
CLAIM, unverified, and unlike `ShaderType.Auto` it *can* change how a level looks if it is wrong.
That is the trade `ShapeObject.ShaderType = Opaque` already makes, and the per-row readout below is
what keeps a wrong claim diagnosable. An enum rather than a bool because `Cutout` is the obvious
next member.

**`Gradient` is the fifth kind**, and the opposite trade from a photo despite looking like one: a
block format stores two 5:6:5 endpoints per 4x4 block, so a gradual ramp comes back banded however
carefully it is encoded. It refuses compression outright, like `PixelArt`, and refuses nothing else.
**The cost is recorded rather than discovered later**: two of five kinds now refuse compression, and
a gradient is a large backdrop by nature where pixel art is small and already exempt below
`MinCompressedSide` - an author who classifies everything `Gradient` quadruples a phone's texture
memory, and only the size cap still holds.

**Two decisions were wired to the wrong half.** `CompressHighQuality` came from the kind
(`kind != Photo`), and the encoder's effort yields the same size in the same format either way, so
all it trades is the player's own loading time; sampling likewise is how a device draws. Both moved
to `TexturesGraphicsSettings` with an `Auto` that reproduces the old derivation - except
`Filtering.Auto`, which resolves to Trilinear wherever mip-maps are on. That IS a behaviour change
for every existing level, taken deliberately: it is free in memory and removes the seam where one
mip level takes over from the next.

### The defect the `Filtering` setting would have introduced

`TextureDecoder.Repack` read `plan.Filter` in three places, and one of them was not a sampling
decision at all: `plan.Filter != FilterMode.Point` chose whether to halve progressively or blit
straight to the target. That conflation was correct only while the sole producer of `Point` was
`TextureKind.PixelArt`.

The moment a player could pick Point globally, a 4096 photograph capped to 1024 would have taken the
direct path with a point-filtered source - one pixel in sixteen kept, the rest discarded, which is
exactly the aliasing the halving loop exists to prevent and which the mip chain cannot repair
afterwards because the detail is gone. Silent, visible only as a shimmering backdrop, and diagnosed
by an author as "my level looks different on someone else's machine".

`TextureLoadPlan` therefore carries **`Filter`** (how the finished texture is sampled - the player's,
kind may veto) and **`Resample`** (how it is filtered while being resized - the kind's alone, `Point`
for pixel art and `Bilinear` for everything else). `Core.Tests`'
`PlayerFilter_NeverChangesHowAnImageIsResampled` and
`PointFilterWithBilinearResample_StillAveragesWhileDownscaling` are the two halves of the regression.

### Everything else that shipped

- **`TextureAuthoring`** (`Core/Models/`) bundles the author's three answers, so `ResourceContext`
  carries one value rather than a field per axis and `Resolve` stays four arguments.
- **`TextureLoadReport`** (`Core/Utils/`) - what one image actually became, DERIVED from the file's
  header plus the live texture and never stored, since a stored report is one more thing that can
  disagree with what it describes. No `Texture2D` and no `Profiler` in any signature, which is what
  makes it testable; the memory figure is a formula summed per mip level rather than the platform's
  own answer.
- **Editor**: a foldout on the texture resource row (Alpha, Wrap, the readout), `Kind` staying on the
  collapsed row. Expansion is held in a `HashSet<TextureResourceId>` owned by the view rather than in
  the `Foldout`'s own value - a `ListView` recycles elements, so element state follows whichever row
  an element currently shows, and a row scrolled away would otherwise come back expanded on top of a
  different resource. The list moved to `virtualization-method="DynamicHeight"`, without which the
  expanded content is simply clipped.
- **Settings**: two more dropdowns, and a fix that had to land in the same change. Every texture
  dropdown now states its order explicitly (`Services.Shared`'s `SettingsEnumOrders`) instead of
  letting `LocalizedEnumDropdown` fall back to `Enum.GetValues`, which sorts by the member's NUMBER -
  and `Side512 = 5` would have read after `4096`. Supplying an order is also what stops an index
  equalling a member's value, so the three `(TextureSizeLimit)field.index` reads and the
  `field.index = (int)value` writes moved to `Value`/`SetValueWithoutNotify` at the same instant.
  Those three dropdowns were also never `Dispose`d; they are now.

## Stage 3: the veto split out of `Kind`, wrap per axis, and sampling given to the author

The question that opened this stage was whether an author can configure an import the way they want.
The answer was that the vocabulary was rich enough only where the axes were already separate - and
`TextureKind` was carrying **four** unrelated decisions at once: what the picture is, whether a device
may compress it, whether it may mip-map it, and whether it is drawn sharp. So the only way to ask for
one of those answers was to accept the other three, and the only way to ask for a look the five kinds
had no word for was to lie about the content. Three axes were added, one field became two, and the
author's half went from three fields to six.

**`TextureCompressionKind` (`Auto`/`Allow`/`Refuse`) is the compression veto, extracted.** `PixelArt`
and `Gradient` used to refuse compression as a property of what they were, which made two real cases
unsayable in opposite directions: a photograph carrying one precious ramp could only be protected by
calling it a `Gradient`, and a pixel-art tile that was perfectly happy compressed had no way to give
the memory back. `Auto` keeps the old veto as a SEED, so no level changed. **`Allow` beats the seed
and `Refuse` beats the player; neither may DEMAND compression** a device turned off, because that
direction spends nothing, and neither touches the size cap - the one number no author-side axis has
ever been allowed to move.

**`TextureSampling` (`Auto`/`Smooth`/`Sharp`) is the axis this stage was actually asked for**, and it
is the one that reverses a Stage 2 decision. Filtering was moved to the player then on the grounds
that "filtering is how a device draws", which is half true: whether an image blends between MIP LEVELS
(bilinear against trilinear) is a device cost, but whether its pixels are blurred or hard is a LOOK -
point and bilinear sampling are the same silicon on every platform this ships to, so there is no
budget for a player to protect and the level's own appearance is the only thing at stake. The author
therefore WINS outright over `Filtering.Point`, which is the first author axis that overrules an
explicit player choice, and the resolution order in `TextureLoadPlanner`'s header is written out per
axis now rather than as one rule: memory may only be refused, a look wins, composition has no player
half at all.

**`Sampling` is deliberately NOT wired to `Resample`**, which is the Stage 2 defect restated one level
up. Refusing to be AVERAGED while being scaled down is a property of pixel art; asking for hard pixels
on screen is a look. Wiring the two together would have handed a `Sharp` photograph the
direct-blit path and thrown fifteen pixels in sixteen away going 4096 to 1024 - the same silent
aliasing, reached through the new axis instead of through the player's.

**The mip veto stayed with the kind**, and is now the only thing a kind decides on its own. It is not
"preserve this image": refusing mip-maps trades aliasing when the image is drawn small for memory,
which is the opposite trade to refusing compression. Pixel art refuses them because a lower mip level
IS a blurred copy, which is exactly what the kind exists to forbid, and `Sampling.Smooth` cannot
restore them.

**`Wrap` became `WrapU`/`WrapV`.** One field could only stretch or repeat both axes, so a strip that
tiles along X and is clamped on Y - ordinary content, and the shape a tiling UV is most often used for
- was inexpressible. `TextureDecoder` writes `wrapModeU`/`wrapModeV` separately; `wrapMode` sets all
three at once and would flatten the pair into whatever U said. **This is the one part of the stage
that is not additive**: the keys are `wrap_u`/`wrap_v`, an older file reads back Clamp on both axes,
and a level that had authored a repeat needs one re-save. Rule 11 is what makes that cheaper than a
migrator, and the field shipped recently enough that no level in the corpus had used it.

**What it cost elsewhere**: two new operations (`OpLevelTextureResourceSampling`,
`...Compression`), the wrap operation taking BOTH axes as one undoable step (a strip's two edges are
one authored answer, and one step is also what makes "did anything change" answerable), three more
dropdowns behind the resource row's foldout, and eleven new localization entries plus one rename that
kept its id. `LevelResources` and `UserSettings` both stay at generation 1.

**What the report says now**: one wrap word when the axes agree, both when they do not. Every other
image would otherwise grow a second identical word for a case it is not in.

## Still open

- **Nothing has been measured on a device.** The numbers here are memory arithmetic and format
  contracts; what compression costs in load time on an Adreno 618, and whether ETC2's quality is
  acceptable on real content with alpha, are both untested. That is the same prerequisite
  `SHADER_HISTORY.md` states for everything after it.
- **Mobile gets ETC/EAC, not ASTC.** `Texture2D.Compress` offers no choice. The path to ASTC is
  KTX2/Basis (`com.unity.cloud.ktx`), which means a second image format inside a level folder and an
  encoder step - deliberately not taken yet.
- **A changed setting only reaches the next load.** Reimport applies it in the editor; a running
  level keeps what it decoded with.
- **Three axes are deliberately not taken yet**, each for a stated reason: `AlphaEdges` (bleeding
  colour into transparent pixels to kill filtering fringes) needs its own blit pass, i.e. a pipeline
  change rather than a data one; a whole-level `MemoryBudget` needs a two-pass resource load (read
  every header, then hand out per-image caps) and is the only thing that would bound what a level
  costs in total rather than per image; and an `Importance` hint only means something once there is
  a budget to sacrifice against.
- **A per-image mip veto is the fourth**, and the only gap Stage 3 left where it found one: an image
  drawn at 1:1 (a UI-like sprite) pays a third of its memory for a chain nothing samples, and the
  author cannot say so - `Mipmaps` is global and the kind's veto belongs to `PixelArt` alone. It was
  left out because refusing mip-maps is a memory-against-aliasing trade rather than a preservation
  one, so it wants its own three-value axis and its own reasoning, not a fold into an existing field.
- **`TextureAlpha` still has no `Cutout`**, named as the obvious next member since the enum was
  written. Alpha that is only ever 0 or 1 is packable into a one-bit format (ETC2_RGBA1, BC1 with
  alpha) rather than paying for a full channel.
- **The new dropdowns carry no tooltip.** `Kind` is the only field on the row that has one, and
  `Allow`/`Refuse` is the pair whose meaning is least guessable from three words.
- **The readout reads the source file synchronously** when a row is expanded, and only for a
  `LevelPath`/`AbsolutePath` resource - a `DirectUrl` one reports its source as unknown rather than
  issuing a web request from a settings row.
- **Rounding for compression changes an image's proportions by up to two pixels per axis.** Below
  `TextureLoadPlanner.MinCompressedSide` (64) nothing is compressed at all, which is what keeps that
  from being visible on small sprites.
