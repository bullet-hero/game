using System;
using BH.Core;
using BH.Core.Models;
using BH.Core.Services;
using BH.GamePlayer.Providers;
using BH.SDK.Models;
using BH.SDK.Models.Primitives.Resources;
using BH.Shared;
using BH.Shared.Utils;
using UnityEngine.Rendering;

namespace BH.GamePlayer
{
    public class LevelPlayer : IDisposable
    {
        public LevelFrameState LevelFrameState;
        public readonly OverlapDetectionProvider OverlapDetectionProvider;
        public readonly TextCharacterCache TextCharacterCache;

        private readonly LevelFrameStateBuilder _frameStateBuilder;
        private readonly TexturesProvider _texturesProvider;
        private readonly EffectsProvider _effectsProvider;
        private readonly TextsProvider _textsProvider;
        private readonly AudioProvider _audioProvider;
        private readonly PostProcessingProvider _postProcessingProvider;

        private FrameData _current = new(0f, -1, false, 1f, TimeData.Default);

        public LevelPlayer(UserSettings userSettings, ResourceSettings resourceSettings,
            GameResources gameResources, LevelPlayerSettings playerSettings,
            RegistryManager registryManager, FontCharacterCache fontCharacterCache, Volume volume)
        {
            LevelFrameState = new LevelFrameState(playerSettings);
            TextCharacterCache = new TextCharacterCache(resourceSettings, gameResources, registryManager.Fonts, fontCharacterCache);

            _frameStateBuilder = new LevelFrameStateBuilder(playerSettings);
            _texturesProvider = new TexturesProvider(gameResources, playerSettings, ref LevelFrameState);
            _effectsProvider = new EffectsProvider(userSettings.Graphics, gameResources, playerSettings, registryManager.Textures);
            _textsProvider = new TextsProvider(gameResources, playerSettings, registryManager.Fonts);
            _audioProvider = new AudioProvider(userSettings.Graphics.Audio, gameResources, playerSettings, registryManager.Audios);
            _postProcessingProvider = new PostProcessingProvider(volume);
            OverlapDetectionProvider = new OverlapDetectionProvider();
        }
        public void Dispose()
        {
            LevelFrameState.Dispose();
            TextCharacterCache.Dispose();

            _frameStateBuilder.Dispose();
            _texturesProvider.Dispose();
            _effectsProvider.Dispose();
            _textsProvider.Dispose();
            _audioProvider.Dispose();
            _postProcessingProvider.Dispose();
            OverlapDetectionProvider.Dispose();
        }
        
        public void ForceRefreshEffects() => _effectsProvider.ForceRefreshAll();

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

        /// <summary> Forces post-processing off regardless of the level's own Active keyframe - see
        /// PostProcessingProvider.ForceDisabled. True (the default) means post-processing follows the
        /// level's own data as normal. </summary>
        public bool PostProcessingActive
        {
            get => !_postProcessingProvider.ForceDisabled;
            set => _postProcessingProvider.ForceDisabled = !value;
        }

        public void Simulate(ref LevelState state, FrameData data)
        {
            // Step 1 - build frame
            _frameStateBuilder.Build(ref LevelFrameState, ref state, data);

            // Step 2 - apply frame
            // no apply for textures, system do it by itself
            _effectsProvider.Apply(ref LevelFrameState, data);
            _textsProvider.Apply(ref LevelFrameState);
            _postProcessingProvider.Apply(ref LevelFrameState);
            
            if (!BHMath.Approximately(data.Time, _current.Time)
                || !BHMath.Approximately(data.Speed, _current.Speed) || data.Play != _current.Play)
            {
                // special case only for audio because "time", "play" and "speed" is important for sources, especially in pause
                _audioProvider.Apply(ref LevelFrameState, data);
            }
            
            if (LevelFrameState.FramePlayerData.Value.Collision)
                OverlapDetectionProvider.ForceUpdateData(ref state, ref LevelFrameState);
            
            _current = data;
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
            _texturesProvider.Clear(ref LevelFrameState);
            _textsProvider.Clear();
        }
    }
}