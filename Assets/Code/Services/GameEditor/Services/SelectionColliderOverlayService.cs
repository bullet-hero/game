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
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared.Collections;
using BH.SDK.Transforms;
using UniRx;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Services
{
    /// <summary> One overlay object and the layer slot it was handed. </summary>
    public readonly struct ColliderOverlayHandle
    {
        public readonly ObjectId InframeId;
        public readonly float Layer;

        public ColliderOverlayHandle(ObjectId inframeId, float layer)
        {
            InframeId = inframeId;
            Layer = layer;
        }
    }

    /// <summary>
    /// Draws the actual hitbox of every selected object as a translucent fill - the answer to "where
    /// is this thing's collider", which nothing in the editor could show before. The selection border
    /// draws the object's RECT; a collider is a different shape on a different id (ColliderId), and
    /// the two are allowed to disagree completely.
    ///
    /// Three things about it are decisions rather than details.
    ///
    /// An object with no collider gets no overlay AT ALL, and that absence is the feature: "nothing
    /// is drawn here" is how an author learns a bullet is decoration. Same for an inactive one -
    /// Active gates collision as well as drawing, so an inert hitbox must not read as a live one.
    ///
    /// The overlay is a ROOT object carrying the target's own composed transform, not a child
    /// parented to it. Parenting would run RectTransform2D.Apply a second time and fold the target's
    /// size and anchors in twice; the composed transform is already exactly what the collision jobs
    /// test against (see CollisionUtils.LocalToGlobal), so passing it through unchanged is what makes
    /// the fill land on the hitbox rather than near it.
    ///
    /// It is a BaseInframeService, so it keeps drawing while playback is paused - like the selection
    /// border and the gizmo handles, and unlike anything that only makes sense while running.
    ///
    /// It is OFF by default (GameEditorSettings.Selection.PreviewColliderOnSelect), which is the opposite call
    /// to every other overlay here: this one covers the object the author has just picked and is
    /// about to work on, so most of the time it is in the way rather than informative. The setting is
    /// a preference rather than a session toggle for the reason GridSize is one - it describes how
    /// the author works, not what the viewport is showing right now - and the global collider view
    /// (ColliderViewModeService) is the session-shaped answer to the same question.
    /// </summary>
    public class SelectionColliderOverlayService : BaseInframeService
    {
        private const int LayerPoolCapacity = 64;

        private readonly EditorPreviewModeService _preview;
        private readonly SelectionService _selection;
        private readonly LevelStateBuilder _builder;
        private readonly InframeObjectIdPool _idPool;
        private readonly EditorSettings _settings;

        private NativePool<float, LayerPolicy> _layers;

        private readonly Dictionary<ObjectId, ColliderOverlayHandle> _overlays = new();
        private readonly List<ObjectId> _toRemoveBuffer = new();
        private readonly CompositeDisposable _disposables = new();

        public SelectionColliderOverlayService(SelectionService selection, LevelStateBuilder builder,
            InframeObjectIdPool idPool, EditorSettings settings, GameData gameData,
            LevelPlayer player, EditorPreviewModeService preview)
            : base(gameData, player)
        {
            _preview = preview;
            _selection = selection;
            _builder = builder;
            _idPool = idPool;
            _settings = settings;

            _layers = new NativePool<float, LayerPolicy>(LayerPolicy.DefaultColliders, LayerPoolCapacity,
                Allocator.Persistent);
        }

        // Every editor overlay answers the preview key the same way - see
        // EditorPreviewModeService for why it is a teardown rather than a draw flag.
        protected override bool Hidden => _preview.OverlaysHidden;

        // Deselection is handled immediately while creation waits for the next Update, for the reason
        // InframeSelectionService documents at length: Delete deselects and destroys the object
        // synchronously from an input callback, and an overlay destroyed on our own next tick would
        // still be part of the LevelState this frame is built from - visible for one frame after the
        // object it belongs to is gone.
        protected override void Create(ref LevelState levelState)
        {
            _selection.OnRemove.Subscribe(OnDeselected).AddTo(_disposables);
        }

        protected override void Destroy(ref LevelState levelState)
        {
            ReleaseAll(ref levelState);
            _disposables.Clear();
        }

        public override void Dispose()
        {
            base.Dispose();
            _layers.Dispose();
        }

        protected override void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            if (!levelState.Initialized || !levelFrameState.Initialized) return;

            // Releasing rather than merely skipping: the setting can be turned off with something
            // selected, and overlays left behind would stay on screen until the next deselect.
            if (!GameData.Settings.GameEditor.Selection.PreviewColliderOnSelect)
            {
                ReleaseAll(ref levelState);
                return;
            }

            Reconcile(ref levelState, ref levelFrameState);

            var color = ColliderOverlayMath.ResolveColor(GameData.Settings.Graphics.CollidersMode.Color,
                GameData.Settings.GameEditor.Selection.ColliderOpacitySelection);
            foreach (var pair in _overlays)
                UpdateOverlay(pair.Key, pair.Value, color, ref levelState, ref levelFrameState);
        }

        private void OnDeselected(ObjectId objectId)
        {
            if (!GameData.LevelState.Initialized) return;
            if (!_overlays.TryGetValue(objectId, out var handle)) return;

            DestroyOverlay(handle, ref GameData.LevelState);
            _overlays.Remove(objectId);
        }

        // Presence is asked per candidate id rather than by scanning the frame, the same way
        // InframeSelectionService does it: the overlays are themselves objects in the frame, so a
        // scan would grow with the very thing it manages.
        private void Reconcile(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var frameIds = levelFrameState.FrameIds;

            // Read as empty inside Prefab Mode, for InframeSelectionService's reason: SelectedIds
            // then holds template ids, which are unique only within that scope. Reading it as empty
            // instead of returning early is what makes the teardown below clear the transition.
            var selectionApplies = GameData.ActivePrefabId == null;

            _toRemoveBuffer.Clear();
            foreach (var objectId in _overlays.Keys)
            {
                if (!selectionApplies || !_selection.IsSelected(objectId)
                                      || !frameIds.Id2Index.ContainsKey(objectId)
                                      || !HasLiveCollider(objectId, ref levelState, ref levelFrameState))
                    _toRemoveBuffer.Add(objectId);
            }

            foreach (var objectId in _toRemoveBuffer)
            {
                DestroyOverlay(_overlays[objectId], ref levelState);
                _overlays.Remove(objectId);
            }

            if (!selectionApplies) return;

            using var enumerator = _selection.SelectedIds.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var objectId = enumerator.Current;
                if (_overlays.ContainsKey(objectId)) continue;
                if (!frameIds.Id2Index.ContainsKey(objectId)) continue;
                if (!HasLiveCollider(objectId, ref levelState, ref levelFrameState)) continue;

                _overlays.Add(objectId, CreateOverlay(ref levelState));
            }
        }

        /// <summary> Does this object have a collider that is live this frame? Both halves of the
        /// question collision itself asks - a real ColliderId, and an Active object. </summary>
        private static bool HasLiveCollider(ObjectId objectId, ref LevelState levelState,
            ref LevelFrameState levelFrameState)
        {
            if (!levelState.ShapeInstances.Colliders.TryGetValue(objectId, out var colliderId)) return false;
            if (!colliderId.IsEnabled()) return false;

            var frameIndex = levelFrameState.FrameIds.Id2Index[objectId];
            return levelFrameState.FrameInstances.GlobalActiveMasks[frameIndex];
        }

        // Created with no shape and no colour: both are written by this same tick's UpdateOverlay, so
        // the creation path needs neither - the same shape GridOverlayService's Resize takes.
        private ColliderOverlayHandle CreateOverlay(ref LevelState levelState)
        {
            var layer = _layers.Get();
            var objectId = _idPool.Get();

            _builder.AddInframeShape(objectId, ObjectId.Null, true, ShapeId.Null, ShapeId.Null,
                ColliderOverlayMath.BuildTransform(RectTransform2D.Zero, layer), float4.zero, ref levelState);

            return new ColliderOverlayHandle(objectId, layer);
        }

        private static void UpdateOverlay(ObjectId targetId, ColliderOverlayHandle handle, float4 color,
            ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var frameIndex = levelFrameState.FrameIds.Id2Index[targetId];
            var transform = levelFrameState.FrameInstances.GlobalTransforms[frameIndex];
            var colliderId = levelState.ShapeInstances.Colliders[targetId];

            levelState.Instances.SetInframe(handle.InframeId,
                ColliderOverlayMath.BuildTransform(transform, handle.Layer));
            levelState.ShapeInstances.SetInframeShape(handle.InframeId, colliderId);
            levelState.ShapeInstances.ColorStates.SetElement(handle.InframeId, 0,
                Color4X4KeyState.GetDefault(color));
        }

        private void ReleaseAll(ref LevelState levelState)
        {
            if (_overlays.Count == 0) return;

            foreach (var handle in _overlays.Values)
                DestroyOverlay(handle, ref levelState);
            _overlays.Clear();
        }

        private void DestroyOverlay(ColliderOverlayHandle handle, ref LevelState levelState)
        {
            _builder.RemoveInframeShape(handle.InframeId, ref levelState);
            _idPool.Return(handle.InframeId);
            _layers.Release(handle.Layer);
        }
    }
}