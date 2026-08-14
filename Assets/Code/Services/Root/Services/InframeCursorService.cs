using System;
using BH.Core;
using BH.Core.Services.Pools;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Transforms;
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
    // Its layer sits just BELOW zero, not in the editor's gizmo band: the cursor is a thing the avatar
    // chases, so the avatar has to stay on top of it - a cursor drawn over the player hides the very thing
    // the player is steering, most visibly at spawn where the two coincide. Level content authored at 0 or
    // above still draws over it, which is correct: the cursor is a pointer, not an overlay.

    /// <summary>
    /// Draws the in-world control cursor, following <see cref="ControlService"/>'s resolved target.
    /// </summary>
    public class InframeCursorService : ITickable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly ControlService _controls;
        private readonly LevelStateBuilder _builder;
        private readonly InframeObjectIdPool _idPool;

        private ObjectId _objectId = ObjectId.Null;
        private bool _hasObject;

        /// <summary>Size of the cursor at CursorScale 1, in world units.</summary>
        private const float BaseSize = 0.175f;

        /// <summary>Strictly between -1 and 0, so the avatar (and every object the level authored at 0 or
        /// above) draws over it, while nothing has to be re-layered to make that true.</summary>
        private const float CursorLayer = -0.5f;

        /// <summary>White, slightly transparent - readable over bright and dark level content alike.</summary>
        private static readonly float4 Color = new(1f, 1f, 1f, 0.75f);

        public InframeCursorService(GameData gameData, ControlService controls,
            LevelStateBuilder builder, InframeObjectIdPool idPool)
        {
            _gameData = gameData;
            _controls = controls;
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

            var size = BaseSize * settings.Common.CursorScale;
            var transform = new RectTransform2D(_controls.CursorTarget, CursorLayer, 0f,
                new float2(size, size), new float2(1f, 1f));

            _gameData.LevelState.Instances.SetInframe(_objectId, transform);
        }

        private void Create()
        {
            if (_hasObject) return;

            _objectId = _idPool.Get();
            _builder.AddInframeShape(_objectId, ObjectId.Null, true, ShapeId.Circle,
                RectTransform2D.Zero, Color, ref _gameData.LevelState);

            _hasObject = true;
        }

        private void Destroy()
        {
            if (!_hasObject) return;
            _hasObject = false;

            // Same guard as EditorAvatarService.DestroyIfExists: root teardown can dispose LevelState's
            // native collections before this service's own Dispose runs, and removing against a disposed
            // collection throws instead of being the no-op it should be.
            if (_gameData.LevelState.Initialized)
                _builder.RemoveInframeShape(_objectId, ref _gameData.LevelState);

            _idPool.Return(_objectId);
            _objectId = ObjectId.Null;
        }
    }
}
