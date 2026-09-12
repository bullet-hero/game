using System;
using BH.Core.Models;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Models.PostProcessing;
using BH.SDK;
using BH.Shared;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer
{
    /// <summary>
    /// Storage for player instance state
    /// </summary>
    public struct LevelFrameState : IDisposable
    {
        [ReadOnly] public IdsFrameGroup FrameIds;
        public InstancesFrameGroup FrameInstances;
        public ShapeInstancesFrameGroup FrameShapeInstances;
        public EffectInstancesFrameGroup FrameEffectInstances;
        public TextInstancesFrameGroup FrameTextInstances;
        public AudioFrameGroup FrameAudio;

        [ReadOnly] public NativeReference<PlayerFrameData> FramePlayerData;
        [ReadOnly] public NativeReference<ThemeMatrix> FrameTheme;
        [ReadOnly] public NativeReference<float4> FrameBackground;
        [ReadOnly] public NativeReference<PostProcessingFrameState> FramePostProcessing;

        /// <summary> Current size of every group above. Only ever changed through EnsureCapacity. </summary>
        public FrameCapacities Capacities;

        // Play-mode exit destroys every LifetimeScope's GameObject in an order Unity does not
        // define, so a child scope's service can legitimately run after a root-scope singleton it
        // depends on is already gone: EditorService.Dispose -> PlayerService.DisposeLevel ->
        // LevelPlayer.ResetCapacity lands here after RootScope already disposed LevelPlayer. Resize
        // then double-disposed every group. It only ever threw once a level had actually grown the
        // buffers, because otherwise Resize early-returns on "nothing changed" and never gets as far
        // as disposing anything.
        //
        // Mirrors LevelState.Initialized (BH.Core), which exists for the same teardown-order reason
        // and which BaseInframeService already checks before touching level state.

        /// <summary> False before construction and after Dispose - every mutating call is a no-op then. </summary>
        public bool Initialized { get; private set; }

        public LevelFrameState(FrameCapacities capacities)
        {
            Capacities = capacities;
            Initialized = true;

            FrameIds = new IdsFrameGroup(capacities);
            FrameInstances = new InstancesFrameGroup(capacities.Instances);
            FrameShapeInstances = new ShapeInstancesFrameGroup(capacities.ShapesTotal);
            FrameEffectInstances = new EffectInstancesFrameGroup(capacities.Effects);
            FrameTextInstances = new TextInstancesFrameGroup(capacities.Texts);
            FrameAudio = new AudioFrameGroup(capacities.Tracks);

            FramePlayerData = new NativeReference<PlayerFrameData>(PlayerFrameData.Default, Allocator.Persistent);
            FrameTheme = new NativeReference<ThemeMatrix>(ThemeMatrix.Default, Allocator.Persistent);
            FrameBackground = new NativeReference<float4>(color.black, Allocator.Persistent);
            FramePostProcessing = new NativeReference<PostProcessingFrameState>(PostProcessingFrameState.Default, Allocator.Persistent);
        }

        /// <summary>
        /// Grows any group that is smaller than <paramref name="target"/> asks for, leaving the rest
        /// untouched. Capacity is never lowered here - shrinking back happens on level unload only,
        /// through Resize. Every reallocated group loses its contents (including FrameIds.Counts), so
        /// the caller must rebuild the frame afterwards.
        /// </summary>
        /// <returns> Which groups were actually reallocated - see FrameCapacityChange. </returns>
        public FrameCapacityChange EnsureCapacity(FrameCapacities target)
        {
            if (!Initialized) return default;

            var next = FrameCapacities.Max(Capacities, target);
            if (next == Capacities) return default;
            return Resize(next);
        }

        /// <summary>
        /// Reallocates every group whose capacity differs from <paramref name="target"/>, in either
        /// direction. Prefer EnsureCapacity - this one is for the level-unload path, where dropping
        /// back to the recommended size is the whole point.
        /// </summary>
        public FrameCapacityChange Resize(FrameCapacities target)
        {
            if (!Initialized) return default;

            target = FrameCapacities.Max(target, FrameCapacities.Min);

            var instances = target.Instances != Capacities.Instances;
            var shapesOpaque = target.ShapesOpaque != Capacities.ShapesOpaque;
            var shapesTransparent = target.ShapesTransparent != Capacities.ShapesTransparent;
            var effects = target.Effects != Capacities.Effects;
            var texts = target.Texts != Capacities.Texts;
            var tracks = target.Tracks != Capacities.Tracks;

            var change = new FrameCapacityChange(instances, shapesOpaque, shapesTransparent,
                effects, texts, tracks);
            if (!change.Any) return change;

            // FrameIds spans every index space at once (its Index2X/XIndex2Index maps are sized by
            // both the instance capacity and each dense one), so it follows any change at all.
            FrameIds.Dispose();
            FrameIds = new IdsFrameGroup(target);

            if (instances)
            {
                FrameInstances.Dispose();
                FrameInstances = new InstancesFrameGroup(target.Instances);
            }
            // Either half moving reallocates the shared buffer AND shifts where the transparent
            // range starts, so this follows change.Shapes rather than one of the two flags.
            if (change.Shapes)
            {
                FrameShapeInstances.Dispose();
                FrameShapeInstances = new ShapeInstancesFrameGroup(target.ShapesTotal);
            }
            if (effects)
            {
                FrameEffectInstances.Dispose();
                FrameEffectInstances = new EffectInstancesFrameGroup(target.Effects);
            }
            if (texts)
            {
                FrameTextInstances.Dispose();
                FrameTextInstances = new TextInstancesFrameGroup(target.Texts);
            }
            if (tracks)
            {
                FrameAudio.Dispose();
                FrameAudio = new AudioFrameGroup(target.Tracks);
            }

            Capacities = target;
            return change;
        }

        public void Dispose()
        {
            if (!Initialized) return;
            Initialized = false;

            FrameIds.Dispose();
            FrameInstances.Dispose();
            FrameShapeInstances.Dispose();
            FrameEffectInstances.Dispose();
            FrameTextInstances.Dispose();
            FrameAudio.Dispose();

            FramePlayerData.Dispose();
            FrameTheme.Dispose();
            FrameBackground.Dispose();
            FramePostProcessing.Dispose();
        }
    }
}
