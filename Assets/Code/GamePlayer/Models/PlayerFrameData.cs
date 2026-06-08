namespace BH.GamePlayer.Models
{
    public struct PlayerFrameData
    {
        public bool Visible;
        public bool Controls;
        public bool Collision;
        public float Radius;

        public PlayerFrameData(bool visible, bool controls, bool collision)
        {
            Visible = visible;
            Controls = controls;
            Collision = collision;
            Radius = DefaultRadius; // TODO add to model list for parameter "Player Size"
        }
        
        public const bool DefaultVisible = true;
        public const bool DefaultControls = true;
        public const bool DefaultCollision = true;
        public const float DefaultRadius = 1f;
        
        public static PlayerFrameData Default => new(DefaultVisible, DefaultControls, DefaultCollision);
    }
}