using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.SettingGroups.Controls;
using BH.SDK.Transforms;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

using MouseButton = BH.SDK.Models.Enums.Controls.MouseButton;

namespace BH.Services.Shared.Controls
{
    // Everything a driver may read, once per Sample call: no GameData, no LevelPlayer, no scope service, so
    // the game and the editor preview share the drivers and a driver is testable with a struct.

    /// <summary>
    /// The per-frame world an <see cref="IControlDriver"/> samples against.
    /// </summary>
    public readonly struct ControlContextData
    {
        /// <summary>The whole authored control tree; a driver reads its own group out of it.</summary>
        public readonly ControlsSettings Settings;

        /// <summary>The camera the cursor lives inside, in world units.</summary>
        public readonly RectTransform2D CameraRect;

        /// <summary>Where the avatar is right now, in world units - the fallback origin for a cursor
        /// that has just been created or recentred.</summary>
        public readonly float2 AvatarPosition;

        /// <summary>Where the cursor was left last frame, in world units.</summary>
        public readonly float2 CursorTarget;

        public readonly float DeltaTime;

        /// <summary>The rendering camera, for screen-to-world mapping. May be null in a scene that has
        /// none, and a driver needing it reports itself as not present instead of throwing.</summary>
        public readonly Camera Camera;

        /// <summary>The active panel, whose resolution a pointer position is expressed in.</summary>
        public readonly PanelSettings Panel;

        /// <summary>The element the game is played through, for asking whether a pointer is on it or on
        /// the UI covering it. Null on a screen with no live document, which reads as "nothing is in the
        /// way" - see <see cref="ControlPointerGuard"/>.</summary>
        public readonly VisualElement UiSurface;

        /// <summary>Keys the current screen has taken for itself - a driver must read them as unpressed,
        /// whatever the player bound them to. See ControlService.ClaimKeys.</summary>
        public readonly KeyBindingMask ClaimedKeys;

        /// <summary>The button steering must hold on this screen instead of the authored one, or null
        /// when the authored one is free. See ControlService.OverrideHoldButton.</summary>
        public readonly MouseButton? HoldButtonOverride;

        /// <summary>Whether the avatar takes no control this frame (the level switched it off or hid
        /// it). A driver then steers nothing, and a press that BEGINS now stays dead until released.</summary>
        public readonly bool SteeringBlocked;

        public ControlContextData(ControlsSettings settings, in RectTransform2D cameraRect,
            float2 avatarPosition, float2 cursorTarget, float deltaTime, Camera camera,
            PanelSettings panel, VisualElement uiSurface = null, KeyBindingMask claimedKeys = default,
            MouseButton? holdButtonOverride = null, bool steeringBlocked = false)
        {
            Settings = settings;
            CameraRect = cameraRect;
            AvatarPosition = avatarPosition;
            CursorTarget = cursorTarget;
            DeltaTime = deltaTime;
            Camera = camera;
            Panel = panel;
            UiSurface = uiSurface;
            ClaimedKeys = claimedKeys;
            HoldButtonOverride = holdButtonOverride;
            SteeringBlocked = steeringBlocked;
        }

        /// <summary>Whether a screen position can be mapped into the world at all this frame.</summary>
        public bool HasScreenMapping => Camera != null && Panel != null;

        /// <summary>Whether a pointer at this screen position is over a control the player is operating
        /// - a button, a field, a list - rather than over the game. See <see cref="ControlPointerGuard"/>.</summary>
        public bool IsOverUi(float2 screenPixels) => ControlPointerGuard.IsOverUi(UiSurface, screenPixels);
    }
}
