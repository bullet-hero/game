Global rewriting
- [ ] add full integration for Level into LevelState via LevelStateBuilder
- [ ] rewrite jobs as a absolute prepass: it calculates ALL states into LevelFrameData without rendering
  - [ ] redefine parent system for Instances, TextureInstances, EffectInstances and etc...
  - [ ] move parent as a separate jobs prepass
  - [ ] understand how implement transform with rect support
    - [ ] may define size and scale as a separate values
    - [ ] watch how it works in Unity Canvas 
  - [ ] write tests for this
- [ ] add collision detection jobs prepass
- [ ] rendering separate states using several renderers ()
  - [ ] TexturesRenderer
  - [ ] EffectsRenderer
  - [ ] TextsRenderer


Tests
- [x] add color updating (through material)
- [x] analyze GC allocations, where it happens
- [x] add culling for camera (automatically works)
- [x] remove all LODS
- [x] try add 2D shadows (won't use it)
- [x] test on Android via Development build, measure performance (limit is 5k)
- [x] create custom SRP for game (not necessary, URP is perfect and too hard too replace)

- [x] add parenting for demo (and update demo generation)
- [x] make ParticleSystem for game based on VFXGraph
    - https://github.com/Unity-Technologies/VisualEffectGraph-Samples
    - [x] make them 2D
      - Ok with it, works everywhere
    - [x] make them player-predictable
      - Really great work only with Simulate() function, see VisualEffectControlTrackMixerBehaviour
    - [x] make them layer-independend (like text, different components, pool)
      - Best solution: pool GO with VisualEffect on each, it solves all problems
    - [x] make collision detection for particles works
      - YES, after 3 days, I finally understand how to do it with 
async request to 1 element GraphicsBuffer and custom HLSL code for counting events inside GPU 
    - [x] make universal effect for everything (like ParticleSystem)
- [x] add per object effects (glowing, border shifting, RGB shifting)
  - In PA I don't found it, just complex PostProcessing effects
- [x] add text objects (with fonts and etc)
  - wait UniTextWorld from here https://github.com/LightSideMeowshop/UniText/issues/24
    - and wait ECS support too, it's a unique opportunity for him
    - apparently can't use it, v2.0.0 is free only for free projects
  - [x] don't forget about pooling text objects
- [x] inspect optimization (on mobile)
  - to target 60 fps: 50 quads, 10 effects and all easy post processing effects
  - to target 30 fps: 1500 quads, 150 effects and all easy post processing effects
  - hard post-effects is not recommended for phones, they are to heavy
  - quads is more heavy than effects (but I still will not transfer game to clear shaders)

- [ ] add full runtime SVG support
- [ ] fix issues for UniversalVFX
  - [ ] seeded random for component, in reverse it reseed every frame
  - [ ] check on performance how fast I can change parameters (still demo)
  - [ ] check on transform compatibility, I think in backward it brokes
