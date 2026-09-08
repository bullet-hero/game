# Image loading: the author/player split, and the three Unity facts it is written against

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
- **The readout reads the source file synchronously** when a row is expanded, and only for a
  `LevelPath`/`AbsolutePath` resource - a `DirectUrl` one reports its source as unknown rather than
  issuing a web request from a settings row.
- **Rounding for compression changes an image's proportions by up to two pixels per axis.** Below
  `TextureLoadPlanner.MinCompressedSide` (64) nothing is compressed at all, which is what keeps that
  from being visible on small sprites.
