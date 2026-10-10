using BH.SDK.Transforms;

namespace BH.GamePlayer.Bots.Warm.Models
{
    // What a built frame is worth keeping once its grid is rasterized (the frame state is far too big to
    // keep per slot): camera, avatar size and speed, visibility, and whether the level lets anything
    // steer. Why each: WARM_BOT.md section 3.

    /// <summary> What one planning slot kept from the frame it was built out of. </summary>
    public readonly struct WarmSlot
    {
        /// <summary> The camera this slot's grid is addressed in. </summary>
        public readonly RectTransform2D Camera;

        /// <summary> The level's Player Size track at this frame. </summary>
        public readonly float PlayerSize;

        /// <summary> The level's Player Speed track at this frame. </summary>
        public readonly float PlayerSpeed;

        /// <summary> Whether the avatar is drawn - and therefore hittable - at this frame. </summary>
        public readonly bool PlayerVisible;

        /// <summary> Whether the level lets anything steer at this frame. </summary>
        public readonly bool ControlsEnabled;

        public WarmSlot(in RectTransform2D camera, float playerSize, float playerSpeed,
            bool playerVisible, bool controlsEnabled)
        {
            Camera = camera;
            PlayerSize = playerSize;
            PlayerSpeed = playerSpeed;
            PlayerVisible = playerVisible;
            ControlsEnabled = controlsEnabled;
        }
    }
}
