using System;
using BH.Core;
using BH.Core.Models;
using BH.Core.Services;
using BH.GamePlayer.Models;
using BH.GamePlayer.Providers;
using BH.GamePlayer.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives.Resources;
using BH.Shared;
using BH.Shared.Logging;
using BH.Shared.Profiling;
using BH.Shared.Utils;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace BH.GamePlayer
{
    public class LevelPlayer : IDisposable
    {
        public LevelFrameState LevelFrameState;
        public readonly OverlapDetectionProvider OverlapDetectionProvider;
        public readonly TextCharacterCache TextCharacterCache;

        private readonly LevelFrameStateBuilder _frameStateBuilder;
        private readonly ShapesProvider _shapesProvider;
        private readonly EffectsProvider _effectsProvider;
        private readonly TextsProvider _textsProvider;
        private readonly AudioProvider _audioProvider;
        private readonly PostProcessingProvider _postProcessingProvider;

        private readonly LevelPlayerSettings _playerSettings;
        private readonly RegistryManager _registryManager;

        private FrameData _currentAudio = new(0f, -1, false, 1f, TimeData.Default);
        private bool _limitReported;

        private bool _audioClock;
        private bool _audioForceApply;
        private double _audioClockLevelTime;
        private double _audioClockDspTime;

        private readonly Subject<FrameCapacities> _capacityChanged = new();
        private readonly Subject<FrameCapacities> _capacityLimitReached = new();

        /// <summary> Fired after the per-frame buffers were resized, with the new capacities. </summary>
        public IObservable<FrameCapacities> CapacityChanged => _capacityChanged;

        /// <summary> Fired once per level when a frame demanded more than this device's hard maximum
        /// allows - everything above it is dropped from the frame until the demand falls back. </summary>
        public IObservable<FrameCapacities> CapacityLimitReached => _capacityLimitReached;

        /// <summary> Current size of every per-frame buffer family. </summary>
        public FrameCapacities Capacities => LevelFrameState.Capacities;

        /// <summary> Is growing the capacity an expected, routine event rather than an emergency?
        /// True inside the level editor, where objects are created live by hand - it only changes
        /// the severity the growth is reported with. </summary>
        public bool RoutineCapacityGrowth { get; set; }

        public LevelPlayer(UserSettings userSettings, ResourceSettings resourceSettings,
            GameResources gameResources, LevelPlayerSettings playerSettings,
            RegistryManager registryManager, LocalizationService localization,
            Volume volume, Camera camera)
        {
            _playerSettings = playerSettings;
            _registryManager = registryManager;
            var capacities = playerSettings.Recommended;

            LevelFrameState = new LevelFrameState(capacities);
            TextCharacterCache =
                new TextCharacterCache(resourceSettings, gameResources, registryManager.Fonts, localization);

            _frameStateBuilder = new LevelFrameStateBuilder(playerSettings);
            _shapesProvider = new ShapesProvider(gameResources, ref LevelFrameState);
            _effectsProvider = new EffectsProvider(userSettings.Graphics, gameResources,
                registryManager.Textures, registryManager.ShapeMeshes, capacities);
            _textsProvider = new TextsProvider(gameResources, registryManager.Fonts, capacities);
            _audioProvider = new AudioProvider(userSettings.Graphics.Audio, gameResources, registryManager.Audios,
                capacities);
            _postProcessingProvider = new PostProcessingProvider(volume, camera);
            OverlapDetectionProvider = new OverlapDetectionProvider();
        }
        // EVERY PROVIDER READS LevelFrameState, SO EVERY PROVIDER GOES FIRST. It was the other way
        // round, and for ShapesProvider that was not merely untidy: the frame state's native buffers
        // were freed while RenderInstancesSystem still held them by value and still had _initialized
        // true, so the presentation group went on scheduling a job over released memory. Disposing
        // the readers before the thing they read is the general rule; the by-value cache is what made
        // breaking it visible.

        public void Dispose()
        {
            _capacityChanged.Dispose();
            _capacityLimitReached.Dispose();

            _frameStateBuilder.Dispose();
            _shapesProvider.Dispose();
            _effectsProvider.Dispose();
            _textsProvider.Dispose();
            _audioProvider.Dispose();
            _postProcessingProvider.Dispose();
            OverlapDetectionProvider.Dispose();

            TextCharacterCache.Dispose();
            LevelFrameState.Dispose();
        }

        // Deliberately NOT done in the constructor: the fallback quad is registered by
        // RegistryManager.RegisterGameDefined, and this player is constructed by DI before anything
        // calls it, so reading the id there always yielded 0 (an invalid BatchMeshID). The failure
        // was silent because ShapeMeshRegistry.GetMeshId hands out the same fallback itself, which
        // covers every built-in shape - only a texture with no mesh entry at all reached the job's
        // copy of it.

        /// <summary>
        /// Grows every per-frame buffer family that <paramref name="requested"/> doesn't fit into,
        /// clamped into this device's [Recommended, Maximum] range. This is the preallocation path -
        /// call it before a level starts playing (see LevelCapacityUtils.GetPeakUsage) so the
        /// emergency growth inside Simulate never has to run.
        /// </summary>
        /// <returns> True if anything was actually reallocated. </returns>
        public bool EnsureCapacity(FrameCapacities requested)
        {
            // BEFORE THE BUFFERS MOVE. EnsureCapacity below frees and reallocates, and the render
            // job may be reading exactly those arrays right now - see ShapesProvider.CompleteRenderJobs.
            _shapesProvider.CompleteRenderJobs();
            if (CollidersOnlyTransparent) requested = CollidersOnlyMath.ForForcedTransparency(requested);

            var target = _playerSettings.Resolve(requested);
            var change = LevelFrameState.EnsureCapacity(target);
            if (!change.Any) return false;

            ApplyCapacities(change);
            return true;
        }

        /// <summary>
        /// Drops every buffer back to the recommended size. Growth is one-way while a level is
        /// running (a frame that needed the room once will need it again), so this is the level
        /// unload path only - see PlayerService.DisposeLevel.
        /// </summary>
        public void ResetCapacity()
        {
            _limitReported = false;

            // Same reason as EnsureCapacity: Resize frees before anything rebinds.
            _shapesProvider.CompleteRenderJobs();

            var change = LevelFrameState.Resize(_playerSettings.Recommended);
            if (!change.Any) return;

            ApplyCapacities(change);
        }

        private void ApplyCapacities(FrameCapacityChange change)
        {
            // ShapesProvider goes first and takes the change itself: it also rebinds
            // RenderInstancesSystem, which caches the frame groups by value.
            _shapesProvider.EnsureCapacity(ref LevelFrameState, change);
            _effectsProvider.EnsureCapacity(LevelFrameState.Capacities);
            _textsProvider.EnsureCapacity(LevelFrameState.Capacities);
            _audioProvider.EnsureCapacity(LevelFrameState.Capacities);

            _capacityChanged.OnNext(LevelFrameState.Capacities);
        }

        /// <summary> The capacities the last built frame actually demanded, before clamping. </summary>
        private FrameCapacities GetRequiredCapacities() => new(
            LevelFrameState.FrameIds.RequiredInstanceCount,
            LevelFrameState.FrameIds.RequiredShapeOpaqueCount,
            LevelFrameState.FrameIds.RequiredShapeTransparentCount,
            LevelFrameState.FrameIds.RequiredEffectInstanceCount,
            LevelFrameState.FrameIds.RequiredTextInstanceCount,
            LevelFrameState.FrameIds.RequiredAudioTrackCount);

        private bool TryGrowForFrame()
        {
            var required = GetRequiredCapacities();
            // Headroom on top of the demand, so a level whose object count creeps up over time
            // doesn't reallocate on every single frame.
            var target = FrameCapacities.Scale(required, _playerSettings.GrowthFactor);

            if (EnsureCapacity(target))
            {
                if (RoutineCapacityGrowth)
                    BHLogger.Log<LevelPlayer>(
                        $"Frame capacity grown to ({LevelFrameState.Capacities}), required ({required})");
                else
                    BHLogger.LogWarning<LevelPlayer>($"Frame capacity grown mid-playback to " +
                                                     $"({LevelFrameState.Capacities}), required ({required})");
                return true;
            }

            // Nothing left to grow into - the level asks for more than this device allows. Report it
            // once and keep playing with whatever fits; the rest of the frame is simply dropped.
            if (!_limitReported)
            {
                _limitReported = true;
                BHLogger.LogError<LevelPlayer>($"Frame capacity limit reached: required ({required}), " +
                                               $"maximum ({_playerSettings.Maximum}). Extra objects are not rendered");
                _capacityLimitReached.OnNext(required);
            }

            return false;
        }

        public void ForceRefreshEffects() => _effectsProvider.ForceRefreshAll();

        // Read straight out of the pool rather than pushed through a method of its own, the way
        // OverlapDetectionProvider above already is: what the editor needs from it is a QUESTION
        // (where are this effect's particles, asked once per click - see EffectsProvider
        // .CollectBounds), and a forwarding method per question would be this class restating the
        // provider's surface. Everything else here pushes rather than asks, which is why the other
        // five stay private.

        /// <summary> The VFX pool, for the editor's own reads. Nothing may drive it from outside -
        /// Simulate owns when it runs. </summary>
        public EffectsProvider Effects => _effectsProvider;

        /// <summary> See AudioProvider.RefreshClip - call after LevelResourcesService.ReimportAudio. </summary>
        public void RefreshAudioClip(AudioResourceId audioResourceId) => _audioProvider.RefreshClip(audioResourceId);

        /// <summary> See TextsProvider.RefreshFont - call after LevelResourcesService.ReimportFont. </summary>
        public void RefreshFont(FontResourceId fontResourceId) => _textsProvider.RefreshFont(fontResourceId);

        /// <summary> Forces every audio track silent regardless of its own keyframed volume - see AudioProvider.Muted. </summary>
        public bool AudioMuted
        {
            get => _audioProvider.Muted;
            set => _audioProvider.Muted = value;
        }

        /// <summary> Scales every audio track by the player's own game-volume setting, on top of
        /// the level's keyframed volume - see AudioProvider.GameVolume. </summary>
        public float GameVolume
        {
            get => _audioProvider.GameVolume;
            set => _audioProvider.GameVolume = value;
        }

        /// <summary> Whether the level's audio plays at all - see AudioProvider.Render. Driven by the
        /// user's own GraphicsSettings.Audio.Render through SettingsApplier. </summary>
        public bool AudioActive
        {
            get => _audioProvider.Render;
            set => _audioProvider.Render = value;
        }

        /// <summary> Whether VFX effects render at all - see EffectsProvider.Render. False disables
        /// every live instance and skips the effect pipeline entirely; driven by the user's own
        /// GraphicsSettings.Effects.Render through SettingsApplier. </summary>
        public bool EffectsActive
        {
            get => _effectsProvider.Render;
            set => _effectsProvider.Render = value;
        }

        /// <summary> Pushes the effect framerate/scrub settings and both step budgets into the live
        /// VFX pool - see EffectsProvider.SetSettings. Without this they are read once at
        /// construction and a mid-session change does nothing. </summary>
        // Fully qualified: UnityEngine.Rendering (imported here for Volume) has a GraphicsSettings
        // of its own, and it is not this one.
        public void ApplyGraphicsSettings(BH.SDK.Models.SettingGroups.GraphicsSettings graphicsSettings)
            => _effectsProvider.SetSettings(graphicsSettings);

        /// <summary> Forces post-processing off regardless of the level's own Active keyframe - see
        /// PostProcessingProvider.ForceDisabled. True (the default) means post-processing follows the
        /// level's own data as normal. </summary>
        public bool PostProcessingActive
        {
            get => !_postProcessingProvider.ForceDisabled;
            set => _postProcessingProvider.ForceDisabled = !value;
        }

        /// <summary> Draws every level shape as its collider in one flat colour and hides everything else
        /// that is only visual - effects and texts. Inframe objects are exempt. Collision is unaffected. </summary>
        public bool CollidersOnly
        {
            get => _frameStateBuilder.CollidersOnly;
            set
            {
                _frameStateBuilder.CollidersOnly = value;
                _textsProvider.HideLevelTexts = value;
            }
        }

        /// <summary> Whether Colliders Only moves every level shape to the transparent pool (the fill's
        /// alpha is used). Turning it on grows the transparent pool to hold the opaque one's share. </summary>
        public bool CollidersOnlyTransparent
        {
            get => _frameStateBuilder.CollidersOnlyTransparent;
            set
            {
                if (_frameStateBuilder.CollidersOnlyTransparent == value) return;
                _frameStateBuilder.CollidersOnlyTransparent = value;
                if (value) EnsureCapacity(Capacities);
            }
        }

        /// <summary> The fill colour, already resolved by CollidersOnlyMath.ResolveFill. </summary>
        public float4 CollidersOnlyColor
        {
            set => _frameStateBuilder.CollidersOnlyColor = new float4x4(value, value, value, value);
        }

        /// <summary> What the camera clears to while <see cref="CollidersOnly"/> is on, in place of the
        /// theme background. Read by whoever owns the camera; nothing in the frame build uses it. </summary>
        public float4 CollidersOnlyBackground { get; set; }

        /// <summary> Keeps URP's post-processing pass on the camera while the stack itself is off -
        /// see PostProcessingProvider.RequireCameraPass. Set by whoever needs that pass for its own
        /// reasons; today only camera anti-aliasing (FXAA) does. </summary>
        public bool PostProcessingCameraPassRequired
        {
            get => _postProcessingProvider.RequireCameraPass;
            set => _postProcessingProvider.RequireCameraPass = value;
        }

        // THE AUDIO CLOCK: A SECOND TIMELINE, FOR THE SOUND ALONE. Normally a track plays at the time
        // of the frame being simulated. While this clock runs, the audio half of the frame - which
        // tracks are alive (BuildIdsJob's audio query), their volume, pan, effects and position
        // (BuildAudioJob), and the sources themselves (AudioProvider) - follows real time from the
        // moment it started instead, read off AudioSettings.dspTime, playing at speed 1, while the
        // visuals keep following whatever time the caller simulates. It exists for an offline video
        // export: the frames step at the speed of the GPU, the mixer only runs at the speed of the
        // audio device, and this is what lets both run at once and still be recorded with every
        // effect. Sound never depends on the simulation (no job above reads an object, the avatar or
        // a collision), which is the whole reason the split is sound.
        //
        // What it costs, both measured in frames of the CALLER: the clock is sampled once per
        // Simulate, so keyframed volume, pan and effect parameters move at the simulation's own
        // frame rate, and a track entering its span starts up to one simulated frame late (its
        // position is right, its first moments are missing). The sources play on regardless - the
        // audio thread never waits for this one.

        /// <summary> Whether the sound follows <see cref="StartAudioClock"/> rather than the
        /// simulated frame. </summary>
        public bool AudioClockRunning => _audioClock;

        /// <summary> The level time the sound is at while the audio clock runs. </summary>
        public double AudioClockTime => AudioClockTimeAt(AudioSettings.dspTime);

        private double AudioClockTimeAt(double dspTime) => _audioClockLevelTime + (dspTime - _audioClockDspTime);

        /// <summary> Starts the sound playing from <paramref name="levelTime"/> in real time,
        /// independently of the simulated frame - see the note above. Returns the DSP time that level
        /// time is pinned to. </summary>
        public double StartAudioClock(double levelTime)
        {
            _audioClockLevelTime = levelTime;
            _audioClockDspTime = AudioSettings.dspTime;
            _audioClock = true;
            _audioForceApply = true;
            return _audioClockDspTime;
        }

        /// <summary> Hands the sound back to the simulated frame. </summary>
        public void StopAudioClock()
        {
            if (!_audioClock) return;
            _audioClock = false;
            _audioForceApply = true;
        }

        // PROFILED STAGE BY STAGE, and the stages are the ones the comments below already name. The
        // scope form rather than Begin/End pairs because this method is full of conditional work: a
        // pair would have to be balanced along every path, and one missed End leaves the profiler's
        // marker stack corrupted for the rest of the session. Every scope here compiles to nothing
        // outside the Editor and development builds - see BH.Shared.Profiling.ProfileScope.
        public void Simulate(ref LevelState state, FrameData data)
        {
            using var _ = Profile.Simulate();

            // One DSP sample for the clock and for the sources it drives - see AudioProvider.Apply.
            var dspTime = AudioSettings.dspTime;
            var audio = _audioClock
                ? new FrameData((float)AudioClockTimeAt(dspTime), true, 1f, data.TimeData, ref state.Settings)
                : data;

            // Step 1 - build frame
            using (Profile.BuildFrame())
                _frameStateBuilder.Build(ref LevelFrameState, ref state, data, audio);

            // Step 1.5 - the frame didn't fit into the current buffers: grow them and build it once
            // more, so the frame still renders in full. Costs one reallocation plus one extra Build,
            // and only on the frame where the demand actually grew. Safe to reallocate here - Build
            // completes every job it schedules before returning.
            //
            // Its own marker rather than folding into BuildFrame: this is the frame that costs
            // double, and it should read as a named event rather than as an unexplained spike.
            if (LevelFrameState.FrameIds.HasOverflow && TryGrowForFrame())
                using (Profile.Regrow())
                    _frameStateBuilder.Build(ref LevelFrameState, ref state, data, audio);

            // Step 2 - apply frame
            // no apply for textures, system do it by itself
            using (Profile.ApplyEffects())
                _effectsProvider.Apply(ref LevelFrameState, data, state.Curves);
            using (Profile.ApplyTexts())
                _textsProvider.Apply(ref LevelFrameState, state.Texts);
            using (Profile.ApplyPostProcessing())
                _postProcessingProvider.Apply(ref LevelFrameState, state.ColorCurves);

            if (_audioForceApply || !BHMath.Approximately(audio.Time, _currentAudio.Time)
                || !BHMath.Approximately(audio.Speed, _currentAudio.Speed) || audio.Play != _currentAudio.Play)
            {
                // special case only for audio because "time", "play" and "speed" is important for sources, especially in pause
                _audioForceApply = false;
                using (Profile.ApplyAudio())
                    _audioProvider.Apply(ref LevelFrameState, audio, _audioClock ? dspTime : AudioSettings.dspTime);
            }

            if (LevelFrameState.FramePlayerData.Value.Collision)
                using (Profile.Collision())
                    OverlapDetectionProvider.ForceUpdateData(ref state, ref LevelFrameState);

            _currentAudio = audio;
        }

        public void ClearLevel()
        {
            TextCharacterCache.ClearCache();
            _audioProvider.Clear();
        }

        // Force every transient per-frame provider (audio/effects/textures/texts) to its empty
        // state immediately, without tearing down TextCharacterCache or LevelState/registries (see
        // ClearLevel) - used by the Editor <-> Game round trip fast path
        // (GameData.IsEditorRoundTrip), where PlayerService.Stop() alone only flips playLevel/
        // playInframe and waits for the next Simulate to catch up, letting whatever was
        // playing/rendering bleed a frame or more into the new scope. The next Simulate/Apply
        // repopulates everything from the real current frame as usual.
        public void ClearFrame()
        {
            _audioProvider.Clear();
            _effectsProvider.Clear();
            _shapesProvider.Clear(ref LevelFrameState);
            _textsProvider.Clear();
        }
    }
}