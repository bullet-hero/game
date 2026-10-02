using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.Core.Services.Pools;
using BH.GamePlayer;
using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services.Bots;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared.Collections;
using BH.SDK.Transforms;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// What the bot is thinking, drawn in the viewport: its clearance field, the point it is heading
    /// for, and how far it believes it can get this frame. A BaseInframeService like the grid and the
    /// collider view, so it keeps drawing while playback is paused - which is most of when an author
    /// looks at it, and the one state where the bot's decision is completely stable.
    ///
    /// It COMPUTES NOTHING. Every number it draws is read back off the reflex bot's own lookahead,
    /// so what is on screen and what the bot acted on cannot disagree - the same rule
    /// ColliderOverlayService follows by walking the collision jobs' own arrays rather than the
    /// authored model.
    ///
    /// It draws the REFLEX bot and only that one, which is why it asks BotService for that driver by
    /// name: a clearance field is what this bot happens to think in, not what a bot is, and a second
    /// bot with no grid at all has nothing here to show. It draws nothing while another kind plays.
    ///
    /// Four preferences drive it (GameEditorSettings.Player): a master that is OFF, and three parts
    /// that are ON. Opening the master is meant to show the whole picture at once; the parts exist to
    /// take pieces of it away again, so defaulting them off would make the master do nothing.
    /// </summary>
    public class ReflexDebugOverlayService : BaseInframeService
    {
        private const int LayerPoolCapacity = 4096;

        private readonly EditorPreviewModeService _preview;
        private readonly EditorAvatarService _avatar;
        private readonly BotService _bot;
        private readonly LevelStateBuilder _builder;
        private readonly InframeObjectIdPool _idPool;

        private NativePool<float, LayerPolicy> _layers;

        private readonly List<OverlayHandle> _cells = new(256);
        private readonly List<OverlayHandle> _markers = new(4);

        private readonly struct OverlayHandle
        {
            public readonly ObjectId InframeId;
            public readonly float Layer;

            public OverlayHandle(ObjectId inframeId, float layer)
            {
                InframeId = inframeId;
                Layer = layer;
            }
        }

        public ReflexDebugOverlayService(BotService bot, LevelStateBuilder builder,
            InframeObjectIdPool idPool, GameData gameData, LevelPlayer player,
            EditorPreviewModeService preview, EditorAvatarService avatar)
            : base(gameData, player)
        {
            _preview = preview;
            _avatar = avatar;
            _bot = bot;
            _builder = builder;
            _idPool = idPool;

            _layers = new NativePool<float, LayerPolicy>(LayerPolicy.DefaultBotDebug,
                LayerPoolCapacity, Allocator.Persistent);
        }

        // Every editor overlay answers the preview key the same way - see
        // EditorPreviewModeService for why it is a teardown rather than a draw flag.
        protected override bool Hidden => _preview.OverlaysHidden;

        // Nothing is created up front: with the master off (the default) this owns no objects at all.
        protected override void Create(ref LevelState levelState) { }

        protected override void Destroy(ref LevelState levelState) => ReleaseAll(ref levelState);

        public override void Dispose()
        {
            base.Dispose();
            _layers.Dispose();
        }

        protected override void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            // Initialized says the level is loaded, not that the native buffers are still alive -
            // Play-mode exit destroys scopes in an order Unity does not define. Same guard shape as
            // GridOverlayService's and ColliderOverlayService's.
            if (!levelState.Initialized || !levelFrameState.Initialized) return;

            var preferences = GameData.Settings.GameEditor.Player;
            var reflex = _bot.Reflex;
            var lookahead = reflex?.Lookahead;

            // AND THE PREVIEW PLAYER HAS TO STILL BE THERE. A driver outlives the avatar it drove -
            // BotService keeps every one it has built for the session - so the lookahead filled in on
            // the last frame the bot ran stays perfectly readable after the author switches the
            // player off, and this went on drawing a decision nothing was acting on. Asked of the
            // avatar service rather than of the driver, since whether there is a bot at all is that
            // service's own answer (EditorAvatarService.ActiveBot).
            if (!preferences.BotDebug || !_avatar.Active || lookahead == null || reflex.Horizon <= 0)
            {
                ReleaseAll(ref levelState);
                return;
            }

            DrawGrid(preferences.BotDebugGrid, lookahead, ref levelState);
            DrawMarkers(preferences, reflex, lookahead, ref levelState);
        }

        #region The clearance field

        private void DrawGrid(bool enabled, ReflexLookahead lookahead, ref LevelState levelState)
        {
            if (!enabled)
            {
                Release(_cells, 0, ref levelState);
                return;
            }

            var camera = lookahead.GridCamera;
            if (!ReflexMath.IsUsableCamera(camera))
            {
                Release(_cells, 0, ref levelState);
                return;
            }

            var grid = lookahead.CollapsedGrid;
            var resolution = lookahead.Resolution;

            // The ramp normalizes against the bot's OWN influence radius, read back off the lookahead
            // rather than restated here - a debug view with its own copy of a tuning number is a view
            // that eventually disagrees with the thing it is supposed to be showing.
            var influence = lookahead.InfluenceRadius;

            Resize(_cells, grid.Length, ShapeId.Square.Fill, ref levelState);

            for (var i = 0; i < grid.Length; i++)
            {
                var cell = ReflexMath.CellOf(i, resolution);
                var color = ReflexDebugOverlayMath.ResolveCellColor(grid[i], influence, 1f);

                Set(_cells[i], ShapeId.Square.Fill,
                    ReflexDebugOverlayMath.BuildCellTransform(cell, resolution, camera, _cells[i].Layer),
                    color, ref levelState);
            }
        }

        #endregion

        #region The decision

        private void DrawMarkers(SDK.Models.SettingGroups.GameEditor.EditorPlayerSettings preferences,
            ReflexBotDriver reflex, ReflexLookahead lookahead, ref LevelState levelState)
        {
            var decision = reflex.LastDecision;
            if (!decision.Valid)
            {
                Release(_markers, 0, ref levelState);
                return;
            }

            var wantTarget = preferences.BotDebugTarget;
            var wantReach = preferences.BotDebugReach;

            var count = (wantTarget ? 1 : 0) + (wantReach ? 2 : 0);
            Resize(_markers, count, ShapeId.Circle.Fill, ref levelState);

            var next = 0;
            if (wantTarget)
            {
                var handle = _markers[next++];
                Set(handle, ShapeId.Circle.Fill,
                    ReflexDebugOverlayMath.BuildMarkerTransform(decision.Target,
                        ReflexDebugOverlayMath.TargetMarkerSize, handle.Layer),
                    ReflexDebugOverlayMath.TargetMarkerColor, ref levelState);
            }

            if (!wantReach) return;

            // The reach is read back off the same lookahead the decision came from rather than
            // recomputed here - two copies of the formula is exactly how a debug view starts lying.
            var avatar = reflex.LastAvatarPosition;

            var walk = _markers[next++];
            Set(walk, ShapeId.Circle.T32,
                ReflexDebugOverlayMath.BuildRingTransform(avatar, reflex.LastWalkRadius, walk.Layer),
                ReflexDebugOverlayMath.WalkRingColor, ref levelState);

            var dash = _markers[next];
            Set(dash, ShapeId.Circle.T32,
                ReflexDebugOverlayMath.BuildRingTransform(avatar, reflex.LastDashRadius, dash.Layer),
                ReflexDebugOverlayMath.DashRingColor, ref levelState);
        }

        #endregion

        #region Pooling

        private static void Set(OverlayHandle handle, ShapeId shapeId, RectTransform2D transform,
            float4 color, ref LevelState levelState)
        {
            levelState.Instances.SetInframe(handle.InframeId, transform);
            levelState.ShapeInstances.SetInframeShape(handle.InframeId, shapeId);
            levelState.ShapeInstances.ColorStates.SetElement(handle.InframeId, 0,
                Color4X4KeyState.GetDefault(color));
        }

        private void Resize(List<OverlayHandle> pool, int count, ShapeId shapeId,
            ref LevelState levelState)
        {
            if (pool.Count > count)
            {
                Release(pool, count, ref levelState);
                return;
            }

            // A fresh overlay's shape, transform and colour are all overwritten by this same tick, so
            // the creation path needs none of them.
            while (pool.Count < count)
            {
                var layer = _layers.Get();
                var objectId = _idPool.Get();

                _builder.AddInframeShape(objectId, ObjectId.Null, true, shapeId, ShapeId.Null,
                    ReflexDebugOverlayMath.BuildMarkerTransform(float2.zero, 0f, layer), float4.zero,
                    ref levelState);

                pool.Add(new OverlayHandle(objectId, layer));
            }
        }

        private void Release(List<OverlayHandle> pool, int keep, ref LevelState levelState)
        {
            for (var i = pool.Count - 1; i >= keep; i--)
            {
                var handle = pool[i];
                _builder.RemoveInframeShape(handle.InframeId, ref levelState);
                _idPool.Return(handle.InframeId);
                _layers.Release(handle.Layer);
                pool.RemoveAt(i);
            }
        }

        private void ReleaseAll(ref LevelState levelState)
        {
            Release(_cells, 0, ref levelState);
            Release(_markers, 0, ref levelState);
        }

        #endregion
    }
}
