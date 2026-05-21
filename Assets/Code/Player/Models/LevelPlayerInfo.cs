namespace BH.Player.Models
{
    public struct LevelPlayerInfo
    {
        public bool Initialized { get; private set; }
        
        public bool UseCheckpoints;
        public bool BotControl;
        
        public int LifeCount;
        public float Speed;

        public bool Immortality => LifeCount == 0;

        public LevelPlayerInfo(bool useCheckpoints, bool botControl, int lifeCount, float speed)
        {
            Initialized = true;
            UseCheckpoints = useCheckpoints;
            BotControl = botControl;
            LifeCount = lifeCount;
            Speed = speed;
        }
        
        public static LevelPlayerInfo CreateDefault() => new(true, false, 3, 1f);
    }
}