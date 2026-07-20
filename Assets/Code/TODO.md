- [ ] add full runtime SVG support
- [ ] fix issues for UniversalVFX
  - [ ] seeded random for component, in reverse it reseed every frame
  - [ ] check on performance how fast I can change parameters (still demo)
  - [ ] check on transform compatibility, I think in backward it brokes

- [ ] inspect shaders (again), potencial performance issue on phones -
GPU-bound at ~1000 quads via Unlit2D.shader even with batch group + existing optimizations applied
  - [ ] profile on real device (Xcode GPU frame capture / Android GPU Inspector / RenderDoc)
to confirm whether the bottleneck is overdraw/fillrate, ALU, or bandwidth - do this before any of the below
  - likely culprit: overdraw from alpha-blended overlapping quads, not draw call count -
custom SRP/custom renderer would NOT fix this, since fragment shading cost is independent of the render path
  - Unlit2D.shader's `_SrcBlend`/`_DstBlend`/`_ZWrite` are plain material properties, not DOTS-instanced -
render state (Blend/ZWrite) is fixed per material/batch, so alpha==1 on an instance does not make the GPU treat
it as opaque; no early-Z / TBDR hidden-surface removal benefit without splitting into a separate opaque-mode batch
  - current shader defaults (`_SrcBlend=1`/`_DstBlend=0`/`_ZWrite=1`) look like straight opaque blend already -
no `CustomEditor`/ShaderGUI found wiring `_Surface` to these; check whether the transparent blend values
(5/10 per the comment) are ever actually applied anywhere
  - if profiling confirms overdraw-bound and TBDR hidden-surface removal would help on target mobile chips:
consider bucketing instances into opaque vs transparent batches (alpha==1 vs alpha<1) in the job pipeline as an
extra sort key alongside the existing material/texture batching key - note this adds complexity since alpha can
change over time via keyframes (instance may need to move between batches at runtime)
  - custom SRP: not worth it on its own - post-processing templates, VFX Graph and UniText integration
would all need reimplementing; only reconsider if profiling shows a pipeline-level bottleneck that URP itself can't address

- Integrate useful packages
  - https://github.com/Cysharp/MemoryPack
  - https://github.com/Cysharp/ZLinq
  - https://github.com/Cysharp/ZString
  - https://github.com/Cysharp/MagicOnion
