using System;
using BH.Core;
using BH.Core.Services.Pools;
using BH.GamePlayer;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.SDK.Transforms;
using Unity.Mathematics;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // A real inframe object in world space, not a UI overlay: it letterboxes and scales with the level.
    // Exists only while the leading device is in a cursor mode, at the BOTTOM of the avatar's (0, 1) layer
    // band (AvatarInitData). Two circles - outline behind, fill at CursorFrontScale: no colour fits all.

    /// <summary>
    /// Draws the in-world control cursor, following <see cref="ControlService"/>'s resolved target.
    /// </summary>
    public class InframeCursorService : ITickable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly ControlService _controls;
        private readonly LevelPlayer _player;
        private readonly LevelStateBuilder _builder;
        private readonly InframeObjectIdPool _idPool;

        private ObjectId _backId = ObjectId.Null;
        private ObjectId _frontId = ObjectId.Null;
        private bool _hasObjects;

        /// <summary>Size of the cursor at CursorScale 1 and player size 1, in world units.</summary>
        private const float BaseSize = 0.2625f;

        /// <summary>How much of the back circle the front one covers - the rest of it reads as the
        /// outline.</summary>
        private const float CursorFrontScale = 0.7f;

        // Floored, not scaled straight through: PlayerEvents.Sizes may ask for zero, and a cursor of no
        // size cannot be aimed with.

        /// <summary>Smallest multiple of the player's size the cursor is drawn at.</summary>
        private const float MinPlayerSizeFactor = 0.25f;

        /// <summary>Bottom of what the avatar itself may occupy - the cursor owns everything below it,
        /// which is what makes the cursor draw behind the WHOLE avatar rather than merely behind its
        /// root (the avatar's lowest part, its move trail, sits exactly here).</summary>
        public const float CursorBandTop = 0.1f;

        /// <summary>The outline, at the very bottom of the band and still strictly above 0, so level
        /// content authored at 0 stays behind it.</summary>
        private const float BackLayer = 0.01f;

        /// <summary>Just above the back circle and still under every avatar part, so the fill covers the
        /// outline without either circle reaching the avatar's own layers.</summary>
        private const float FrontLayer = 0.05f;

        /// <summary>The outline. Black, matching the front circle's own transparency so the pair reads as
        /// one object rather than as a dot with a halo.</summary>
        private static readonly float4 BackColor = new(0f, 0f, 0f, 0.75f);

        /// <summary>The fill. White, slightly transparent - readable over bright and dark level content
        /// alike now that it always has an outline behind it.</summary>
        private static readonly float4 FrontColor = new(1f, 1f, 1f, 0.75f);

        public InframeCursorService(GameData gameData, ControlService controls, LevelPlayer player,
            LevelStateBuilder builder, InframeObjectIdPool idPool)
        {
            _gameData = gameData;
            _controls = controls;
            _player = player;
            _builder = builder;
            _idPool = idPool;
        }

        public void Dispose() => Destroy();

        public void Tick()
        {
            if (!_gameData.RootEnabled || !_gameData.LevelState.Initialized)
            {
                Destroy();
                return;
            }

            var settings = _gameData.Settings?.Controls;
            var visible = settings != null && settings.Common.CursorVisible && _controls.HasCursor;

            if (!visible)
            {
                Destroy();
                return;
            }

            Create();

            // Applied AFTER the floor on purpose: an avatar that is not there yet leaves nothing at all.
            var size = BaseSize * settings.Common.CursorScale * GetPlayerSizeFactor()
                       * _gameData.AvatarPresence;

            if (size <= 0f)
            {
                Destroy();
                return;
            }

            var target = _controls.CursorTarget;

            _gameData.LevelState.Instances.SetInframe(_backId, Transform(target, size, BackLayer));
            _gameData.LevelState.Instances.SetInframe(_frontId,
                Transform(target, size * CursorFrontScale, FrontLayer));
        }

        private static RectTransform2D Transform(float2 target, float size, float layer)
            => new(target, layer, 0f, new float2(size, size), new float2(1f, 1f));

        private float GetPlayerSizeFactor()
        {
            var frameState = _player.LevelFrameState;
            if (!frameState.FramePlayerData.IsCreated) return ValueRules.DefaultPlayerSize;

            return math.max(MinPlayerSizeFactor, frameState.FramePlayerData.Value.Size);
        }

        private void Create()
        {
            if (_hasObjects) return;

            _backId = _idPool.Get();
            _frontId = _idPool.Get();

            _builder.AddInframeShape(_backId, ObjectId.Null, true, ShapeId.Circle.Fill, ShapeId.Null,
                RectTransform2D.Zero, BackColor, ref _gameData.LevelState);
            _builder.AddInframeShape(_frontId, ObjectId.Null, true, ShapeId.Circle.Fill, ShapeId.Null,
                RectTransform2D.Zero, FrontColor, ref _gameData.LevelState);

            _hasObjects = true;
        }

        private void Destroy()
        {
            if (!_hasObjects) return;
            _hasObjects = false;

            // Same guard as EditorAvatarService.DestroyIfExists: root teardown can dispose LevelState's
            // native collections before this service's own Dispose runs, and removing against a disposed
            // collection throws instead of being the no-op it should be.
            if (_gameData.LevelState.Initialized)
            {
                _builder.RemoveInframeShape(_backId, ref _gameData.LevelState);
                _builder.RemoveInframeShape(_frontId, ref _gameData.LevelState);
            }

            _idPool.Return(_backId);
            _idPool.Return(_frontId);
            _backId = ObjectId.Null;
            _frontId = ObjectId.Null;
        }
    }
}