using BHSDK.Models;
using Core.Services;

namespace Core
{
    public class GameData
    {
        public UserSettings Settings { get; set; }
        
        public ResourceContext ResourceContext { get; set; }
        public LevelMeta LevelMeta { get; set; }
        public Level Level { get; set; }
        
        public bool RootEnabled { get; set; }
    }
}