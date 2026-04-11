using BH.Player;
using BH.Shared.Utils;
using BHSDK.Models;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using BHSDK.Models.Objects;
using BHSDK.Models.Values;
using Core;
using NaughtyAttributes;
using UnityEngine;
using Object = BHSDK.Models.Base.Object;

namespace Test
{
    public class TestPlayer : MonoBehaviour
    {
        public bool play = true;
        public float timeCounter;
        [ReadOnly] public int frameCounter;
        [Header("Properties")]
        public LevelPlayerSettings settings;
        
        public LevelPlayer LevelPlayer;
        public LevelInstance LevelInstance;

        private void OnEnable()
        {
            var levelInstanceBuilder = new LevelInstanceBuilder();

            var level = CreateLevelInstance();
            LevelInstance = levelInstanceBuilder.Build(level);
            LevelPlayer = new LevelPlayer(LevelInstance, settings);
        }
        private void OnDisable()
        {
            LevelInstance.Dispose();
            LevelPlayer.Dispose();
            LevelPlayer = null;
        }
        private void Update()
        {
            if (timeCounter >= 0f) LevelPlayer.Simulate(timeCounter, play);
            if (play) timeCounter += Time.deltaTime;
            frameCounter = timeCounter < 0f ? 0 : FrameUtils.ToFrame(timeCounter, LevelInstance.Framerate);
        }

        private Level CreateLevelInstance()
        {
            var textureObject1 = new TextureObject
            {
                ObjectId = 1, ParentObjectId = Object.CameraObjectId, StartFrame = 30, EndFrame = 120,
                TextureIndex = 27, Pivot = Alignment.BottomLeft, Name = "TexObj1",
            };
            textureObject1.Pos.Add(new Pos(30, EaseType.Linear, new Vector2Value(0, 0), Alignment.MiddleLeft));
            textureObject1.Pos.Add(new Pos(120, EaseType.Linear, new Vector2Value(1, 1), Alignment.MiddleCenter));
            textureObject1.Clr.Add(new Clr(30, EaseType.Linear, new ColorValue(1f, 1f, 0f, 1f)));
            textureObject1.Clr.Add(new Clr(120, EaseType.Linear, new ColorValue(1f, 0f, 0f, 1f)));
            
            var textureObject2 = new TextureObject
            {
                ObjectId = 2, ParentObjectId = 1, StartFrame = 60, EndFrame = 90,
                TextureIndex = 0, Pivot = Alignment.BottomLeft, Name = "TexObj2",
            };
            textureObject2.Pos.Add(new Pos(60, EaseType.Linear, new Vector2Value(1, 0), Alignment.MiddleCenter));
            textureObject2.Pos.Add(new Pos(90, EaseType.Linear, new Vector2Value(1, 0), Alignment.MiddleCenter));
            textureObject2.Sca.Add(new Sca(75, EaseType.Linear, new Vector2Value(0.5f, 0.5f)));
            
            var textureObject3 = new TextureObject
            {
                ObjectId = 3, ParentObjectId = Object.UndefinedObjectId, StartFrame = 60, EndFrame = 90,
                TextureIndex = 0, Pivot = Alignment.BottomLeft,
            };
            textureObject2.Pos.Add(new Pos(60, EaseType.Linear, new Vector2Value(1, 0), Alignment.MiddleCenter));
            textureObject2.Pos.Add(new Pos(90, EaseType.Linear, new Vector2Value(1, 0), Alignment.MiddleCenter));
            textureObject2.Sca.Add(new Sca(75, EaseType.Linear, new Vector2Value(0.5f, 0.5f)));
            
            var level = new Level();
            level.Game.Objects.Add(textureObject2);
            level.Game.Objects.Add(textureObject3);
            level.Game.Objects.Add(textureObject1);
            
            level.Game.CameraEvents.Zoom.Add(new Zoom(0, EaseType.Linear, new FloatValue(1f)));
            level.Game.CameraEvents.Zoom.Add(new Zoom(90, EaseType.Linear, new FloatValue(0.5f)));
            level.Game.CameraEvents.Shake.Add(new Shake(0, EaseType.Linear, 0f, 1f));
            level.Game.CameraEvents.Shake.Add(new Shake(120, EaseType.Constant, 1f, 100f));
            level.Game.CameraEvents.Shake.Add(new Shake(180, EaseType.Constant, 0f, 1f));
            
            return level;
        }
    }
}