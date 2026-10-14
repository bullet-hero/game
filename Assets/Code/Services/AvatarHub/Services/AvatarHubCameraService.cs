using System;
using BH.Core.Utils;
using Unity.Mathematics;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.AvatarHub.Services
{
    // Only the Unity camera moves: the hub clamps its avatar itself (HalfArea), so the level camera that
    // ClampToCameraView reads is never consulted and stays at the default.

    /// <summary> Frames the Avatar Hub: closer than the default view, with the world origin in the middle
    /// of the space the panel leaves free. </summary>
    public class AvatarHubCameraService : IStartable, ITickable, IDisposable
    {
        /// <summary> The view's height against the default camera's. </summary>
        public const float ZoomScale = 0.3f;

        /// <summary> How much of the free space the avatar may roam, so it never touches the panel. </summary>
        public const float RoamShare = 0.8f;

        private readonly Camera _camera;
        private readonly AvatarHubAvatarService _avatar;

        private Rect _free = new(0f, 0f, 1f, 1f);
        private float _aspect;
        private bool _dirty = true;

        public AvatarHubCameraService(Camera camera, AvatarHubAvatarService avatar)
        {
            _camera = camera;
            _avatar = avatar;
        }

        /// <summary> The part of the screen nothing covers, as fractions of it, y from the top. </summary>
        public void SetFreeArea(Rect normalized)
        {
            if (normalized.width <= 0f || normalized.height <= 0f || normalized == _free) return;
            _free = normalized;
            _dirty = true;
        }

        public void Start() => Apply();

        public void Tick()
        {
            if (_dirty || !Mathf.Approximately(_aspect, CameraMath.GetRealAspect())) Apply();
        }

        public void Dispose() => CameraMath.DefaultCameraTransform.ApplyTo(_camera);

        private void Apply()
        {
            _dirty = false;
            _aspect = CameraMath.GetRealAspect();

            var view = CameraMath.DefaultCameraTransform;
            view.size *= ZoomScale;

            var freeCentre = new float2((_free.center.x - 0.5f) * view.size.x, (0.5f - _free.center.y) * view.size.y);
            view.position -= freeCentre;
            view.ApplyTo(_camera);

            _avatar.HalfArea = new float2(_free.width * view.size.x, _free.height * view.size.y) * (0.5f * RoamShare);
        }
    }
}
