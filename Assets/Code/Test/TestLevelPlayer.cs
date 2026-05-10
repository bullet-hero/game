using System;
using System.Collections.Generic;
using System.Diagnostics;
using BH.Player;
using BH.Shared.Logging;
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
using BHSDK.Models.Values.Vectors;
using BHSDK.Rules;
using BHSDK.Utils;
using Core;
using Core.Services;
using NaughtyAttributes;
using Unity.Mathematics;
using UnityEngine;
using FrameUtils = BH.Shared.Utils.FrameUtils;
using Object = BHSDK.Models.Objects.Object;

namespace Test
{
    public class TestLevelPlayer : MonoBehaviour
    {
        public bool play = true;
        public float timeCounter;
        public float speedModifier = 1f;
        [ReadOnly] public int frameCounter;
        [ReadOnly] public bool initialized;
        [Header("Properties")]
        public LevelPlayerSettings settings;
        
        public ResourceManager ResourceManager;
        public RegistryManager RegistryManager;
        public FontCharacterCache FontCharacterCache;
        public LevelStateBuilder LevelInstanceBuilder;
        public LevelPlayer LevelPlayer;
        public LevelState LevelState;

        private async void OnEnable()
        {
            // Set target fps
            QualitySettings.vSyncCount = 0;
            var targetHz = (int)math.round(Screen.currentResolution.refreshRateRatio.value);
            Application.targetFrameRate = targetHz;
            BHLogger.Log<TestLevelPlayer>($"Target FPS: {targetHz}");
            
            var stopwatch = Stopwatch.StartNew();
            
            var prefabsResolver = new PrefabsResolver();
            ResourceManager = new ResourceManager(settings.ResourceDefaultWebTimeout);
            RegistryManager = new RegistryManager(ResourceManager, settings.StateSettings);
            FontCharacterCache = new FontCharacterCache(settings.StateSettings);
            LevelInstanceBuilder = new LevelStateBuilder(settings.StateSettings, RegistryManager, FontCharacterCache, prefabsResolver);
            LevelPlayer = new LevelPlayer(settings, RegistryManager, FontCharacterCache);

            var level = CreateLevelInstance();
            RegistryManager.BuildGameDefined(settings.StateSettings);
            await RegistryManager.LoadBuildUserDefined(level);
            LevelInstanceBuilder.Build(level, ref LevelState);
            LevelPlayer.Start();
            
            stopwatch.Stop();
            BHLogger.Log<TestLevelPlayer>($"OnEnable time: {stopwatch.ElapsedMilliseconds}ms");
            initialized = true;
        }
        private void OnDisable()
        {
            initialized = false;
            LevelPlayer.Dispose();
            FontCharacterCache.Clear();
            RegistryManager.Clear();
            ResourceManager.Dispose();
            LevelState.Dispose();
        }
        private void Update()
        {
            if (!initialized) return;
            if (timeCounter >= 0f)
            {
                var data = new LevelPlayer.FrameData(timeCounter, play, speedModifier, ref LevelState.Settings);
                LevelPlayer.Simulate(ref LevelState, data);
            }
            if (play) timeCounter += Time.deltaTime * speedModifier;
            frameCounter = timeCounter < 0f ? 0 : FrameUtils.ToFrame(timeCounter, LevelState.Settings.Framerate);
        }

        private Level CreateLevelInstance()
        {
            var textureObject1 = new TextureObject
            {
                ObjectId = 1, ParentObjectId = ObjectRules.CameraId, StartFrame = 30, EndFrame = 120,
                TextureResourceId = 27, ColliderId = 27, Pivot = Alignment.BottomLeft, Name = "TexObj1",
            };
            textureObject1.Positions.Add(new Pos(0, EaseType.Linear, new Vector2Value(0, 0), Alignment.MiddleLeft));
            textureObject1.Positions.Add(new Pos(90, EaseType.Linear, new Vector2Value(1, 1), Alignment.MiddleCenter));
            textureObject1.Clr.Add(new Clr(0, EaseType.Linear, new ColorValue(1f, 1f, 0f, 1f)));
            textureObject1.Clr.Add(new Clr(90, EaseType.Linear, new ColorValue(1f, 0f, 0f, 1f)));
            
            var textureObject2 = new TextureObject
            {
                ObjectId = 2, ParentObjectId = 1, StartFrame = 60, EndFrame = 90,
                TextureResourceId = 0, ColliderId = 0, Pivot = Alignment.BottomLeft, Name = "TexObj2",
            };
            textureObject2.Positions.Add(new Pos(0, EaseType.Linear, new Vector2Value(1, 0), Alignment.MiddleCenter));
            textureObject2.Positions.Add(new Pos(30, EaseType.Linear, new Vector2Value(1, 0), Alignment.MiddleCenter));
            textureObject2.Scales.Add(new Sca(15, EaseType.Linear, new Vector2Value(0.5f, 0.5f)));
            
            var textureObject3 = new TextureObject
            {
                ObjectId = 3, ParentObjectId = ObjectRules.UndefinedId, StartFrame = 60, EndFrame = 90,
                TextureResourceId = 0, ColliderId = 0, Pivot = Alignment.BottomLeft,
            };
            textureObject2.Positions.Add(new Pos(0, EaseType.Linear, new Vector2Value(1, 0), Alignment.MiddleCenter));
            textureObject2.Positions.Add(new Pos(30, EaseType.Linear, new Vector2Value(1, 0), Alignment.MiddleCenter));
            textureObject2.Scales.Add(new Sca(15, EaseType.Linear, new Vector2Value(0.5f, 0.5f)));

            var effectObject1 = new EffectObject
            {
                ObjectId = 4, ParentObjectId = ObjectRules.UndefinedId, StartFrame = 60, EndFrame = 660,
                Core = new EffectObjectCore
                {
                    Loop = true,
                    ParticleCount = 25,
                    LifetimeBounds = new Vector2Value(3f, 15f),
                    ParticlePivot = Alignment.Equilateral3,
                    HasStopLocalFrame = true,
                    StopLocalFrame = 300,
                    TextureResourceId = 1,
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
                EffectShape = new EffectShapeCircle(new FloatValue(1f), new FloatValue(0f), new FloatValue(math.PI2),
                    new EffectShapeSpreadLoop(0f, 1f)),
                EffectScale = new EffectScaleValue(new Vector2Value(5f, 5f)),
            };
            effectObject1.Positions.Add(new Pos(0, EaseType.Constant, new Vector2Value(2f, 0f), Alignment.MiddleCenter));
            effectObject1.Positions.Add(new Pos(600, EaseType.Linear, new Vector2Value(3f, 2f), Alignment.MiddleCenter));
            ((EffectColorGradientOverLife)effectObject1.EffectColor).Gradient.ColorKeys[0].ColorHDR = ColorValue.red;
            ((EffectColorGradientOverLife)effectObject1.EffectColor).Gradient.ColorKeys[1].ColorHDR = ColorValue.blue;

            var allText = "\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[]^_`abcdefghijklmnopqrstuvwxyz" +
                          "{|}~ ¡¢£¤¥¦§¨©ª«¬-®¯°±²³´µ¶·¸¹º»¼½¾¿ÀÁÂÃÄÅÆÇÈÉÊËÌÍÎÏÐÑÒÓÔÕÖ×ØÙÚÛÜÝÞßàáâãäåæçèéêëìíîïðñòóô" +
                          "õö÷øùúûüýþÿĀāĂăĄąĆćĈĉĊċČčĎďĐđĒēĔĕĖėĘęĚěĜĝĞğĠġĢģĤĥĦħĨĩĪīĬĭĮįİıĲĳĴĵĶķĸĹĺĻļĽľĿŀŁłŃńŅņŇňŉŊŋŌō" +
                          "ŎŏŐőŒœŔŕŖŗŘřŚśŜŝŞşŠšŤťŦŧŨũŪūŬŭŮůŰűŲųŴŵŶŷŸŹźŻżŽžſƒǼǽǾǿȘșȚțȷʼˆˇ˘˙˚˛˜˝̀́̂̃̄ЀЁЂЃЄЅІЇЈЉЊЋЌЍЎЏАБВГДЕ" +
                          "ЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдежзийклмнопрстуфхцчшщъыьэюяѐёђѓєѕіїјљњћќѝўџѢѣѪѫѲѳѴѵҐґҒғҔҕҖ" +
                          "җҘҙҚқҜҝҠҡҢңҤҥҪҫҮүҰұҶҷҸҹҺһӀӁӂӋӌӏӐӑӒӓӔӕӖӗӘәӜӝӞӟӢӣӤӥӦӧӨөӮӯӰӱӲӳӴӵӶӷӸӹԚԛԜԝ" +
                          "Ԥԥְֱֲֳִ־ׇׁׂאבגדהוזחטיךכלםמןנסעףפץצקרשתײ׳״ẀẁẂẃẄẅỲỳ–—‘’‚“”„†‡•…‰‹›⁄⁰⁴⁵⁶⁷⁸⁹⁽⁾₀₁₂₃₄₅₆₇₈₉₍₎" +
                          "₪€₮₴₸₹₽№™℮⅓⅔⅛⅜⅝⅞∂∆∏∑−∕√∞∫≈≠≤≥◊ﬁﬂשׁשׂשּׁשּׂאַאָאּבּגּדּהּוּזּטּיּךּכּלּמּנּסּףּפּצּקּרּשּתּוֹ";
            // var coolText = "cool text";
            
            var textObject1 = new TextObject
            {
                ObjectId = 5, ParentObjectId = ObjectRules.UndefinedId, StartFrame = 90, EndFrame = 120,
                FontResourceId = -1, Text = new StringValue(allText),
            };
            textObject1.Sizes.Add(new Sca(0, EaseType.Linear, new Vector2Value(10f, 2f)));
            textObject1.Clr.Add(new Clr(0, EaseType.Linear, ColorValue.white));
            textObject1.Clr.Add(new Clr(30, EaseType.Linear, ColorValue.red));
            textObject1.FontSizes.Add(new FloatKey(0, EaseType.Linear, new FloatValue(2f)));
            textObject1.FontSizes.Add(new FloatKey(30, EaseType.Linear, new FloatValue(0.3f)));
            
            var track1 = new LevelTrack
            {
                AudioId = 1, Author = "Toby Fox", Title = "Spider Dance", AudioResourceId = -2,
                StartFrame = 0, EndFrame = 10000, OffsetLocalTime = 0f,
                Effects = new LevelTrackEffects
                {
                    Volumes = new List<FloatKey>
                    {
                        new(0, EaseType.Linear, new FloatValue(1f)),
                    },
                    Active = true,
                    PitchShifter = new AudioPitchShifter
                    {
                        Pitch = 0.75f,
                    },
                },
            };
            var track2 = new LevelTrack
            {
                AudioId = 2, Author = "amogus", Title = "amogus", AudioResourceId = -3,
                StartFrame = 500, EndFrame = 1000, OffsetLocalTime = 0f,
                Effects = new LevelTrackEffects
                {
                    Volumes = new List<FloatKey>
                    {
                        new(500, EaseType.Linear, new FloatValue(1f)),
                    },
                    Active = false,
                },
            };
            var track3 = new LevelTrack
            {
                AudioId = 3, Author = "sugoma", Title = "sugoma", AudioResourceId = -4,
                StartFrame = 580, EndFrame = 800, OffsetLocalTime = 0f,
                Effects = new LevelTrackEffects
                {
                    Volumes = new List<FloatKey>
                    {
                        new(550, EaseType.Linear, new FloatValue(1f)),
                    },
                    Active = false,
                },
            };
            var track4 = new LevelTrack
            {
                AudioId = 5, Author = "wikipedia", Title = "67", AudioResourceId = -1,
                StartFrame = 200, EndFrame = 700, OffsetLocalTime = 0f,
                Effects = new LevelTrackEffects
                {
                    Volumes = new List<FloatKey>
                    {
                        new(550, EaseType.Linear, new FloatValue(1f)),
                    },
                    Active = false,
                },
            };

            var textureResource = new TextureResource(-1, new List<ResourceKey>
            {
                new(ResourceUriType.DirectUrl,
                    "https://upload.wikimedia.org/wikipedia/commons/4/47/PNG_transparency_demonstration_1.png"),
            });
            var fontResource = new FontResource(-1, new List<ResourceKey>
            {
                new(ResourceUriType.DirectUrl,
                    "https://github.com/google/fonts/raw/refs/heads/main/ofl/dekko/Dekko-Regular.ttf"),
                new(ResourceUriType.RelativePath, "TestResources/RubikStorm-Regular.ttf"),
            });
            var audioResource = new AudioResource(-1, new List<ResourceKey>
            {
                new(ResourceUriType.DirectUrl,
                    "https://upload.wikimedia.org/wikipedia/commons/7/7a/%22six-seven%22.ogg"),
            });
            var audioResource2 = new AudioResource(-2, new List<ResourceKey>
            {
                new(ResourceUriType.RelativePath, "TestResources/Spider Dance.mp3"),
            });
            var audioResource3 = new AudioResource(-3, new List<ResourceKey>
            {
                new(ResourceUriType.RelativePath, "TestResources/amogus.wav"),
            });
            var audioResource4 = new AudioResource(-4, new List<ResourceKey>
            {
                new(ResourceUriType.RelativePath, "TestResources/sugoma.wav"),
            });

            var prefabGuid1 = new Guid("aaaa0001-0000-0000-0000-000000000000");
            var prefabGuid2 = new Guid("aaaa0002-0000-0000-0000-000000000000");
            
            var prefab1 = new Prefab
            {
                PrefabGuid = prefabGuid1,
                Objects = new List<Object>
                {
                    new TextureObject
                    {
                        ObjectId = 1, ParentObjectId = ObjectRules.UndefinedId, TextureResourceId = 78, ColliderId = 78, 
                        StartFrame = 150, EndFrame = 210, Name = "Prefab 1",
                    },
                    new TextureObject
                    {
                        ObjectId = 2, ParentObjectId = 1, TextureResourceId = 79, ColliderId = 79,
                        StartFrame = 150, EndFrame = 210, Name = "Prefab 2",
                        Positions = new List<Pos>
                        {
                            new(150, EaseType.Linear, new Vector2Value(2f, 2f), Alignment.MiddleCenter)
                        }
                    }
                }
            };
            var prefab2 = new Prefab
            {
                PrefabGuid = prefabGuid2,
                PrefabObjects = new List<PrefabObject>
                {
                    new()
                    {
                        PrefabGuid = prefabGuid1,
                        ObjectIds = new List<ObjectIdModification>
                        {
                            new(1, 11),
                            new(2, 12),
                        },
                        Modifications = new List<Modification>(),
                    }
                }
            };
            
            var prefabObject1 = new PrefabObject
            {
                PrefabGuid = prefabGuid1,
                ObjectIds = new List<ObjectIdModification>
                {
                    new(1, 21),
                    new(2, 22),
                },
                Modifications = new List<Modification>(),
            };
            var prefabObject2 = new PrefabObject
            {
                PrefabGuid = prefabGuid2,
                ObjectIds = new List<ObjectIdModification>
                {
                    new(11, 23),
                    new(12, 24),
                },
                Modifications = new List<Modification>(),
            };
            
            var level = new Level();
            level.Game.Objects.Add(textureObject2);
            level.Game.Objects.Add(textureObject3);
            level.Game.Objects.Add(effectObject1);
            level.Game.Objects.Add(textureObject1);
            level.Game.Objects.Add(textObject1);
            
            level.Game.Prefabs.Add(prefab1);
            level.Game.Prefabs.Add(prefab2);
            level.Game.PrefabObjects.Add(prefabObject1);
            level.Game.PrefabObjects.Add(prefabObject2);
            
            level.Game.CameraEvents.Zooms.Add(new Zoom(0, EaseType.Linear, new FloatValue(1f)));
            level.Game.CameraEvents.Zooms.Add(new Zoom(90, EaseType.Linear, new FloatValue(0.5f)));
            level.Game.CameraEvents.Shakes.Add(new Shake(0, EaseType.Linear, 0f, 1f));
            level.Game.CameraEvents.Shakes.Add(new Shake(120, EaseType.Constant, 1f, 100f));
            level.Game.CameraEvents.Shakes.Add(new Shake(180, EaseType.Constant, 0f, 1f));
            
            level.Audio.Tracks.Add(track1);
            level.Audio.Tracks.Add(track2);
            level.Audio.Tracks.Add(track3);
            level.Audio.Tracks.Add(track4);
            
            level.Resources.Textures.Add(textureResource);
            level.Resources.Fonts.Add(fontResource);
            level.Resources.Audios.Add(audioResource);
            level.Resources.Audios.Add(audioResource2);
            level.Resources.Audios.Add(audioResource3);
            level.Resources.Audios.Add(audioResource4);
            
            return level;
        }
    }
}