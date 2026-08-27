using BH.Shared.Transforms;

namespace BH.GamePlayer.Bots.Warm.Models
{
    // WHAT A BUILT FRAME IS WORTH KEEPING once its clearance grid has been rasterized out of it. The
    // frame state itself is every per-frame buffer at the level's own capacity, so keeping thousands
    // of them is out of the question - the whole design is one scratch state reused and a grid per
    // slot. These five numbers are what the plan still needs afterwards and cannot recompute:
    //
    //   Camera         - a cell index means a different world point in every slot, so the plan cannot
    //                    turn its own answer back into a position without this.
    //   PlayerSize     - the avatar's own radius that frame, which is what the sampling margin and
    //   PlayerSpeed      the exact verification are measured against, and how far one slot reaches.
    //   PlayerVisible  - a hidden avatar has no radius and cannot be hit at all.
    //   ControlsEnabled- a level may take control away, and a plan that keeps steering through that
    //                    stretch is planning a move the avatar will not make.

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
