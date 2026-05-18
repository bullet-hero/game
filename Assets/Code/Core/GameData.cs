using BHSDK.Models;

namespace Core
{
    public class GameData
    {
        public UserSettings Settings { get; set; }
        public Level Level { get; set; }
        
        public bool RootEnabled { get; set; }
    }
}