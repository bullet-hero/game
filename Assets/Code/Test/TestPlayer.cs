using BH.Player;
using BHSDK.Models;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using BHSDK.Models.Objects;
using BHSDK.Models.Values;
using Core;
using Core.Instances;
using Core.Models;
using UnityEngine;

namespace Test
{
    public class TestPlayer : MonoBehaviour
    {
        public bool play = true;
        public float timeCounter;
        [Header("Properties")]
        public int maxInstances = 10000;
        
        private InstanceManager _instanceManager;
        private LevelInstanceBuilder _levelInstanceBuilder;
        private LevelPlayer _levelPlayer;
        private LevelInstance _levelInstance;

        private void OnEnable()
        {
            _instanceManager = new InstanceManager(maxInstances);
            _levelInstanceBuilder = new LevelInstanceBuilder(_instanceManager);

            var level = CreateLevelInstance();
            _levelInstance = _levelInstanceBuilder.Build(level);
            _levelPlayer = new LevelPlayer(_levelInstance, maxInstances);
        }
        private void OnDisable()
        {
            _levelInstance.Dispose();
            _levelPlayer.Dispose();
            _levelPlayer = null;
        }
        private void Update()
        {
            _levelPlayer.Simulate(timeCounter, play);
            if (play) timeCounter += Time.deltaTime;
        }

        private Level CreateLevelInstance()
        {
            var textureObject = new TextureObject { StartFrame = 30, EndFrame = 120, };
            textureObject.Pos.Add(new Pos(30, EaseType.Linear, new Vector2Value(0, 0), Anchor.Center_Middle));
            textureObject.Pos.Add(new Pos(90, EaseType.Linear, new Vector2Value(2, 1), Anchor.Center_Middle));
            
            var level = new Level();
            level.Game.Objects.Add(textureObject);
            
            return level;
        }
    }
}