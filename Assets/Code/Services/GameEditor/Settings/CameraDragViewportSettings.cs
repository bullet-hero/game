using UnityEngine;

namespace BH.Services.GameEditor.Settings
{
    // What is left here after the pan/zoom GESTURE moved to the author's own settings
    // (UserSettings.GameEditor.Camera - see docs/issues/EDITOR_SETTINGS_HISTORY.md) is everything
    // that is not a preference at all:
    //
    // - Where the camera STARTS. A level opens framed the same way for everyone, and DefaultSize is
    //   load-bearing beyond that: it is the zoom at which every on-screen size in the editor is
    //   stated, so three services divide the live orthographic size by it to keep gizmo handles,
    //   grid lines and selection borders a constant size on screen. Moving it moves all of them.
    // - The epsilon below which two fingers count as not having pinched at all. That is a floating
    //   point guard against dividing by a distance of zero, not a sensitivity.
    //
    // The zoom LIMITS used to be here too and were the clearer half of a bug: UserSettings carried
    // its own CameraMinSize/MaxSize, the settings screen wrote them, and this asset is what the
    // camera actually clamped against - so the two sliders moved nothing. One owner now.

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