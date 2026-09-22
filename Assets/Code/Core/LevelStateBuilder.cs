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

        // seedOverride is whoever launched this run wanting one specific seed (the menu's and the
        // editor's launch fields both feed it); LevelRules.NullSeed - the default - means they
        // did not, and the level's own Seed, or a generated one, applies instead. Every other caller
        // of AddLevel is an edit-time rebuild that has no launch to speak of, hence the default.
        public void AddLevel(Level srcLevel, ref LevelState levelState, int seedOverride = LevelRules.NullSeed)
        {
            var job = BeginAddLevel(srcLevel, ref levelState, seedOverride);
            while (StepAddLevel(job, ref levelState, NoBudget))
            {
            }
        }

        // THE STEPPED FORM IS THE ONLY FORM, and `AddLevel` above is one call of it with the budget
        // switched off - which is the whole reason this is safe to have. Two implementations of a
        // build this size would be two things to keep in step, and the one that runs in the editor's
        // rebuild path is not the one a player would exercise. With `NoBudget` the object sweep runs
        // to the end on the first step, so the sequence of calls is exactly what it was before this
        // existed; `Core.Tests`' `LevelBuildJobTests` pins that.
        //
        // WHY IT IS STEPPED AT ALL: `Building` is the one stage of a load that is synchronous main
        // thread work, so for as long as it is one call there is nothing to cancel and nothing to
        // report - and on a heavy level it is a visible freeze rather than a wait. Yielding between
        // batches is the same shape `WarmBotDriver` uses for the bake and `OperationHistoryJumpService`
        // uses for a history walk, for the same mechanical reason: `ref LevelState` cannot cross an
        // `await`, so the driver lives where `GameData` does and calls back in once per frame.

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

            // Placed PrefabObject instances are already fully materialized, permanent objects living
            // directly in srcLevel.Game.Objects (see BH.Core.Services.PrefabMaterializer) - there is
            // nothing prefab-specific left to resolve at load time.
            //
            // Rebuilt ONCE, after the whole sweep, and that is what NativeIntervalIndex's two write
            // modes are for: every AddDefault above appended without ordering anything, so this is
            // the single sort that pays for all of them. Rebuilding per batch would pay it per batch.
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

        // THE DECISION LIVES HERE BECAUSE THE RECOMMENDED NUMBER DOES. LevelState.Shrink is the
        // mechanism and says nothing about when; ResourceSettings.InstancesCapacity is what a level
        // is normally built for, and this is the only class holding both. The object map is the
        // proxy for all eleven collections beside it - they grow together, being keyed by the same
        // ObjectIds.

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

        // An overlay says WHICH SHAPE it is and, almost always, nothing about a texture: it wants an
        // arrow, a ring, a bar, and a flat colour on it. So textureResourceId defaults to Null (no
        // image, just the tint) and opaque stays opt-in and last, keeping every existing call site's
        // transparent path - see ShapeInstancesGroup.AddInframe for what asking for the opaque one
        // takes on, and for why colliderId is the one argument with no default.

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

        // The two frame ranges written here are deliberately NOT the same span, and swapping them is
        // silent. Frame2Id decides which frames the object is visible on, so it takes the RESOLVED
        // span - clipped by every ancestor. Instances (RectInstance.startFrame) is the base every
        // keyframe of this object is stored local to, so it takes the AUTHORED one: clipping that
        // would slide the whole animation earlier instead of just hiding the part the parent cut off.
        //
        // See FrameSpanFitMath's header for why the authored span is what the model stores.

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
                    // Resolved here rather than per frame because the pool an object renders from
                    // is fixed for its whole lifetime. It has to run AFTER the theme groups AND the
                    // texture maps are built - a ThemeRef colour is only decidable against the real
                    // matrices (Level.Resources.Themes alone would miss every game-defined theme),
                    // and the texture's own opacity comes from ResourceId2TextureOpaque.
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

        // Split off RemoveObject so the whole-level teardown can reuse it without the span removal -
        // see IdsGroup's teardown pair for why that one call is what made closing a heavy level
        // quadratic. Everything below is a hash-map removal and stays O(1) per object.
        //
        // THE SPAN REMOVAL BELONGS TO THE CALLER, and putting it back here is the exact regression
        // that made this split a no-op for a whole release: the extraction kept the trailing
        // Ids.RemoveDefault, so RemoveObjects still paid one full interval-tree scan per object and
        // volcano (19341 objects) took as long to close as it took to open. RemoveObject asks for the
        // span itself; RemoveObjects drops every span in one ClearSpans.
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

        // Resource-level Add/Remove for a single EffectData (see EffectInstancesGroup - EffectState
        // is a shared resource keyed by EffectId, not per-ObjectId data), used by
        // OpLevelAddEffectResource/OpLevelRemoveEffectResource (Level Settings' effect manager)
        // instead of the AddObject/RemoveObject path, which only ever touches per-ObjectId
        // Instances.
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

        // Torn down off Instances rather than off Ids.Frame2Id: an object authored entirely outside
        // its parent plays on no frame and so never enters the interval tree, but it is still fully
        // added everywhere else - reading the roster off Frame2Id would leak exactly those objects.
        // Inframe objects are skipped because they belong to the editor, not to the level being
        // closed (see LevelStateBuilder's AddInframe* path).
        //
        // The SPANS are dropped in one call rather than inside the loop, and that is the difference
        // between a level swap and a hang: RemoveDefault removes from the interval tree by scanning
        // it, so N of them cost O(N^2) - see IdsGroup's teardown pair. Nothing about the loop needs
        // the tree to shrink as it goes, since the whole of it is going.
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

        // Both tiers land in the same group and are indistinguishable afterwards, which is what lets
        // one ShapeId field reference either, and both expand exactly the coordinates they store -
        // the same ones their render mesh was built from. Nothing normalizes on the way through:
        // that is what makes a hitbox agree with its art by construction rather than by two call
        // sites remembering the same transform.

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