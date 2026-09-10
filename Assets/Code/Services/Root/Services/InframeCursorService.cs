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
    // The cursor is a real inframe object in world space, exactly like the avatar - not a UI overlay.
    // That is a design decision, not an implementation detail: it is drawn by the same renderer as the
    // level, so it letterboxes with the level, scales with the camera, sits at a layer relative to
    // level content, and cannot drift away from the thing it is steering the way a screen-space overlay
    // does the moment the camera zooms.
    //
    // It exists only while the leading device is in a cursor mode. A Direction-mode device has no cursor
    // by definition (the cursor coincides with the avatar), and drawing one there would be a dot that
    // never moves independently.
    //
    // It shares the avatar's own (-1, 0) layer band and sits at the BOTTOM of it, under every part of the
    // avatar rather than merely under its root: the cursor is a thing the avatar chases, so a cursor drawn
    // over the player hides the very thing the player is steering, most visibly at spawn where the two
    // coincide. Staying inside that one band is what keeps the pair readable against level content, which
    // is authored in whole layers - content at 0 draws over both, content at -1 behind both. See
    // AvatarInitData's own note: the bottom of that band is reserved here, so no avatar part may sit
    // below CursorBandTop.
    //
    // TWO circles, not one: a single light dot vanishes over light level content, and the level owns the
    // background, so no single colour is readable everywhere. The back circle is the outline and the front
    // one, drawn at CursorFrontScale of it, is the fill - the same trick the avatar's own shadow uses,
    // done with geometry rather than with a shader the shared material does not have.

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

        // The cursor scales with the player because the two are read together: it is the place the avatar
        // is being sent to, and a pointer that keeps one size while the thing it steers grows stops
        // reading as its target and starts reading as level content.
        //
        // Floored rather than scaled straight through, because PlayerEvents.Sizes may legitimately ask
        // for zero - a player scaled to a point is still steered, and a cursor of literally no size is
        // one the player cannot aim with.

        /// <summary>Smallest multiple of the player's size the cursor is drawn at.</summary>
        private const float MinPlayerSizeFactor = 0.25f;

        /// <summary>Bottom of what the avatar itself may occupy - the cursor owns everything below it,
        /// which is what makes the cursor draw behind the WHOLE avatar rather than merely behind its
        /// root (the avatar's lowest part, its move trail, sits exactly here).</summary>
        public const float CursorBandTop = -0.9f;

        /// <summary>The outline, at the very bottom of the band and still strictly above -1, so level
        /// content authored at -1 stays behind it.</summary>
        private const float BackLayer = -0.99f;

        /// <summary>Just above the back circle and still under every avatar part, so the fill covers the
        /// outline without either circle reaching the avatar's own layers.</summary>
        private const float FrontLayer = -0.95f;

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

            // The avatar's arrival and departure reach the cursor here, and deliberately AFTER
            // GetPlayerSizeFactor's floor rather than inside it: that floor exists so a level that
            // scales the player to a point still leaves something aimable, while an avatar that is
            // not there yet should leave nothing at all.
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
