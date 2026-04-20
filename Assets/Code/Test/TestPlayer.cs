using System.Collections.Generic;
using BH.Player;
using BH.Shared.Utils;
using BHSDK.Models;
using BHSDK.Models.Audio;
using BHSDK.Models.AudioEffects;
using BHSDK.Models.Effects;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Resources;
using BHSDK.Models.Keyframes;
using BHSDK.Models.Objects;
using BHSDK.Models.Resources;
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
        public float speedModifier = 1f;
        [ReadOnly] public int frameCounter;
        [Header("Properties")]
        public LevelPlayerSettings settings;
        
        public LevelStateBuilder LevelInstanceBuilder;
        public LevelPlayer LevelPlayer;
        public LevelState LevelState;

        private async void OnEnable()
        {
            var resourceManager = new ResourceManager();
            var textureRegistry = new TextureRegistry(settings.StateSettings.TextureMaterial,
                settings.StateSettings.TexturePresets.Count);
            LevelInstanceBuilder = new LevelStateBuilder(settings.StateSettings, textureRegistry, resourceManager);

            var level = CreateLevelInstance();
            await LevelInstanceBuilder.LoadResourcesAsync(level);
            LevelInstanceBuilder.Build(level, ref LevelState);
            LevelPlayer = new LevelPlayer(settings, textureRegistry, resourceManager);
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
                var data = new LevelFrameData(timeCounter, play, speedModifier, ref LevelState.Settings);
                LevelPlayer.Simulate(ref LevelState, data);
            }
            if (play) timeCounter += Time.deltaTime * speedModifier;
            frameCounter = timeCounter < 0f ? 0 : FrameUtils.ToFrame(timeCounter, LevelState.Settings.Framerate);
        }

        private Level CreateLevelInstance()
        {
            var textureObject1 = new TextureObject
            {
                ObjectId = 1, ParentObjectId = Object.CameraId, StartFrame = 30, EndFrame = 120,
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
                ObjectId = 3, ParentObjectId = Object.UndefinedId, StartFrame = 60, EndFrame = 90,
                TextureId = 0, Pivot = Alignment.BottomLeft,
            };
            textureObject2.Pos.Add(new Pos(60, EaseType.Linear, new Vector2Value(1, 0), Alignment.MiddleCenter));
            textureObject2.Pos.Add(new Pos(90, EaseType.Linear, new Vector2Value(1, 0), Alignment.MiddleCenter));
            textureObject2.Sca.Add(new Sca(75, EaseType.Linear, new Vector2Value(0.5f, 0.5f)));

            var effectObject1 = new EffectObject
            {
                ObjectId = 4, ParentObjectId = Object.UndefinedId, StartFrame = 60, EndFrame = 600,
                Core = new EffectObjectCore
                {
                    Loop = true,
                    ParticleCount = 25,
                    LifetimeBounds = new Vector2Value(3f, 15f),
                    ParticlePivot = Alignment.Equilateral3Value,
                    HasStopLocalFrame = true,
                    StopLocalFrame = 300,
                    ParticleTextureId = 1,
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
                EffectScale = new EffectScaleValue(new Vector2Value(5f, 5f)),
            };
            effectObject1.Pos.Add(new Pos(60, EaseType.Constant, new Vector2Value(2f, 0f), Alignment.MiddleCenter));
            effectObject1.Pos.Add(new Pos(600, EaseType.Linear, new Vector2Value(3f, 2f), Alignment.MiddleCenter));
            ((EffectColorGradientOverLife)effectObject1.EffectColor).Gradient.ColorKeys[0].ColorHDR = new ColorValue(Color.red);
            ((EffectColorGradientOverLife)effectObject1.EffectColor).Gradient.ColorKeys[1].ColorHDR = new ColorValue(Color.blue);

            var track1 = new LevelTrack
            {
                AudioId = 1, Author = "Toby Fox", Title = "Spider Dance",
                StartFrame = 0, EndFrame = 10000, OffsetLocalTime = 0f,
                Sources = new List<AudioResourceKey>
                {
                    new(ResourceUriType.RelativePath, "TestResources/Spider Dance.mp3")
                },
                Effects = new LevelTrackEffects
                {
                    Volume = new List<Flt>
                    {
                        new(0, EaseType.Linear, new FloatValue(1f)),
                    },
                    Active = true,
                    PitchShifter = new AudioPitchShifter
                    {
                        Pitch = 1.25f,
                    },
                },
            };
            var track2 = new LevelTrack
            {
                AudioId = 2, Author = "amogus", Title = "amogus",
                StartFrame = 500, EndFrame = 1000, OffsetLocalTime = 0f,
                Sources = new List<AudioResourceKey>
                {
                    new(ResourceUriType.RelativePath, "TestResources/amogus.wav"),
                },
                Effects = new LevelTrackEffects
                {
                    Volume = new List<Flt>
                    {
                        new(500, EaseType.Linear, new FloatValue(1f)),
                    },
                    Active = false,
                },
            };
            var track3 = new LevelTrack
            {
                AudioId = 3, Author = "sugoma", Title = "sugoma",
                StartFrame = 580, EndFrame = 800, OffsetLocalTime = 0f,
                Sources = new List<AudioResourceKey>
                {
                    new(ResourceUriType.RelativePath, "TestResources/sugoma.wav"),
                },
                Effects = new LevelTrackEffects
                {
                    Volume = new List<Flt>
                    {
                        new(550, EaseType.Linear, new FloatValue(1f)),
                    },
                    Active = false,
                },
            };
            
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
            
            level.Audio.Tracks.Add(track1);
            level.Audio.Tracks.Add(track2);
            level.Audio.Tracks.Add(track3);
            
            return level;
        }
    }
}