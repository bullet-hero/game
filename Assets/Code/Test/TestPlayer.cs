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
        
        private LevelInstanceBuilder _levelInstanceBuilder;
        private LevelPlayer _levelPlayer;
        private LevelInstance _levelInstance;

        private void OnEnable()
        {
            _levelInstanceBuilder = new LevelInstanceBuilder();

            var level = CreateLevelInstance();
            _levelInstance = _levelInstanceBuilder.Build(level);
            _levelPlayer = new LevelPlayer(_levelInstance, settings);
        }
        private void OnDisable()
        {
            _levelInstanceBuilder.Release(_levelInstance);
            _levelPlayer.Dispose();
            _levelPlayer = null;
        }
        private void Update()
        {
            if (timeCounter >= 0f) _levelPlayer.Simulate(timeCounter, play);
            if (play) timeCounter += Time.deltaTime;
            frameCounter = timeCounter < 0f ? 0 : FrameUtils.ToFrame(timeCounter, _levelInstance.Framerate);
        }

        private Level CreateLevelInstance()
        {
            var textureObject1 = new TextureObject
            {
                ObjectId = 1, ParentObjectId = 0, StartFrame = 30, EndFrame = 120,
                TextureIndex = 27,
            };
            textureObject1.Pos.Add(new Pos(30, EaseType.Linear, new Vector2Value(0, 0), Anchor.Undefined));
            textureObject1.Pos.Add(new Pos(120, EaseType.Linear, new Vector2Value(1, 1), Anchor.Undefined));
            textureObject1.Clr.Add(new Clr(30, EaseType.Linear, new ColorValue(1f, 1f, 0f, 1f)));
            textureObject1.Clr.Add(new Clr(120, EaseType.Linear, new ColorValue(1f, 0f, 0f, 1f)));
            
            var textureObject2 = new TextureObject
            {
                ObjectId = 2, ParentObjectId = 1, StartFrame = 60, EndFrame = 90,
                TextureIndex = 0,
            };
            textureObject2.Pos.Add(new Pos(60, EaseType.Linear, new Vector2Value(1, 0), Anchor.Undefined));
            textureObject2.Pos.Add(new Pos(90, EaseType.Linear, new Vector2Value(1, 0), Anchor.Undefined));
            textureObject2.Sca.Add(new Sca(75, EaseType.Linear, new Vector2Value(0.5f, 0.5f)));
            
            var level = new Level();
            level.Game.Objects.Add(textureObject2);
            level.Game.Objects.Add(textureObject1);
            
            return level;
        }
    }
}