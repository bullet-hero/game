using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.Core.Services.Pools;
using BH.GamePlayer;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared.Collections;
using BH.SDK.Transforms;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// The global collider view: every live hitbox as a translucent fill. Walks EXACTLY the arrays the
    /// collision jobs walk (CollisionCircleShapeJob), so view and test cannot disagree.
    /// </summary>
    public class ColliderOverlayService : BaseInframeService
    {
        private const int LayerPoolCapacity = 256;

        private readonly EditorPreviewModeService _preview;
        private readonly ColliderViewModeService _mode;
        private readonly LevelStateBuilder _builder;
        private readonly InframeObjectIdPool _idPool;
        private readonly EditorSettings _settings;
        private readonly UserLogger _logger;
        private readonly Camera _camera;

        private NativePool<float, LayerPolicy> _layers;

        private readonly List<ColliderOverlayHandle> _overlays = new(64);
        private readonly List<Candidate> _candidates = new(64);

        private readonly struct Candidate
        {
            public readonly RectTransform2D Transform;
            public readonly ShapeId ColliderId;

            public Candidate(RectTransform2D transform, ShapeId colliderId)
            {
                Transform = transform;
                ColliderId = colliderId;
            }
        }

        public ColliderOverlayService(ColliderViewModeService mode, LevelStateBuilder builder,
            InframeObjectIdPool idPool, EditorSettings settings, UserLogger logger, Camera camera,
            GameData gameData, LevelPlayer player, EditorPreviewModeService preview)
            : base(gameData, player)
        {
            _preview = preview;
            _mode = mode;
            _builder = builder;
            _idPool = idPool;
            _settings = settings;
            _logger = logger;
            _camera = camera;

            _layers = new NativePool<float, LayerPolicy>(LayerPolicy.DefaultColliders, LayerPoolCapacity, Allocator.Persistent);
        }

        // Every editor overlay answers the preview key the same way - see
        // EditorPreviewModeService for why it is a teardown rather than a draw flag.
        protected override bool Hidden => _preview.OverlaysHidden;

        // Nothing is created up front: with the mode off (the default) this owns no objects at all.
        protected override void Create(ref LevelState levelState) { }

        protected override void Destroy(ref LevelState levelState)
        {
            Release(0, ref levelState);
        }

        public override void Dispose()
        {
            base.Dispose();
            _layers.Dispose();
        }

        protected override void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            // Initialized says the level is loaded, not that the native buffers are still alive -
            // Play-mode exit destroys scopes in an order Unity does not define. Same guard shape as
            // GridOverlayService's.
            if (!levelState.Initialized || !levelFrameState.Initialized) return;

            if (!_mode.Enabled)
            {
                Release(0, ref levelState);
                return;
            }

            CollectCandidates(ref levelFrameState);

            var max = _settings.World.ColliderViewMaxObjects;
            if (_candidates.Count > max)
            {
                var count = _candidates.Count;
                _candidates.Clear();
                Release(0, ref levelState);
                _mode.SetEnabled(false);
                _logger.WarnKey("editor_collider-view_over-limit", count, max);
                return;
            }

            var color = ColliderOverlayMath.ResolveColor(GameData.Settings.Graphics.CollidersMode.Color,
                GameData.Settings.GameEditor.Selection.ColliderOpacityView);

            Resize(_candidates.Count, ref levelState);
            for (var i = 0; i < _candidates.Count; i++)
                SetOverlay(_overlays[i], _candidates[i], color, ref levelState);

            _candidates.Clear();
        }

        // The player's own circle is collected here too: one more thing the level can be hit by, sharing the
        // cap and pool.
        private void CollectCandidates(ref LevelFrameState levelFrameState)
        {
            _candidates.Clear();

            var center = ((float3)_camera.transform.position).xy;
            var halfSize = new float2(_camera.orthographicSize * _camera.aspect, _camera.orthographicSize);

            var space = levelFrameState.FrameIds.ShapeSpace;
            var shapeIndex2Index = levelFrameState.FrameIds.ShapeIndex2Index;
            var colliderIds = levelFrameState.FrameShapeInstances.ColliderIds;
            var transforms = levelFrameState.FrameInstances.GlobalTransforms;
            var activeMasks = levelFrameState.FrameInstances.GlobalActiveMasks;

            for (var shapeIndex = 0; shapeIndex < space.ScheduleCount; shapeIndex++)
            {
                if (!space.IsLive(shapeIndex)) continue;

                var colliderId = colliderIds[shapeIndex];
                if (!colliderId.IsEnabled()) continue;

                var index = shapeIndex2Index[shapeIndex];
                if (!activeMasks[index]) continue;

                var transform = transforms[index];
                if (!ColliderOverlayMath.IsInViewport(transform, center, halfSize)) continue;

                _candidates.Add(new Candidate(transform, colliderId));
            }

            var circle = Player.OverlapDetectionProvider.CircleData;
            if (circle.Radius > 0f)
            {
                _candidates.Add(new Candidate(
                    ColliderOverlayMath.BuildPlayerTransform(circle.Position, circle.Radius, 0f), ShapeId.Circle.Fill));
            }
        }

        private static void SetOverlay(ColliderOverlayHandle handle, Candidate candidate, float4 color,
            ref LevelState levelState)
        {
            levelState.Instances.SetInframe(handle.InframeId,
                ColliderOverlayMath.BuildTransform(candidate.Transform, handle.Layer));
            levelState.ShapeInstances.SetInframeShape(handle.InframeId, candidate.ColliderId);
            levelState.ShapeInstances.ColorStates.SetElement(handle.InframeId, 0,
                Color4X4KeyState.GetDefault(color));
        }

        private void Resize(int count, ref LevelState levelState)
        {
            if (_overlays.Count > count)
            {
                Release(count, ref levelState);
                return;
            }

            // A fresh overlay's shape, transform and colour are all overwritten by this same tick's
            // SetOverlay, so the creation path needs none of them.
            while (_overlays.Count < count)
            {
                var layer = _layers.Get();
                var objectId = _idPool.Get();

                _builder.AddInframeShape(objectId, ObjectId.Null, true, ShapeId.Null, ShapeId.Null,
                    ColliderOverlayMath.BuildTransform(RectTransform2D.Zero, layer), float4.zero, ref levelState);

                _overlays.Add(new ColliderOverlayHandle(objectId, layer));
            }
        }

        private void Release(int keep, ref LevelState levelState)
        {
            for (var i = _overlays.Count - 1; i >= keep; i--)
            {
                var handle = _overlays[i];
                _builder.RemoveInframeShape(handle.InframeId, ref levelState);
                _idPool.Return(handle.InframeId);
                _layers.Release(handle.Layer);
                _overlays.RemoveAt(i);
            }
        }
    }
}
