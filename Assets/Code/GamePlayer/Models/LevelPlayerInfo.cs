namespace BH.GamePlayer.Models
{
    public enum LaunchSource : byte
    {
        Unknown = 0,
        Menu = 1,
        Editor = 2,
    }
    
    public readonly struct LevelPlayerInfo
    {
        public readonly bool Initialized;
        
        public readonly bool UseCheckpoints;
        public readonly bool AutoLevel;

        public readonly int LifeCount;
        public readonly float Speed;

        public readonly LaunchSource LaunchSource;

        public bool Immortality => LifeCount == 0;

        public LevelPlayerInfo(bool useCheckpoints, bool autoLevel, int lifeCount, float speed,
            LaunchSource launchSource = LaunchSource.Unknown)
        {
            Initialized = true;
            UseCheckpoints = useCheckpoints;
            AutoLevel = autoLevel;
            LifeCount = lifeCount;
            Speed = speed;
            LaunchSource = launchSource;
        }

        public static LevelPlayerInfo Default => new(true, false, 3, 1f, LaunchSource.Unknown);

        public override string ToString()
        {
            return !Initialized ? "Not initialized"
                : $"UseCheckpoints:{UseCheckpoints}, AutoLevel:{AutoLevel}, LifeCount:{LifeCount}, Speed:{Speed}, LaunchSource:{LaunchSource}";
        }
    }
}