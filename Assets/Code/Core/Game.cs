using BHSDK.Models;
using UnityEngine;

namespace Core
{
    public class Game
    {
        public UserSettings Settings { get; set; }
        public Level Level { get; set; }
        
        public bool RootEnabled { get; set; }
    }
}