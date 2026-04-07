using BH.Player;
using BH.Shared.Utils;
using BHSDK.Models;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using BHSDK.Models.Objects;
using BHSDK.Models.Values;
using Core;
using Core.Models;
using NaughtyAttributes;
using UnityEngine;

namespace Test
{
    public class TestPlayer : MonoBehaviour
    {
        public bool play = true;
        public float timeCounter;
        [ReadOnly] public int frameCounter;
        [Header("Properties")]
        public LevelPlayerSettings settings;
        
        private InstanceIdManager _instanceIdManager;
        private LevelInstanceBuilder _levelInstanceBuilder;
        private LevelPlayer _levelPlayer;
        private LevelInstance _levelInstance;

        private void OnEnable()
        {
            _instanceIdManager = new InstanceIdManager(settings.MaxInstances);
            _levelInstanceBuilder = new LevelInstanceBuilder(_instanceIdManager);

            var level = CreateLevelInstance();
            _levelInstance = _levelInstanceBuilder.Build(level);
            _levelPlayer = new LevelPlayer(_levelInstance, settings);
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
            frameCounter = FrameUtils.ToFrame(timeCounter, _levelInstance.Framerate);
        }

        private Level CreateLevelInstance()
        {
            var textureObject = new TextureObject { StartFrame = 30, EndFrame = 120, };
            textureObject.Pos.Add(new Pos(30, EaseType.Linear, new Vector2Value(0, 0), Anchor.Undefined));
            textureObject.Pos.Add(new Pos(90, EaseType.Linear, new Vector2Value(2, 1), Anchor.Undefined));
            
            var level = new Level();
            level.Game.Objects.Add(textureObject);
            
            return level;
        }
    }
}