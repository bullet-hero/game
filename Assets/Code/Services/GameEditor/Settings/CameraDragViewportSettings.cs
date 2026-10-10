using UnityEngine;

namespace BH.Services.GameEditor.Settings
{
    // What stays here is not a preference: where the camera STARTS, and DefaultSize, the zoom at which every
    // on-screen editor size is stated (gizmos, grid, selection border divide by it), and a pinch epsilon.
    // The pan/zoom gesture and the zoom limits are the author's (UserSettings.GameEditor.Camera).

    /// <summary>
    /// The editor viewport camera's fixed constants: where it starts, and the pinch guard.
    /// </summary>
    [CreateAssetMenu(menuName = "UI/" + nameof(CameraDragViewportSettings),
        fileName = nameof(CameraDragViewportSettings))]
    public class CameraDragViewportSettings : ScriptableObject
    {
        [Header("Settings")] [SerializeField] private float _pinchToZoomEpsilon = 0.001f;
        public float PinchToZoomEpsilon => _pinchToZoomEpsilon;

        [Header("Defaults")] [SerializeField] private Vector2 _defaultPosition = Vector2.zero;
        public Vector2 DefaultPosition => _defaultPosition;

        /// <summary> The zoom every on-screen size in the editor is stated at. </summary>
        [SerializeField] private float _defaultSize = 5f;

        public float DefaultSize => _defaultSize;
    }
}