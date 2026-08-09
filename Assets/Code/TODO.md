- [ ] add full runtime SVG support
- [ ] fix issues for UniversalVFX
  - [ ] seeded random for component, in reverse it reseed every frame
  - [ ] check on performance how fast I can change parameters (still demo)
  - [ ] check on transform compatibility, I think in backward it brokes

- rendering is in an acceptable state; the pass below is done and everything left here is future work.
Applied: `clip()` on near-zero alpha in `Unlit2D.shader` (`_AlphaCutoff`, set below 0 to disable it for
A/B measuring on device), mipmaps on `Atlas2048` (the 16x16 grid is power-of-two aligned, so mips 0-7
cannot bleed between cells and no padding was needed), per-device render scale authored on
`LevelPlayerSettings` and pushed once by `SettingsApplier` while `UniversalRP.asset` stays at 1,
an explicit `"Queue" = "Transparent"` tag on `Unlit2D.shader`, and a per-text `SortingGroup` in
`TextsProvider`. The old open question here is answered: materials do override the shader's opaque
defaults to `_SrcBlend 5`/`_DstBlend 10`/`_ZWrite 0` at queue 3000, so everything really is blended.
  - [ ] profile on real device (Xcode GPU frame capture / Android GPU Inspector / RenderDoc) - still
not done, and still the prerequisite for every item below. Everything applied so far was free or
provably safe; anything further trades quality or complexity and needs numbers first.
  - [ ] `TextureRegistry.Register` clones one `Material` per built-in preset (80 of them) although
every preset shares `TexturePresetsAtlas` and the UV rect is already per-instance through
`_BaseMap_ST`/`URPMaterialPropertyBaseMapUV` - the material's own `mainTextureScale`/`mainTextureOffset`
are redundant. Collapsing them into one material turns 80 batches into 1.
  - [ ] `Unlit_Source.shader` declares the same `Shader "Custom/Unlit2D"` name as `Unlit2D.shader`.
Materials bind by GUID so nothing is broken today, but `Shader.Find("Custom/Unlit2D")` returns an
arbitrary one of the two. Rename it or move it out of `Assets/`.

- [ ] fillrate: shapes are textured quads, so a quad's transparent padding still costs rasterization
and a texture fetch even with the discard in place. Measured over the 80 presets in
`Assets/Settings/PresetsShapeColliders/`, a shape covers on average only 29.4% of its own quad - 64%
for the solid polygons, 24.8% for the `_F` sectors, 22.8% for the `_T` outlines, and 2.7% for
`Triangle_T32`. Only per-shape geometry removes the rest; `clip()` can never do more than skip the blend.
  - the geometry already exists: those 80 `CompositeColliderShape` assets are pre-triangulated in
normalized [-0.5, 0.5] space and map 1:1 by index onto `TextureResourceId` (`1_Square` <-> `Square = 1`
... `80_CroppedArrow`), used today for collision only (`LevelStateBuilder.AddColliders`). 12.8 triangles
per shape on average, 64 worst case (`Circle_T*`), against 2 for a quad.
  - deliberately not taken: user-imported PNGs need the quad path regardless, so both paths would have
to be maintained forever. Revisit only if profiling shows the fragment stage dominating.
  - if revisited, gradients stay pixel-identical by feeding the fragment `positionOS.xy + 0.5` instead
of the vertex UV - shapes live in [-0.5, 0.5], which is exactly the bounding-box coordinate a quad
supplies today, so no authored level changes appearance.

- [ ] nothing ever writes depth, so z is only a sort key and never per-pixel arbitration - `Unlit2D`
materials are `_ZWrite 0` at queue 3000, `UniText_SDF.shader` is `ZWrite Off`, VFX transparent outputs
likewise. This is what blocks correct per-pixel ordering between level content, UniText and VFX Graph.
  - would need a depth-only pass on `Unlit2D` (`ColorMask 0`, `ZWrite On`, `clip(a - ~0.99)` so only
genuinely opaque texels write depth) driven by a `ScriptableRendererFeature`; `Renderer2D.asset` has
`m_UseDepthStencilBuffer: 1`, so the buffer is already there. The visible pass would not change at all -
the alpha test only feeds depth, blending and antialiased edges stay exactly as they are - and early-Z
on the main pass may well pay for the extra geometry pass.
  - blocked upstream on UniText: `UniText_SDF.shader` uses `ZTest [unity_GUIZTestMode]`, a global the
Canvas system owns, so world text cannot be given an explicit depth test without forking the shader.
Exposing `ZTest`/`ZWrite` as ordinary material properties has been requested.

- [ ] world text ordering, worked around rather than solved. `UniTextWorld` is drawn by a shared
mesh-combining batcher that groups components by (sortingLayerID, sortingOrder, sortingGroupID,
unityLayer, sceneHandle, castShadows) and bakes each group into one `MeshRenderer`. Position is not in
that key, so every text sharing a key collapses onto a single sort position. `TextsProvider.CreateTexts`
now gives each pooled text its own `SortingGroup`, which makes it its own renderer at sortingOrder 0 so
plain distance sorting resolves it against the level's quads.
  - the workaround parents the batcher's shard under the text's own moving transform, which is a side
effect of how that batcher resolves ownership rather than intended behaviour. Watch the profiler on
animated text; a per-frame shard rebuild would be this.
  - `SortingOrder` is not a usable alternative, and this is a hard engine limit worth remembering:
it outranks distance in Unity's transparent sort key, while `BatchFilterSettings` carries no sorting
layer/order fields at all (see `EntitiesGraphicsSystem.MakeFilterSettings`), so anything drawn through
`BatchRendererGroup` sits permanently at order 0. Any non-zero order therefore puts the whole frame's
text on one side of all level content. Distance is the only ordering currency the two families share.
  - proper fix is upstream: an opt-in per-component "do not batch" mode putting the component id into
the batch key. Requested. The longer-term answer is `BatchRendererGroup`-native world text, which is
also what the UniText migration note in the root CLAUDE.md is waiting on.

- custom SRP: still not worth it - post-processing templates, VFX Graph and UniText integration would
all need reimplementing, and fragment cost is independent of the render path. Only reconsider if
profiling shows a pipeline-level bottleneck URP itself cannot address.

- Integrate useful packages
  - https://github.com/Cysharp/MemoryPack
  - https://github.com/Cysharp/ZLinq
  - https://github.com/Cysharp/ZString
  - https://github.com/Cysharp/MagicOnion
