# Loading a level's images

Split out of the project's root `AGENTS.md`, which keeps the summary and links here.

Every image a level carries is the author's own file (the game ships none), decoded at runtime by
`ImageConversion.LoadImage`. **How it is decoded is split in two, and the split is the design**: the
author says what the picture IS, the player's device says what to do with pictures of that kind, and
neither can express the other's half. A level has to play the same everywhere, so an author may not
author a device's memory budget; a player must never be asked what a picture depicts.

- **The author's half is six fields on `TextureResource`**, six independent axes, none of them a
  format, a size or a memory budget. `Kind` (SDK `TextureKind`: `Auto`/`Photo`/`Graphic`/`PixelArt`/
  `Gradient`) names what the picture is. `Alpha` (`TextureAlpha`: `Auto`/`Opaque`) answers the one
  question about it a device can read the file and still not know - `ImageHeaderReader` proves a
  file *cannot* be transparent, but proving an alpha channel that EXISTS is 255 everywhere needs
  every pixel read, which `Core`'s AGENTS.md rejects, so the author is the only one who can say it.
  `Sampling` (`TextureSampling`: `Auto`/`Smooth`/`Sharp`) is whether the pixels are blurred together
  or drawn as hard squares. `Compression` (`TextureCompressionKind`: `Auto`/`Allow`/`Refuse`) is
  whether a lossy format may be used at all. `WrapU`/`WrapV` (`TextureWrapKind`: `Clamp`/`Repeat`/
  `Mirror`, **per axis**) say what lies past its edges, which is what finally makes
  `TextureResourceUV`'s tiling half mean something - that data always reached the shader as
  `_BaseMap_ST` while the decoder hard-coded `Clamp`, so tiling could only stretch an edge.
  Each is edited on the row in the editor's resources list and written by its own
  `OpLevelTextureResource*` operation. All are additive with a zero default except the wrap pair,
  which REPLACED a single `Wrap` under new keys (`wrap_u`/`wrap_v`) - so a level written before them
  reads back as `Auto`/`Auto`/`Auto`/`Auto`/`Clamp`/`Clamp`, and a level that had authored a repeat
  needed one re-save (the format still changed in place then, before 1.0.0 - Rule 11).
  **`TextureDecoder` is the only place in this project that writes a wrap mode** (split out of
  `Assets/Code/Core/Utils/AGENTS.md`), which is why the editor's `SetTextureWrap` reimports rather than
  poking `Texture2D.wrapModeU` on the registry's live texture: a second writer could disagree with the
  first, and a reload would silently revert it. It writes the two axes SEPARATELY
  (`wrapModeU`/`wrapModeV`, authored per axis since a strip that tiles along one axis is ordinary
  content) - never `wrapMode`, which sets all three at once and would flatten the pair into whatever U
  said.
  **`Alpha = Opaque` is an unchecked CLAIM**, unlike `ShaderType.Auto`, whose contract is that it
  never changes how a level looks: a wrong one flattens an authored fade. The editor's per-row
  readout is what makes that visible rather than mysterious.
  **`Sampling` and `Compression` are the two halves `Kind` used to carry on its own behalf**, and
  splitting them out is what made a real case sayable: a photograph an author refuses to have
  compressed is not a `Gradient`, and a crisp hand-drawn sprite is not pixel art and must not lose
  its mip-maps for wanting hard edges. A kind still SEEDS both, so nothing authored before them
  changed.
- **The player's half is five settings** - `UserSettings.Graphics.Textures`
  (`TexturesGraphicsSettings`: `Compression`, `SizeLimit`, `Mipmaps`, `Filtering`,
  `CompressionQuality`), every one of them defaulting to `Auto` and resolving per platform: a phone
  compresses and caps at 2048, a desktop keeps the full image and caps at 4096, mip-maps are on
  everywhere, and sampling blends between mip levels. Read when a level's resources LOAD, so nothing
  pushes them the way `AntiAliasingApplier` pushes its own; the editor's Reimport button is what
  applies a change to an already-open level.
  **The last two used to be derived from the author's `Kind`, and only one of them belonged here**:
  the encoder's effort produces the same size in the same format either way, so all it costs is the
  player's own loading time. `Filtering` is SHARED, because its four members conflate two questions -
  sharp against soft is a look and costs the same on every GPU, so `Sampling` overrules `Point`,
  while bilinear against trilinear is a real device cost and stays the player's. `Auto` reproduces
  the old derivation exactly - except `Filtering`, which now resolves to Trilinear wherever mip-maps
  are on, a deliberate change from the Bilinear every level sampled with before.
- **The two meet in exactly one place**, `Core`'s `TextureLoadPlanner`, and its resolution order is
  itself the rule: player first, author second, header veto third, cross-field consistency last.
  **What the author may do to the player's answer differs per axis, and the three cases ARE the
  design**: a MEMORY axis (`Compression`) may only be REFUSED, never demanded, and the size cap may
  not be touched at all - that one is what bounds the worst case a level can inflict on a device; a
  LOOK axis (`Sampling`) wins outright, because point and bilinear cost the same silicon so there is
  no budget to protect; a COMPOSITION axis (the wrap pair) has no player half at all. Mirrored across
  the split, the encoder's EFFORT is the player's alone. The one veto a kind still owns by itself is
  **mip-maps** - a lower mip level is a blurred copy, which is exactly what `PixelArt` exists to
  forbid - and `Auto` on the two split axes is where its old vetoes live on as a seed.
  **An author refusing compression everywhere is a known cost**: it quadruples a phone's texture
  memory and only the cap still holds. That was already reachable by calling everything `Gradient`
  and is now reachable honestly, which is the trade a look-and-content vocabulary buys.
- **SAMPLING AND RESAMPLING ARE TWO QUESTIONS**, and conflating them is the defect that split
  fixed. `TextureLoadPlan.Filter` is how the finished texture is drawn (the player's `Filtering`,
  overruled by the author's `Sampling`); `Resample` is how it is filtered while being RESIZED, and
  that one answers to `Kind == PixelArt` and to nothing else. They were one member only while the
  sole producer of `Point` was `PixelArt` - the moment a player could choose Point globally,
  `TextureDecoder.Repack` would have taken the direct-blit path on a photograph, keeping one pixel in
  sixteen going 4096 → 1024, which is aliasing the mip chain then cannot repair. **`Sampling.Sharp`
  is deliberately NOT wired to `Resample` either**, for the same reason: refusing to be averaged is a
  property of pixel art, while asking for hard pixels on screen is a look.
- **The plan reaches a loader through `ResourceContext`**, which carries the player's settings as a
  LIVE reference into `UserSettings` (so a change is picked up by the next load with nothing to push)
  plus the one resource's `TextureAuthoring` - the author's six answers as one value - spliced in
  per resource by `RegistryManager`. Addressables ignore it: a shipped asset's format was decided by
  its importer.
- **`Core`'s `TextureDecoder` executes it**, and three measured facts shape what it does
  (`Core.Tests`' `TextureDecodeContractTests` pins all three): `LoadImage` picks the format from the
  CONTAINER, so every PNG decodes WITH an alpha channel whether or not it uses one; `Compress` picks
  BC1 or BC3 from whether the source had alpha; and `Compress` on a side that is not a multiple of
  four does **nothing at all** except log an error. So an opaque PNG is repacked into an alpha-less
  format - which is the one change here that is not a quality trade at all, since an alpha channel
  is exactly what forces a shape onto the transparent path - and a size is rounded before
  compressing.
- **What an image actually BECAME is derived and never stored** (`Core`'s `TextureLoadReport`,
  shown per row behind the editor's resource foldout). Every failure mode here is silent on screen -
  a level that quietly loaded at half its authored resolution, one whose compression was
  unavailable, one whose transparency was thrown away on a wrong `Opaque` claim - and all three look
  exactly like a level that loaded normally. Both halves of the answer are already in hand wherever
  it is asked (the file is on disk, the texture is in `TextureRegistry`), so it reads them and
  formats; a report recorded at decode time and threaded back would be one more thing that can
  disagree with what it describes. It takes no `Texture2D` and no `Profiler`, which is what makes it
  testable.
- **`ImageHeaderReader` answers "can this file be transparent" from 33 bytes**, without decoding.
  Content is deliberately never scanned: reading every pixel of every user image at load is the cost
  `Core`'s AGENTS.md already rejected, while the header is free and correct for the case that
  matters. Two questions are asked of those bytes, and both decide HOW the image loads: its size, because the cap has to apply while decoding (an 8192 image decoded first and scaled second still costs its full 256 MB in between, the moment a phone dies), and whether it can be transparent, because `ImageConversion.LoadImage` picks the format from the container (every PNG becomes ARGB32) and an alpha channel is what puts a shape on the transparent path (`ShapeInstancesGroup.IsFormatOpaque` reads the format alone). Anything unrecognised reads as an invalid header, which every caller treats as "no information". `ReadFormat` answers from the signature alone, weaker than `Read` on purpose: a JPEG whose frame header never arrives is still a JPEG as far as its NAME goes.
- **Nothing keeps a CPU copy any more.** Every path ends at `Apply(false, true)`, which halves what
  an image costs on its own, and no consumer needed one: the generators' pixel input goes through a
  blit and a readback instead.
