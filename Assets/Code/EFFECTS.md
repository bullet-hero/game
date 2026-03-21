I need customizable effects in my game, I have 2 options
- Particle System - simple and universal to customize, but too laggy
- VFX Graph - perfect solution, but can't edit through game editor

I need to transfer all primary parameters from ParticleSystem to single file UniversalVFX

Rules for new UniversalVFX
- Particle are fully independent from Particle source instance
  - This means any Pos/Rot/Sca/Clr/Parent is no affect to any particle
- Particles existance are fully controlled by level timeline and instance lifetime
    - They must be simulated in any frame throught `visualEffect.Simulate()`
- No physics or collision detection, at all. This is only graphics tools
- No lightings, only Unlit materials
- No custom meshes, only Quads
- Can use materials for quads, as for entities. But only Unlit with loaded textures
- Layers and OrderInLayers is not applied to particles, use only Z coord

## Particle System analysis

By default any spawned particle, without modifiers
- Spawns at center of particle source transform
- Has velocity (0, 0, 1) (forward in Unity world) (in 2D - will be (1, 0) )

Core
- Duration (float) - no (it controlled by instance lifetime)
- Looping (bool) - yes (Single Burst or Constant Spawn Rate)
- Prewarm (bool) - no (this system will never need a looping)
- Start Delay (float) - no (essential, controlled by instance lifetime)
- Start Lifetime (float) - yes
  - Option 2: random between 2 floats
- Start Speed (float) - no, replaced to Start Velocity (Vec2, unique selector)
    - Option 2: random between 2 Vec2 (each value)
- 3D Start Size (bool) - no (always true and for 2D)
- Start Size (Vec3) - yes (but Vec2)
    - Option 2: random between 2 Vec2 (each value)
- 3D Start Rotation (bool) - no (rotate only in z axis)
- Start Rotation (float) - yes
    - Option 2: random between 2 floats
- Flip Rotation (float percent) - maybe (occasionaly flip may be hard to implement)
- Start Color (Color) - yes
    - Option 2: random between 2 colors
- Gravity Source (enum) - no (always 2D Physics)
- Gravity Modifier (float) - yes (use global default gravity, default is (0f, -9.81f))
    - Option 2: random between 2 floats --- HERE ---
- Simulation Space (enum) - yes partially (Local, World, no Custom)
- Custom Simulation Space (Instance) - no (replaced by default feature of Local and Parenting)
- Simulation Speed (float) - yes (implement through speed up inner time value)
- Delta Time (enum) - no (because it manually controlled via script and Simulate)
- Scaling Mode (enum) - no (always Shape, particles doesn't apply any transforms)
- Play On Awake (bool) - no (not applied to level timeline)
- Emitter Velocity Mode (enum) - no (particles fully independent)
- Custom Velocity (Vec3) - no (particles fully independent)
- Max Particles (int) - yes (because it always exists, why not to take it)
- Auto Random Seed (bool) - yes (more control to users) (for random use usual Random)
- Random Seed (int) - yes, but as uint (more control to users)
- Stop Action (enum) - no (at this moment, events doesn't exists in game)
- Culling Mode (enum) - maybe (as a bool, culling system for VFX Graph is different)
- Ring Buffer Mode (enum) - no (not applied to VFX Graph)

Emission - yes (how often this will spawn) (always true)
- Rate over time (float) - yes, but add linked parameter "Rate over second"
    - Option 2: random between 2 floats
- Rate over Distance (float) - no (unnecessary features)
- Bursts (struct) - no (this will be replaced my many particle instances)

Shape - yes (how will be distibute of particles spawn) (add UI for this editor)
- Active (bool) - maybe (must be configurable, but for VFX is may be different)
- Shape (enum) - yes, but partially, only what realizable in VFX Graph
  - Circle (parameter) - yes
    - Radius (float) - yes
    - Radius Thickness (float percent) - yes (0 - spawn anywhere, 1 - spawn only on edge)
    - Arc (float) - yes (fillment in spawn as min/max angles)
      - Mode (enum) - yes, but not all (Random, Loop, Ping-Pong, not Burst Spread)
      - Spread (float) - yes (clamp for movable spawn point on arc)
      - Speed (float) yes (speed of movement spawn point on arc)
  - Box (parameter) - yes (Edge in it already)
    - Emit from (enum) - no (always Volume)
    - Texture (Texture) - no (no any Texture masks)
- Shape Position (Vec3) - no, implemented in self transform
- Shape Rotation (Quat) - no, implemented in self transform
- Shape Scale (Vec3) - no, implemented in self transform
- Aligh To Direction (bool) - no (not applied)
- Randomize Direction (float) - no (not applied)
- Spherize Direction (float) - no (not applied)
- Randomize Position (float) - no (not applied)

Velocity over Lifetime - yes (modify velocity for wach particle during lifetime)
- Active (bool) - yes (default false)
- Linear (Vec3) - yes, but Vec2 (only xz=>xy, just applied to Start Velocity)
    - Option 2: random between 2 Vec3 (each value)
- Space (enum) - maybe (world by default, but I will watch for realization)
- Orbital (Vec3) - yes (all xyz)
    - Option 2: random between 2 Vec3 (each value)
- Center Rotation Offset (Vec3) - yes (all xyz)
    - Option 2: random between 2 Vec3 (each value)
- Radial (float) - yes
    - Option 2: random between 2 floats
- Speed (float) - yes
    - Option 2: random between 2 floats
- (need to explode source code of ParticleSystem for realization, idk how to implement it)

Limit Velocity over Lifetime - maybe (useless and maybe unnecessary)

Inherit Velocity - no (particles is still independent)

Lifetime by Emitter Speed - no (idk how to use it)

Force over Lifetime - yes (velocity for velocity)
- Active (bool) - yes (default false)
- Force (Vec3) - yes (only xz=>xy)
    - Option 2: random between 2 Vec2 (each value)
- Space (enum) - no (always World)

Color over Lifetime - yes
- Active (bool) - yes
- Color (Color Gradient) - yes
    - Option 2: random between 2 Color Gradients (each value)

Color by Speed - maybe (take peek speed and lowest speed and calculate color)
(hard to implement) (blend colors, simply multiply values)
- Active (bool) - yes
- Color (Color Gradient) - yes
    - Option 2: random between 2 Color Gradients (each value)

Size over Lifetime - yes
- Active (bool) - yes
- Separate Axis - yes
- Size (float curves) - yes (separate editor)
    - Option 2: random between 2 float curves (each value)

Size over Speed - maybe (take peek speed and lowest speed and calculate color)
(hard to implement) (blend scales, simply multiply values)
- Active (bool) - yes
- Separate Axis - yes
- Size (float curves) - yes (separate editor)
    - Option 2: random between 2 float curves (each value)
- Speed Rotate - maybe

Rotation over Lifetime - yes
- Active (bool) - yes
- Angular Velocity (float) - yes (in degrees)
    - Option 2: random between 2 floats

Rotation by Speed - maybe (take peek speed and lowest speed and calculate color)
(hard to implement) (blend angular velocity, simply multiply values)
- Active (bool) - yes
- Separate Velocity (bool) - no (always false)
- Angular Velocity (float) - yes
    - Option 2: random between 2 floats
- Speed Range (Vec2) - no

External Forces - no (not for my game or not for this time)

Noise - no (not necessary because of random and shapes)

Collision - no (no colliders)

Triggers - no (no colliders)

Sub Emitters - no (too complicated, don't need)

Texture Sheet Animation - no (direct sprites and textures not needed, only materials)

Lights - no (no lighting, only unlit)

Trails - maybe (VFX Graph is different, can be too complicated to implement)

Custom Data - no

Renderer - yes (always active)
- Render Mode (enum) - no (always Billboard)
- Normal Direction (float percent) - no (always 1)
- Material - yes (core for changing texture ingame, unite game material manager)
- Sort Mode (enum) - no (always None, almost useless settings)
- Sorting Fudge (float) - no (always 0, not needed)
- Min/Max Particle Size (float) - no (not necessary for VFX Graph, why this setting exists?)
- Render Alignment (enum) - no (always View)
- Flip (Vec3) - no (always 1, 1, 1, why needed limitations for flipping?)
- Allow Roll (bool) - no (always true, it's not a VR)
- Pivot (Vec3) - yes, but Vec2 (Vec2.zero is center of quad, no limits)
- Visualize Pivot (bool) - no (always true, this need to render in editor)
- Masking (enum) - no (always "No Masking")
- Apply Active Color Space (bool) - no (always true)
- Custom Vertex Streams (bool) - no (always false, not applied to VFX Graph)
- Cast Shadows (enum) - no (always Off, no lighting)
- Shadow Bias (int) - no (no shadows, no lighting)
- Motion Vectors (enum) - maybe (has different options in VFX Graph)
- Sorting Layer ID (layer) - no (layering is z position)
- Order In Layer (layer) - no (layering is z position)
- Light Probes (enum) - no (always Off, no lighting)
- Rendering Layer Mask (layer) -  no (layering is z position)

Additional
- Speed is calculated only from final velocities, for each particle in frame,
they sorted and find lowest and highest velocity

## VFX Graph analysis

TODO