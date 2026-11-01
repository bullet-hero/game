using System.Collections.Generic;
using System.Linq;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Data;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Shared.Collections;
using BH.Shared.Logging;
using BH.Shared.Primitives;
using BH.SDK.Transforms;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Core
{
    public class LevelStateBuilder
    {
        private readonly GameResources _gameResources;
        private readonly ResourceSettings _resourceSettings;
        private readonly RegistryManager _registryManager;

        // Held only to construct a LevelState with: TextsGroup resolves an authored IString against
        // the active language on every write, so it keeps this service as a field of its own.
        private readonly LocalizationService _localization;

        public LevelStateBuilder(GameResources gameResources, ResourceSettings resourceSettings,
            RegistryManager registryManager, LocalizationService localization)
        {
            _gameResources = gameResources;
            _resourceSettings = resourceSettings;
            _registryManager = registryManager;
            _localization = localization;
        }

        public void Create(ref LevelState levelState)
        {
            levelState = new LevelState(_resourceSettings, _gameResources, _registryManager.Textures,
                _registryManager.ShapeMeshes, _localization);
            levelState.Themes.AddGameDefined(_gameResources.ThemeMatrixPresets);
            levelState.EffectInstances.AddGameDefined(_gameResources.EffectDataPresets, levelState.Curves);
        }

        // seedOverride is whoever launched this run (menu or editor launch field); NullSeed means nobody did,
        // and the level's own Seed or a generated one applies. Every other caller is an edit-time rebuild:
        // hence the default.
        public void AddLevel(Level srcLevel, ref LevelState levelState, int seedOverride = LevelRules.NullSeed)
        {
            var job = BeginAddLevel(srcLevel, ref levelState, seedOverride);
            while (StepAddLevel(job, ref levelState, NoBudget))
            {
            }
        }

        // The stepped form is the ONLY form: AddLevel is one call of it with the budget off (pinned by
        // LevelBuildJobTests). `ref LevelState` cannot cross an `await`, so the driver calls back once per
        // frame. Docs/Architecture/LEVEL_PLAYBACK.md

        /// <summary> A build in progress. Held by the driver between frames. </summary>
        public sealed class LevelBuildJob
        {
            internal readonly Level Level;
            internal readonly int Framerate;
            internal readonly Dictionary<ObjectId, FrameSpan> ResolveCache;
            internal readonly IEnumerator<RectObject> Objects;
            internal readonly int Total;

            internal int Built;
            internal bool Finished;

            internal LevelBuildJob(Level level, int framerate)
            {
                Level = level;
                Framerate = framerate;
                Total = level.Game.Objects.Count;

                // One cache for the whole sweep: resolving a span walks up the parent chain, and
                // every parent is reached before its own children this way, so the walk stays one
                // pass overall however the dictionary happens to be ordered.
                ResolveCache = new Dictionary<ObjectId, FrameSpan>(Total);
                Objects = level.Game.Objects.Values.GetEnumerator();
            }

            /// <summary> How much of the object sweep is done, in [0, 1]. </summary>
            public float Progress => Total <= 0 ? 1f : (float)Built / Total;
        }

        /// <summary> Budget meaning "run the whole sweep in one step". </summary>
        public const double NoBudget = double.MaxValue;

        // The prologue is not batched: every piece of it is one collection of level-global events or
        // resources, none is the size an object sweep is, and splitting them would put a resume
        // point in the middle of writes that describe one thing.

        /// <summary> Adds everything but the objects, and returns the job that adds those. </summary>
        public LevelBuildJob BeginAddLevel(Level srcLevel, ref LevelState levelState,
            int seedOverride = LevelRules.NullSeed)
        {
            var framerate = srcLevel.Settings.Fps;
            var textureRegistry = _registryManager.Textures;

            // FIRST, because everything below writes into the collections it sizes. The estimate is
            // one pass over the model against a sweep that touches every object a dozen times, so
            // it is noise against the build it is saving the doublings of.
            levelState.EnsureCapacity(
                LevelCapacityEstimate.Measure(srcLevel, _resourceSettings.InstanceKeysCapacity));

            levelState.Settings.Set(srcLevel.Settings, seedOverride);
            levelState.Camera.Add(srcLevel.Game.CameraEvents, srcLevel.Game.Events, framerate);
            levelState.Player.Add(srcLevel.Game.PlayerEvents, srcLevel.Game.Events.Checkpoints, framerate);
            levelState.PostProcessing.Add(srcLevel.Game.PostProcessingEvents, framerate);
            levelState.ColorCurves.Add(srcLevel.Game.PostProcessingEvents.ColorCurves);

            levelState.Themes.AddUserDefined(srcLevel.Resources.Themes, srcLevel.Game.Events.Themes, framerate);
            levelState.ShapeInstances.AddUserDefined(srcLevel.Resources, textureRegistry, _registryManager.ShapeMeshes);
            levelState.EffectInstances.AddUserDefined(srcLevel.Resources, textureRegistry, levelState.Curves,
                framerate);

            return new LevelBuildJob(srcLevel, framerate);
        }

        // The budget is checked AFTER an object rather than before one, so every step makes progress
        // however small the budget is - a step that could add nothing would spin the driver forever
        // on a frame that is already over budget when it starts.

        /// <summary> Adds objects until the budget runs out. False once the level is fully built -
        /// the interval-tree rebuild, the audio and the composite shapes all happen on that last
        /// call, in the order they always did. </summary>
        public bool StepAddLevel(LevelBuildJob job, ref LevelState levelState, double budgetMs)
        {
            if (job == null || job.Finished) return false;

            var clock = System.Diagnostics.Stopwatch.StartNew();

            while (job.Objects.MoveNext())
            {
                AddObject(job.Objects.Current, job.Level.Game, ref levelState, job.Framerate,
                    job.ResolveCache);
                job.Built++;

                if (clock.Elapsed.TotalMilliseconds >= budgetMs) return true;
            }

            job.Finished = true;

            // Placed PrefabObject instances are already materialized, permanent objects in
            // srcLevel.Game.Objects. Rebuilt ONCE, after the sweep: every AddDefault appended unsorted, so
            // this is the single sort.
            levelState.Ids.RebuildObjects();

            AddAudio(job.Level, ref levelState, job.Framerate);
            AddCompositeShapes(job.Level, ref levelState.CompositeShapes);

            return false;
        }

        public void RemoveLevel(Level srcLevel, ref LevelState levelState)
        {
            if (srcLevel == null) return;
            if (!levelState.Initialized) return;

            RemoveCompositeShapes(ref levelState.CompositeShapes);
            RemoveAudio(ref levelState.Audio, ref levelState.Ids);
            RemoveObjects(ref levelState);

            levelState.EffectInstances.RemoveUserDefined(srcLevel.Resources, levelState.Curves);
            levelState.ShapeInstances.RemoveUserDefined(srcLevel.Resources);
            levelState.Themes.RemoveUserDefined(srcLevel.Resources.Themes);

            levelState.PostProcessing.Clear();
            levelState.ColorCurves.Clear();
            levelState.Player.Clear();
            levelState.Camera.Clear();
            levelState.Settings.SetDefault();
        }

        // The decision lives here because the recommended number does: LevelState.Shrink is the mechanism,
        // and this is the only class holding it beside ResourceSettings.InstancesCapacity. The object map
        // proxies all eleven.

        /// <summary> Hands a closed level's native buffers back, when what they reserved has stopped
        /// bearing any relation to what the next level will want. </summary>
        public void ShrinkLevelState(ref LevelState levelState, int nextLevelObjects = 0)
        {
            if (!levelState.Initialized) return;

            var current = levelState.Instances.Instances.Capacity;
            if (!LevelStateShrinkPolicy.ShouldShrink(current, _resourceSettings.InstancesCapacity,
                    nextLevelObjects)) return;

            levelState.Shrink();
            BHLogger.Log<LevelStateBuilder>(
                $"Shrunk LevelState: object capacity {current} -> {levelState.Instances.Instances.Capacity}");
        }

        public void AddInframe(ObjectId objectId, ObjectId parentObjectId, bool visible,
            RectTransform2D transform, ref LevelState levelState)
        {
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.Instances.AddInframe(objectId, ObjectType.RectObject, visible, transform);
        }

        // An overlay says WHICH SHAPE it is and almost never a texture: textureResourceId defaults to Null,
        // and opaque stays opt-in and last (see ShapeInstancesGroup.AddInframe, also why colliderId has no
        // default).

        /// <summary> Adds one inframe shape with a single flat colour. </summary>
        public void AddInframeShape(ObjectId objectId, ObjectId parentObjectId, bool active,
            ShapeId shapeId, ShapeId colliderId, RectTransform2D transform, float4 color,
            ref LevelState levelState, TextureResourceId textureResourceId = default, bool opaque = false)
        {
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.Instances.AddInframe(objectId, ObjectType.ShapeObject, active, transform);
            levelState.ShapeInstances.AddInframe(objectId, shapeId, colliderId, textureResourceId, color, opaque);
        }

        /// <summary> Adds one inframe shape with a per-corner colour matrix. </summary>
        public void AddInframeShape(ObjectId objectId, ObjectId parentObjectId, bool active,
            ShapeId shapeId, ShapeId colliderId, RectTransform2D transform, float4x4 colors,
            ref LevelState levelState, TextureResourceId textureResourceId = default, bool opaque = false)
        {
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.Instances.AddInframe(objectId, ObjectType.ShapeObject, active, transform);
            levelState.ShapeInstances.AddInframe(objectId, shapeId, colliderId, textureResourceId, colors, opaque);
        }

        public void AddInframeEffect(ObjectId objectId, ObjectId parentObjectId, EffectId effectId, bool visible,
            FixedBitArray64 dirtyMask,
            EffectState effectState, RectTransform2D transform, TimeData timeData, ref LevelState levelState)
        {
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.Instances.AddInframe(objectId, ObjectType.EffectObject, visible, transform);

            var instance = EffectInstance.GetInframe(effectId, dirtyMask, timeData);
            levelState.EffectInstances.AddState(effectId, effectState);
            levelState.EffectInstances.AddInstance(objectId, instance);
        }

        public void AddInframeText(ObjectId objectId, ObjectId parentObjectId, bool visible, TextInstance textInstance,
            RectTransform2D transform, string text, float4 color, FontSizeKeyState fontSize, ref LevelState levelState)
        {
            levelState.Ids.AddInframe(objectId, parentObjectId);
            levelState.Instances.AddInframe(objectId, ObjectType.TextObject, visible, transform);
            levelState.TextInstances.AddInframe(objectId, textInstance, text, color, fontSize, levelState.Texts);
        }

        public void RemoveInframe(ObjectId objectId, ref LevelState levelState)
        {
            levelState.Ids.RemoveInframe(objectId);
            levelState.Instances.Remove(objectId);
        }

        public void RemoveInframeShape(ObjectId objectId, ref LevelState levelState)
        {
            levelState.Ids.RemoveInframe(objectId);
            levelState.Instances.Remove(objectId);
            levelState.ShapeInstances.Remove(objectId);
        }

        public void RemoveInframeEffect(ObjectId objectId, EffectId effectId, ref LevelState levelState)
        {
            levelState.Ids.RemoveInframe(objectId);
            levelState.Instances.Remove(objectId);

            levelState.EffectInstances.RemoveState(effectId, levelState.Curves);
            levelState.EffectInstances.RemoveInstance(objectId);
        }

        public void RemoveInframeText(ObjectId objectId, ref LevelState levelState)
        {
            levelState.Ids.RemoveInframe(objectId);
            levelState.Instances.Remove(objectId);
            levelState.TextInstances.Remove(objectId, levelState.Texts);
        }

        // The two ranges are NOT the same span, and swapping them is silent: Frame2Id takes the RESOLVED
        // span, RectInstance.startFrame the AUTHORED one (keyframes are local to it). Root AGENTS.md,
        // "Frames, spans".

        /// <summary> Adds one object to the runtime state, visible over its resolved span. </summary>
        public void AddObject(RectObject obj, IObjectScope scope, ref LevelState levelState, int framerate,
            Dictionary<ObjectId, FrameSpan> resolveCache = null)
        {
            if (FrameSpanFitMath.TryResolve(scope, obj.ObjectId, resolveCache, out var played))
                levelState.Ids.AddDefault(obj.ObjectId, obj.ParentObjectId, played);
            else
                levelState.Ids.AddDefault(obj.ObjectId, obj.ParentObjectId);

            switch (obj)
            {
                case ShapeObject shapeObject:
                    levelState.Instances.AddDefault(shapeObject, ObjectType.ShapeObject, framerate);
                    // Resolved here, not per frame: an object's pool is fixed for its lifetime. It must run
                    // AFTER the theme groups AND the texture maps (ThemeRef is decidable only against the
                    // real matrices).
                    levelState.ShapeInstances.AddDefault(shapeObject, framerate, levelState.Themes.Matrices);
                    break;
                case EffectObject effectObject:
                    levelState.Instances.AddDefault(effectObject, ObjectType.EffectObject, framerate);
                    levelState.EffectInstances.AddInstance(effectObject);
                    break;
                case TextObject textObject:
                    levelState.Instances.AddDefault(textObject, ObjectType.TextObject, framerate);
                    levelState.TextInstances.AddDefault(textObject, framerate, levelState.Texts);
                    break;
                case PrefabObject prefabObject:
                    // Pure transform anchor for its already-materialized subtree, same as the bare
                    // RectObject case - see BH.Core.Services.PrefabMaterializer for how its children
                    // are created/kept in sync (never resolved at load time).
                    levelState.Instances.AddDefault(prefabObject, ObjectType.PrefabObject, framerate);
                    break;
                default:
                    levelState.Instances.AddDefault(obj, ObjectType.RectObject, framerate);
                    break;
            }
        }

        public void RemoveObject(ObjectId objectId, ref LevelState levelState)
        {
            RemoveObjectInstance(objectId, ref levelState);
            levelState.Ids.RemoveDefault(objectId);
        }

        // Split off RemoveObject so the whole-level teardown reuses it without the span removal. THE SPAN
        // REMOVAL BELONGS TO THE CALLER: a trailing Ids.RemoveDefault here makes RemoveObjects pay a scan per
        // object again (NATIVE_COLLECTIONS.md, "Teardown is a pair").
        private void RemoveObjectInstance(ObjectId objectId, ref LevelState levelState)
        {
            switch (levelState.Instances.ObjectTypes[objectId])
            {
                case ObjectType.ShapeObject:
                    levelState.Instances.Remove(objectId);
                    levelState.ShapeInstances.Remove(objectId);
                    break;
                case ObjectType.EffectObject:
                    levelState.Instances.Remove(objectId);
                    levelState.EffectInstances.RemoveInstance(objectId);
                    break;
                case ObjectType.TextObject:
                    levelState.Instances.Remove(objectId);
                    levelState.TextInstances.Remove(objectId, levelState.Texts);
                    break;
                case ObjectType.RectObject:
                case ObjectType.PrefabObject:
                default:
                    levelState.Instances.Remove(objectId);
                    break;
            }
        }

        // Resource-level Add/Remove of one EffectData (EffectState is a shared resource keyed by EffectId),
        // used by the Level Settings effect manager instead of the per-ObjectId AddObject/RemoveObject path.
        public void AddEffectResource(EffectId effectId, EffectData effectData, ref LevelState levelState,
            int framerate)
        {
            levelState.EffectInstances.AddState(effectId, effectData, _registryManager.Textures, levelState.Curves,
                framerate);
        }

        public void RemoveEffectResource(EffectId effectId, ref LevelState levelState)
        {
            levelState.EffectInstances.RemoveState(effectId, levelState.Curves);
        }

        public void AddAudioTrack(LevelTrack track, ref LevelState levelState, int framerate)
        {
            levelState.Ids.AddAudio(track.AudioId, track.Span);
            levelState.Audio.Add(track, framerate);
        }

        public void RemoveAudioTrack(AudioId audioId, ref LevelState levelState)
        {
            levelState.Ids.RemoveAudio(audioId);
            levelState.Audio.Remove(audioId);
        }

        // Private

        // Torn down off Instances, not Frame2Id: an object authored outside its parent plays on no frame yet
        // is fully added. Inframe objects are skipped (the editor's). Spans are dropped in ONE call after the
        // loop.
        internal void RemoveObjects(ref LevelState levelState)
        {
            var ids = levelState.Instances.ObjectTypes.GetKeyArray(Allocator.Temp);
            foreach (var objectId in ids)
            {
                if (objectId.IsInframe()) continue;
                RemoveObjectInstance(objectId, ref levelState);
                levelState.Ids.RemoveDefaultKeepSpan(objectId);
            }

            ids.Dispose();

            levelState.Ids.ClearSpans();
        }

        private void AddAudio(Level srcLevel, ref LevelState levelState, int framerate)
        {
            foreach (var track in srcLevel.Audio.Tracks.Values)
                AddAudioTrack(track, ref levelState, framerate);
            levelState.Ids.RebuildAudios();
        }

        private void RemoveAudio(ref AudioGroup audioGroup, ref IdsGroup idsGroup)
        {
            idsGroup.ClearAudio();
            audioGroup.Clear();
        }

        // Both tiers land in one group, indistinguishable afterwards, so one ShapeId field references either.
        // Nothing normalizes on the way through: the hitbox agrees with its art by construction.

        private void AddCompositeShapes(Level srcLevel, ref CompositeShapeGroup compositeShapeGroup)
        {
            var presets = _gameResources.ShapePresets;
            if (presets)
            {
                foreach (var entry in presets.Entries)
                {
                    if (entry == null) continue;

                    var presetTriangles = entry.Triangles;
                    compositeShapeGroup.Add(entry.ShapeId, presetTriangles, presetTriangles.Count);
                }
            }

            var triangles = new List<TriangleShapeState>();
            foreach (var compositeShape in srcLevel.Resources.CompositeShapes.Values)
            {
                ShapeMeshUtils.ExpandTriangles(compositeShape.Vertices, compositeShape.Indices, triangles);
                compositeShapeGroup.Add(compositeShape.ShapeId, triangles, triangles.Count);
            }
        }

        private void RemoveCompositeShapes(ref CompositeShapeGroup compositeShapeGroup)
        {
            compositeShapeGroup.Clear();
        }
    }
}
