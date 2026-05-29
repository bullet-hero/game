namespace BH.GamePlayer.Models
{
    public readonly struct LevelPlayerInfo
    {
        public readonly bool Initialized;
        
        public readonly bool UseCheckpoints;
        public readonly bool AutoLevel;
        
        public readonly int LifeCount;
        public readonly float Speed;

        public bool Immortality => LifeCount == 0;

        public LevelPlayerInfo(bool useCheckpoints, bool autoLevel, int lifeCount, float speed)
        {
            Initialized = true;
            UseCheckpoints = useCheckpoints;
            AutoLevel = autoLevel;
            LifeCount = lifeCount;
            Speed = speed;
        }
        
        public static LevelPlayerInfo CreateDefault() => new(true, false, 3, 1f);

        public override string ToString()
        {
            return !Initialized ? "Not initialized"
                : $"UseCheckpoints:{UseCheckpoints}, AutoLevel:{AutoLevel}, LifeCount:{LifeCount}, Speed:{Speed}";
        }
    }
}