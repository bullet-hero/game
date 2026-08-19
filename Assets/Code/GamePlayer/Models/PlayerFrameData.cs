using BH.SDK.Rules;

namespace BH.GamePlayer.Models
{
    public struct PlayerFrameData
    {
        public bool Visible;
        public bool Controls;
        public bool Collision;

        /// <summary> What the avatar's own scale is multiplied by this frame - the resolved
        /// PlayerEvents.Sizes track. 1 leaves it at whatever size it already was. </summary>
        public float Size;

        /// <summary> What every speed the avatar has is multiplied by this frame - the resolved
        /// PlayerEvents.Speeds track. 1 leaves it moving at its own pace. </summary>
        public float Speed;

        public PlayerFrameData(bool visible, bool controls, bool collision, float size, float speed)
        {
            Visible = visible;
            Controls = controls;
            Collision = collision;
            Size = size;
            Speed = speed;
        }
        
        public const bool DefaultVisible = true;
        public const bool DefaultControls = true;
        public const bool DefaultCollision = true;
        public const float DefaultSize = ValueRules.DefaultPlayerSize;
        public const float DefaultSpeed = ValueRules.DefaultPlayerSpeed;
        
        public static PlayerFrameData Default
            => new(DefaultVisible, DefaultControls, DefaultCollision, DefaultSize, DefaultSpeed);
    }
}