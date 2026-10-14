using BH.Services.Shared.Avatars;
using Unity.Mathematics;

namespace BH.Services.AvatarHub.Views
{
    // Read off the avatar's own settings, so an icon's eyes and hands sit where the avatar puts them; the
    // right ones mirror the left. The hands are the resting pose, the avatar's first frame.

    /// <summary> Where a skin icon draws the eyes and hands, in the body's units, and how far it shrinks the
    /// whole drawing so the hands fit inside the icon. </summary>
    public readonly struct AvatarPreviewFace
    {
        /// <summary> How much of the icon the drawing takes once the hands may stick out. </summary>
        public const float DefaultFit = 0.72f;

        public readonly float2 EyeCentre;
        public readonly float2 EyeSize;
        public readonly float2 HandCentre;
        public readonly float HandSize;
        public readonly float HandAngle;
        public readonly float Fit;

        public AvatarPreviewFace(float2 eyeCentre, float2 eyeSize, float2 handCentre, float handSize,
            float handAngle, float fit)
        {
            EyeCentre = eyeCentre;
            EyeSize = eyeSize;
            HandCentre = handCentre;
            HandSize = handSize;
            HandAngle = handAngle;
            Fit = fit;
        }

        /// <summary> The right eye and hand as <paramref name="settings"/> place them. </summary>
        public static AvatarPreviewFace From(AvatarSettings settings)
        {
            var init = settings.InitData;
            var run = settings.DefaultRunData;
            var eyeContainer = init.rightEyeContainerTransform;
            var eye = init.rightEyeTransform;

            return new AvatarPreviewFace(
                init.eyesContainerTransform.position + eyeContainer.position,
                eye.size * eye.scale * eyeContainer.scale,
                run.rightHandPosition,
                run.rightHandScale * init.rightHandTransform.size.x,
                run.rightHandAngle,
                DefaultFit);
        }
    }
}
