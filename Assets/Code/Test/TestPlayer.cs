using System.Collections.Generic;
using BH.Player;
using BH.Shared.Utils;
using BHSDK.Models;
using BHSDK.Models.Components;
using BHSDK.Models.Effects;
using BHSDK.Models.Enum;
using BHSDK.Models.Objects;
using BHSDK.Models.Values;
using Core;
using Core.Services;
using NaughtyAttributes;
using Unity.Mathematics;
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
        
        public LevelStateBuilder LevelInstanceBuilder;
        public LevelPlayer LevelPlayer;
        public LevelState LevelState;

        private void OnEnable()
        {
            var textureRegistry = new TextureRegistry(settings.StateSettings.TextureMaterial,
                settings.StateSettings.TexturePresets.Count);
            LevelInstanceBuilder = new LevelStateBuilder(settings.StateSettings, textureRegistry);

            var level = CreateLevelInstance();
            LevelInstanceBuilder.Build(level, ref LevelState);
            LevelPlayer = new LevelPlayer(settings, textureRegistry);
        }
        private void OnDisable()
        {
            LevelInstanceBuilder.Dispose();
            LevelState.Dispose();
            LevelPlayer.Dispose();
            LevelPlayer = null;
        }
        private void Update()
        {
            if (timeCounter >= 0f)
            {
                var data = new LevelFrameData(timeCounter, play, ref LevelState.Settings);
                LevelPlayer.Simulate(ref LevelState, data);
            }
            if (play) timeCounter += Time.deltaTime;
            frameCounter = timeCounter < 0f ? 0 : FrameUtils.ToFrame(timeCounter, LevelState.Settings.Framerate);
        }

        private Level CreateLevelInstance()
        {
            var textureObject1 = new TextureObject
            {
                ObjectId = 1, ParentObjectId = Object.CameraObjectId, StartFrame = 30, EndFrame = 120,
                TextureId = 27, Pivot = Alignment.BottomLeft, Name = "TexObj1",
            };
            textureObject1.Pos.Add(new Pos(30, EaseType.Linear, new Vector2Value(0, 0), Alignment.MiddleLeft));
            textureObject1.Pos.Add(new Pos(120, EaseType.Linear, new Vector2Value(1, 1), Alignment.MiddleCenter));
            textureObject1.Clr.Add(new Clr(30, EaseType.Linear, new ColorValue(1f, 1f, 0f, 1f)));
            textureObject1.Clr.Add(new Clr(120, EaseType.Linear, new ColorValue(1f, 0f, 0f, 1f)));
            
            var textureObject2 = new TextureObject
            {
                ObjectId = 2, ParentObjectId = 1, StartFrame = 60, EndFrame = 90,
                TextureId = 0, Pivot = Alignment.BottomLeft, Name = "TexObj2",
            };
            textureObject2.Pos.Add(new Pos(60, EaseType.Linear, new Vector2Value(1, 0), Alignment.MiddleCenter));
            textureObject2.Pos.Add(new Pos(90, EaseType.Linear, new Vector2Value(1, 0), Alignment.MiddleCenter));
            textureObject2.Sca.Add(new Sca(75, EaseType.Linear, new Vector2Value(0.5f, 0.5f)));
            
            var textureObject3 = new TextureObject
            {
                ObjectId = 3, ParentObjectId = Object.UndefinedObjectId, StartFrame = 60, EndFrame = 90,
                TextureId = 0, Pivot = Alignment.BottomLeft,
            };
            textureObject2.Pos.Add(new Pos(60, EaseType.Linear, new Vector2Value(1, 0), Alignment.MiddleCenter));
            textureObject2.Pos.Add(new Pos(90, EaseType.Linear, new Vector2Value(1, 0), Alignment.MiddleCenter));
            textureObject2.Sca.Add(new Sca(75, EaseType.Linear, new Vector2Value(0.5f, 0.5f)));

            var effectObject1 = new EffectObject
            {
                ObjectId = 4, ParentObjectId = Object.UndefinedObjectId, StartFrame = 60, EndFrame = 600,
                Core = new EffectObjectCore
                {
                    Loop = true,
                    ParticleCount = 100,
                    LifetimeBounds = new Vector2Value(3f, 15f),
                    ParticlePivot = new Vector2Value(0f, 0.5f),
                    HasStopLocalFrame = true,
                    StopLocalFrame = 300,
                },
                Forces = new EffectObjectForces
                {
                    StartGravityMin = new FloatValue(0f),
                    StartGravityMax = new FloatValue(0.12f),
                    StartVelocityMin = new Vector2Value(-0.3f, 0f),
                    StartVelocityMax = new Vector2Value(-3f, 0f),
                    StartAngularVelocityMin = new FloatValue(500f),
                    StartAngularVelocityMax = new FloatValue(1000f),
                    OrbitalVelocity = new Vector3Value(1f, 1f, 0f),
                },
                EffectColor = new EffectColorGradientOverLife(),
                EffectShape = new EffectShapeCircle(1f, 0f, math.PI2,
                    new EffectShapeSpreadLoop(0f, 1f)),
                EffectScale = new EffectScaleCurvesOverLife(
                    AnimationCurve.Linear(0f, 2f, 1f, 0f),
                    AnimationCurve.Linear(0f, 2f, 1f, 0f)),
            };
            effectObject1.Pos.Add(new Pos(60, EaseType.Constant, new Vector2Value(2f, 0f), Alignment.MiddleCenter));
            effectObject1.Pos.Add(new Pos(600, EaseType.Linear, new Vector2Value(3f, 2f), Alignment.MiddleCenter));
            ((EffectColorGradientOverLife)effectObject1.EffectColor).Gradient.ColorKeys[0].ColorHDR = new ColorValue(Color.red);
            ((EffectColorGradientOverLife)effectObject1.EffectColor).Gradient.ColorKeys[1].ColorHDR = new ColorValue(Color.blue);
            
            var level = new Level();
            level.Game.Objects.Add(textureObject2);
            level.Game.Objects.Add(textureObject3);
            level.Game.Objects.Add(effectObject1);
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