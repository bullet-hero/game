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
- **Rounding for compression changes an image's proportions by up to two pixels per axis.** Below
  `TextureLoadPlanner.MinCompressedSide` (64) nothing is compressed at all, which is what keeps that
  from being visible on small sprites.
