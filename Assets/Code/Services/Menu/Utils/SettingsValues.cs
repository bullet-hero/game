using System;
using BH.SDK.Models.Enum.Settings;
using BH.Services.Root;
using UnityEngine.UIElements;

namespace BH.Services.Menu.Utils
{
    public class SettingsValues
    {
        private readonly GameData _gameData;

        public readonly IntegerField GeneralResourceParallelLoadCount;
        public readonly FloatField GeneralResourceWebTimeout;
        
        public readonly EnumField ControlsClassicControlsType;
        
        public readonly Slider AudioVolume;
        public readonly Slider AudioGame;
        public readonly Slider AudioUI;
        
        public readonly EnumField GraphicsFramerateTarget;
        public readonly IntegerField GraphicsFixedFramerate;
        
        public readonly Toggle GraphicsAudioRender;
        public readonly Toggle GraphicsAudioRenderEffects;
        public readonly FloatField GraphicsAudioMaxDiffTime;
        public readonly Toggle GraphicsAudioUseScrub;
        public readonly FloatField GraphicsAudioScrubTime;
        
        public readonly Toggle GraphicsEffectsRender;
        public readonly EnumField GraphicsEffectsFramerateTarget;
        public readonly IntegerField GraphicsEffectsFixedFramerate;
        public readonly FloatField GraphicsEffectsMaxScrubTime;
        
        public readonly Toggle GraphicsPostProcessingRender;
        public readonly Toggle GraphicsPostProcessingRenderBloom;
        public readonly Toggle GraphicsPostProcessingRenderChroma;
        public readonly Toggle GraphicsPostProcessingRenderVignette;
        public readonly Toggle GraphicsPostProcessingRenderLens;
        public readonly Toggle GraphicsPostProcessingRenderGrain;
        public readonly Toggle GraphicsPostProcessingRenderMotionBlur;
        public readonly Toggle GraphicsPostProcessingRenderColorCurves;
        public readonly Toggle GraphicsPostProcessingRenderLiftGammaGain;
        public readonly Toggle GraphicsPostProcessingRenderShadowsMidtonesHighlights;
        public readonly Toggle GraphicsPostProcessingRenderWhiteBalance;
        public readonly Toggle GraphicsPostProcessingRenderAnalogGlitch;
        public readonly Toggle GraphicsPostProcessingRenderDigitalGlitch;
        
        public readonly Toggle GameEditorAutosave;
        public readonly FloatField GameEditorAutosaveRate;
        public readonly IntegerField GameEditorMaxAutosaveFiles;
        public readonly FloatField GameEditorCameraMinSize;
        public readonly FloatField GameEditorCameraMaxSize;
        
        public event Action OnAnyChanged;
        
        public SettingsValues(GameData gameData, VisualElement root)
        {
            _gameData = gameData;
            
            GeneralResourceParallelLoadCount = root.Q<IntegerField>("general-resource-parallel-load-count");
            GeneralResourceWebTimeout = root.Q<FloatField>("general-resource-web-timeout");
            
            ControlsClassicControlsType = root.Q<EnumField>("controls-classic-controls-type");
            
            AudioVolume = root.Q<Slider>("audio-volume");
            AudioGame = root.Q<Slider>("audio-game");
            AudioUI = root.Q<Slider>("audio-ui");
            
            GraphicsFramerateTarget = root.Q<EnumField>("graphics-framerate-target");
            GraphicsFixedFramerate = root.Q<IntegerField>("graphics-fixed-framerate");
            
            GraphicsAudioRender = root.Q<Toggle>("graphics-audio-render");
            GraphicsAudioRenderEffects = root.Q<Toggle>("graphics-audio-render-effects");
            GraphicsAudioMaxDiffTime = root.Q<FloatField>("graphics-audio-max-diff-time");
            GraphicsAudioUseScrub = root.Q<Toggle>("graphics-audio-use-scrub");
            GraphicsAudioScrubTime = root.Q<FloatField>("graphics-audio-scrub-time");
            
            GraphicsEffectsRender = root.Q<Toggle>("graphics-effects-render");
            GraphicsEffectsFramerateTarget = root.Q<EnumField>("graphics-effects-framerate-target");
            GraphicsEffectsFixedFramerate = root.Q<IntegerField>("graphics-effects-fixed-framerate");
            GraphicsEffectsMaxScrubTime = root.Q<FloatField>("graphics-effects-max-scrub-time");
            
            GraphicsPostProcessingRender = root.Q<Toggle>("graphics-postprocessing-render");
            GraphicsPostProcessingRenderBloom = root.Q<Toggle>("graphics-postprocessing-render-bloom");
            GraphicsPostProcessingRenderChroma = root.Q<Toggle>("graphics-postprocessing-render-chroma");
            GraphicsPostProcessingRenderVignette = root.Q<Toggle>("graphics-postprocessing-render-vignette");
            GraphicsPostProcessingRenderLens = root.Q<Toggle>("graphics-postprocessing-render-lens");
            GraphicsPostProcessingRenderGrain = root.Q<Toggle>("graphics-postprocessing-render-grain");
            GraphicsPostProcessingRenderMotionBlur = root.Q<Toggle>("graphics-postprocessing-render-motion-blur");
            GraphicsPostProcessingRenderColorCurves = root.Q<Toggle>("graphics-postprocessing-render-color-curves");
            GraphicsPostProcessingRenderLiftGammaGain = root.Q<Toggle>("graphics-postprocessing-render-lift-gamma-gain");
            GraphicsPostProcessingRenderShadowsMidtonesHighlights = root.Q<Toggle>("graphics-postprocessing-render-shadows-midtones-highlights");
            GraphicsPostProcessingRenderWhiteBalance = root.Q<Toggle>("graphics-postprocessing-render-white-balance");
            GraphicsPostProcessingRenderAnalogGlitch = root.Q<Toggle>("graphics-postprocessing-render-analog-glitch");
            GraphicsPostProcessingRenderDigitalGlitch = root.Q<Toggle>("graphics-postprocessing-render-digital-glitch");
            
            GameEditorAutosave = root.Q<Toggle>("game-editor-autosave");
            GameEditorAutosaveRate = root.Q<FloatField>("game-editor-autosave-rate");
            GameEditorMaxAutosaveFiles = root.Q<IntegerField>("game-editor-max-autosave-files");
            GameEditorCameraMinSize = root.Q<FloatField>("game-editor-camera-min-size");
            GameEditorCameraMaxSize = root.Q<FloatField>("game-editor-camera-max-size");
        }

        public void Register()
        {
            GeneralResourceParallelLoadCount.RegisterValueChangedCallback(GeneralResourceParallelLoadCountChanged);
            GeneralResourceWebTimeout.RegisterValueChangedCallback(GeneralResourceWebTimeoutChanged);
            
            ControlsClassicControlsType.RegisterValueChangedCallback(ControlsClassicControlsTypeChanged);
            
            AudioVolume.RegisterValueChangedCallback(AudioVolumeChanged);
            AudioGame.RegisterValueChangedCallback(AudioGameChanged);
            AudioUI.RegisterValueChangedCallback(AudioUIChanged);
            
            GraphicsFramerateTarget.RegisterValueChangedCallback(GraphicsFramerateTargetChanged);
            GraphicsFixedFramerate.RegisterValueChangedCallback(GraphicsFixedFramerateChanged);
            
            GraphicsAudioRender.RegisterValueChangedCallback(GraphicsAudioRenderChanged);
            GraphicsAudioRenderEffects.RegisterValueChangedCallback(GraphicsAudioRenderEffectsChanged);
            GraphicsAudioMaxDiffTime.RegisterValueChangedCallback(GraphicsAudioMaxDiffTimeChanged);
            GraphicsAudioUseScrub.RegisterValueChangedCallback(GraphicsAudioUseScrubChanged);
            GraphicsAudioScrubTime.RegisterValueChangedCallback(GraphicsAudioScrubTimeChanged);
            
            GraphicsEffectsRender.RegisterValueChangedCallback(GraphicsEffectsRenderChanged);
            GraphicsEffectsFramerateTarget.RegisterValueChangedCallback(GraphicsEffectsFramerateTargetChanged);
            GraphicsEffectsFixedFramerate.RegisterValueChangedCallback(GraphicsEffectsFixedFramerateChanged);
            GraphicsEffectsMaxScrubTime.RegisterValueChangedCallback(GraphicsEffectsMaxScrubTimeChanged);
            
            GraphicsPostProcessingRender.RegisterValueChangedCallback(GraphicsPostProcessingRenderChanged);
            GraphicsPostProcessingRenderBloom.RegisterValueChangedCallback(GraphicsPostProcessingRenderBloomChanged);
            GraphicsPostProcessingRenderChroma.RegisterValueChangedCallback(GraphicsPostProcessingRenderChromaChanged);
            GraphicsPostProcessingRenderVignette.RegisterValueChangedCallback(GraphicsPostProcessingRenderVignetteChanged);
            GraphicsPostProcessingRenderLens.RegisterValueChangedCallback(GraphicsPostProcessingRenderLensChanged);
            GraphicsPostProcessingRenderGrain.RegisterValueChangedCallback(GraphicsPostProcessingRenderGrainChanged);
            GraphicsPostProcessingRenderMotionBlur.RegisterValueChangedCallback(GraphicsPostProcessingRenderMotionBlurChanged);
            GraphicsPostProcessingRenderColorCurves.RegisterValueChangedCallback(GraphicsPostProcessingRenderColorCurvesChanged);
            GraphicsPostProcessingRenderLiftGammaGain.RegisterValueChangedCallback(GraphicsPostProcessingRenderLiftGammaGainChanged);
            GraphicsPostProcessingRenderShadowsMidtonesHighlights.RegisterValueChangedCallback(GraphicsPostProcessingRenderShadowsMidtonesHighlightsChanged);
            GraphicsPostProcessingRenderWhiteBalance.RegisterValueChangedCallback(GraphicsPostProcessingRenderWhiteBalanceChanged);
            GraphicsPostProcessingRenderAnalogGlitch.RegisterValueChangedCallback(GraphicsPostProcessingRenderAnalogGlitchChanged);
            GraphicsPostProcessingRenderDigitalGlitch.RegisterValueChangedCallback(GraphicsPostProcessingRenderDigitalGlitchChanged);
            
            GameEditorAutosave.RegisterValueChangedCallback(GameEditorAutosaveChanged);
            GameEditorAutosaveRate.RegisterValueChangedCallback(GameEditorAutosaveRateChanged);
            GameEditorMaxAutosaveFiles.RegisterValueChangedCallback(GameEditorMaxAutosaveFilesChanged);
            GameEditorCameraMinSize.RegisterValueChangedCallback(GameEditorCameraMinSizeChanged);
            GameEditorCameraMaxSize.RegisterValueChangedCallback(GameEditorCameraMaxSizeChanged);
        }
        public void Unregister()
        {
            GeneralResourceParallelLoadCount.UnregisterValueChangedCallback(GeneralResourceParallelLoadCountChanged);
            GeneralResourceWebTimeout.UnregisterValueChangedCallback(GeneralResourceWebTimeoutChanged);
            
            ControlsClassicControlsType.UnregisterValueChangedCallback(ControlsClassicControlsTypeChanged);
            
            AudioVolume.UnregisterValueChangedCallback(AudioVolumeChanged);
            AudioGame.UnregisterValueChangedCallback(AudioGameChanged);
            AudioUI.UnregisterValueChangedCallback(AudioUIChanged);
            
            GraphicsFramerateTarget.UnregisterValueChangedCallback(GraphicsFramerateTargetChanged);
            GraphicsFixedFramerate.UnregisterValueChangedCallback(GraphicsFixedFramerateChanged);
            
            GraphicsAudioRender.UnregisterValueChangedCallback(GraphicsAudioRenderChanged);
            GraphicsAudioRenderEffects.UnregisterValueChangedCallback(GraphicsAudioRenderEffectsChanged);
            GraphicsAudioMaxDiffTime.UnregisterValueChangedCallback(GraphicsAudioMaxDiffTimeChanged);
            GraphicsAudioUseScrub.UnregisterValueChangedCallback(GraphicsAudioUseScrubChanged);
            GraphicsAudioScrubTime.UnregisterValueChangedCallback(GraphicsAudioScrubTimeChanged);
            
            GraphicsEffectsRender.UnregisterValueChangedCallback(GraphicsEffectsRenderChanged);
            GraphicsEffectsFramerateTarget.UnregisterValueChangedCallback(GraphicsEffectsFramerateTargetChanged);
            GraphicsEffectsFixedFramerate.UnregisterValueChangedCallback(GraphicsEffectsFixedFramerateChanged);
            GraphicsEffectsMaxScrubTime.UnregisterValueChangedCallback(GraphicsEffectsMaxScrubTimeChanged);
            
            GraphicsPostProcessingRender.UnregisterValueChangedCallback(GraphicsPostProcessingRenderChanged);
            GraphicsPostProcessingRenderBloom.UnregisterValueChangedCallback(GraphicsPostProcessingRenderBloomChanged);
            GraphicsPostProcessingRenderChroma.UnregisterValueChangedCallback(GraphicsPostProcessingRenderChromaChanged);
            GraphicsPostProcessingRenderVignette.UnregisterValueChangedCallback(GraphicsPostProcessingRenderVignetteChanged);
            GraphicsPostProcessingRenderLens.UnregisterValueChangedCallback(GraphicsPostProcessingRenderLensChanged);
            GraphicsPostProcessingRenderGrain.UnregisterValueChangedCallback(GraphicsPostProcessingRenderGrainChanged);
            GraphicsPostProcessingRenderMotionBlur.UnregisterValueChangedCallback(GraphicsPostProcessingRenderMotionBlurChanged);
            GraphicsPostProcessingRenderColorCurves.UnregisterValueChangedCallback(GraphicsPostProcessingRenderColorCurvesChanged);
            GraphicsPostProcessingRenderLiftGammaGain.UnregisterValueChangedCallback(GraphicsPostProcessingRenderLiftGammaGainChanged);
            GraphicsPostProcessingRenderShadowsMidtonesHighlights.UnregisterValueChangedCallback(GraphicsPostProcessingRenderShadowsMidtonesHighlightsChanged);
            GraphicsPostProcessingRenderWhiteBalance.UnregisterValueChangedCallback(GraphicsPostProcessingRenderWhiteBalanceChanged);
            GraphicsPostProcessingRenderAnalogGlitch.UnregisterValueChangedCallback(GraphicsPostProcessingRenderAnalogGlitchChanged);
            GraphicsPostProcessingRenderDigitalGlitch.UnregisterValueChangedCallback(GraphicsPostProcessingRenderDigitalGlitchChanged);
            
            GameEditorAutosave.UnregisterValueChangedCallback(GameEditorAutosaveChanged);
            GameEditorAutosaveRate.UnregisterValueChangedCallback(GameEditorAutosaveRateChanged);
            GameEditorMaxAutosaveFiles.UnregisterValueChangedCallback(GameEditorMaxAutosaveFilesChanged);
            GameEditorCameraMinSize.UnregisterValueChangedCallback(GameEditorCameraMinSizeChanged);
            GameEditorCameraMaxSize.UnregisterValueChangedCallback(GameEditorCameraMaxSizeChanged);
        }
        
        private void GeneralResourceParallelLoadCountChanged(ChangeEvent<int> e)
            { _gameData.Settings.General.ResourceParallelLoadCount = e.newValue; OnAnyChanged?.Invoke(); }
        private void GeneralResourceWebTimeoutChanged(ChangeEvent<float> e)
            { _gameData.Settings.General.ResourceWebTimeout = e.newValue; OnAnyChanged?.Invoke(); }
        private void ControlsClassicControlsTypeChanged(ChangeEvent<Enum> e)
            { _gameData.Settings.Controls.ClassicControlsType = (ClassicControlsType)e.newValue; OnAnyChanged?.Invoke(); }
        
        private void AudioVolumeChanged(ChangeEvent<float> e)
            { _gameData.Settings.Audio.Volume = e.newValue; OnAnyChanged?.Invoke(); }
        private void AudioGameChanged(ChangeEvent<float> e)
            { _gameData.Settings.Audio.Game = e.newValue; OnAnyChanged?.Invoke(); }
        private void AudioUIChanged(ChangeEvent<float> e)
            { _gameData.Settings.Audio.UI = e.newValue; OnAnyChanged?.Invoke(); }
        
        private void GraphicsFramerateTargetChanged(ChangeEvent<Enum> e)
            { _gameData.Settings.Graphics.FramerateTarget = (FramerateTarget)e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsFixedFramerateChanged(ChangeEvent<int> e)
            { _gameData.Settings.Graphics.FixedFramerate = e.newValue; OnAnyChanged?.Invoke(); }
        
        private void GraphicsAudioRenderChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.Audio.Render = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsAudioRenderEffectsChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.Audio.RenderEffects = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsAudioMaxDiffTimeChanged(ChangeEvent<float> e)
            { _gameData.Settings.Graphics.Audio.MaxDiffTime = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsAudioUseScrubChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.Audio.UseScrub = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsAudioScrubTimeChanged(ChangeEvent<float> e)
            { _gameData.Settings.Graphics.Audio.ScrubTime = e.newValue; OnAnyChanged?.Invoke(); }
        
        private void GraphicsEffectsRenderChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.Effects.Render = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsEffectsFramerateTargetChanged(ChangeEvent<Enum> e)
            { _gameData.Settings.Graphics.Effects.FramerateTarget = (FramerateTarget)e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsEffectsFixedFramerateChanged(ChangeEvent<int> e)
            { _gameData.Settings.Graphics.Effects.FixedFramerate = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsEffectsMaxScrubTimeChanged(ChangeEvent<float> e)
            { _gameData.Settings.Graphics.Effects.MaxScrubTime = e.newValue; OnAnyChanged?.Invoke(); }
        
        private void GraphicsPostProcessingRenderChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.PostProcessing.Render = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsPostProcessingRenderBloomChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.PostProcessing.RenderBloom = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsPostProcessingRenderChromaChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.PostProcessing.RenderChroma = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsPostProcessingRenderVignetteChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.PostProcessing.RenderVignette = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsPostProcessingRenderLensChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.PostProcessing.RenderLens = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsPostProcessingRenderGrainChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.PostProcessing.RenderGrain = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsPostProcessingRenderMotionBlurChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.PostProcessing.RenderMotionBlur = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsPostProcessingRenderColorCurvesChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.PostProcessing.RenderColorCurves = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsPostProcessingRenderLiftGammaGainChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.PostProcessing.RenderLiftGammaGain = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsPostProcessingRenderShadowsMidtonesHighlightsChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.PostProcessing.RenderShadowsMidtonesHighlights = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsPostProcessingRenderWhiteBalanceChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.PostProcessing.RenderWhiteBalance = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsPostProcessingRenderAnalogGlitchChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.PostProcessing.RenderAnalogGlitch = e.newValue; OnAnyChanged?.Invoke(); }
        private void GraphicsPostProcessingRenderDigitalGlitchChanged(ChangeEvent<bool> e)
            { _gameData.Settings.Graphics.PostProcessing.RenderDigitalGlitch = e.newValue; OnAnyChanged?.Invoke(); }
        
        private void GameEditorAutosaveChanged(ChangeEvent<bool> e)
            { _gameData.Settings.GameEditor.Autosave = e.newValue; OnAnyChanged?.Invoke(); }
        private void GameEditorAutosaveRateChanged(ChangeEvent<float> e)
            { _gameData.Settings.GameEditor.AutosaveRate = e.newValue; OnAnyChanged?.Invoke(); }
        private void GameEditorMaxAutosaveFilesChanged(ChangeEvent<int> e)
            { _gameData.Settings.GameEditor.MaxAutosaveFiles = e.newValue; OnAnyChanged?.Invoke(); }
        private void GameEditorCameraMinSizeChanged(ChangeEvent<float> e)
            { _gameData.Settings.GameEditor.CameraMinSize = e.newValue; OnAnyChanged?.Invoke(); }
        private void GameEditorCameraMaxSizeChanged(ChangeEvent<float> e)
            { _gameData.Settings.GameEditor.CameraMaxSize = e.newValue; OnAnyChanged?.Invoke(); }

        
        public void Push()
        {
            GeneralResourceParallelLoadCount.value = _gameData.Settings.General.ResourceParallelLoadCount;
            GeneralResourceWebTimeout.value = _gameData.Settings.General.ResourceWebTimeout;

            ControlsClassicControlsType.value = _gameData.Settings.Controls.ClassicControlsType;
            
            AudioVolume.value = _gameData.Settings.Audio.Volume;
            AudioGame.value = _gameData.Settings.Audio.Game;
            AudioUI.value = _gameData.Settings.Audio.UI;
            
            GraphicsFramerateTarget.value = _gameData.Settings.Graphics.FramerateTarget;
            GraphicsFixedFramerate.value = _gameData.Settings.Graphics.FixedFramerate;
            
            GraphicsAudioRender.value = _gameData.Settings.Graphics.Audio.Render;
            GraphicsAudioRenderEffects.value = _gameData.Settings.Graphics.Audio.RenderEffects;
            GraphicsAudioMaxDiffTime.value = _gameData.Settings.Graphics.Audio.MaxDiffTime;
            GraphicsAudioUseScrub.value = _gameData.Settings.Graphics.Audio.UseScrub;
            GraphicsAudioScrubTime.value = _gameData.Settings.Graphics.Audio.ScrubTime;
            
            GraphicsEffectsRender.value = _gameData.Settings.Graphics.Effects.Render;
            GraphicsEffectsFramerateTarget.value = _gameData.Settings.Graphics.Effects.FramerateTarget;
            GraphicsEffectsFixedFramerate.value = _gameData.Settings.Graphics.Effects.FixedFramerate;
            GraphicsEffectsMaxScrubTime.value = _gameData.Settings.Graphics.Effects.MaxScrubTime;
            
            GraphicsPostProcessingRender.value = _gameData.Settings.Graphics.PostProcessing.Render;
            GraphicsPostProcessingRenderBloom.value = _gameData.Settings.Graphics.PostProcessing.RenderBloom;
            GraphicsPostProcessingRenderChroma.value = _gameData.Settings.Graphics.PostProcessing.RenderChroma;
            GraphicsPostProcessingRenderVignette.value = _gameData.Settings.Graphics.PostProcessing.RenderVignette;
            GraphicsPostProcessingRenderLens.value = _gameData.Settings.Graphics.PostProcessing.RenderLens;
            GraphicsPostProcessingRenderGrain.value = _gameData.Settings.Graphics.PostProcessing.RenderGrain;
            GraphicsPostProcessingRenderMotionBlur.value = _gameData.Settings.Graphics.PostProcessing.RenderMotionBlur;
            GraphicsPostProcessingRenderColorCurves.value = _gameData.Settings.Graphics.PostProcessing.RenderColorCurves;
            GraphicsPostProcessingRenderLiftGammaGain.value = _gameData.Settings.Graphics.PostProcessing.RenderLiftGammaGain;
            GraphicsPostProcessingRenderShadowsMidtonesHighlights.value = _gameData.Settings.Graphics.PostProcessing.RenderShadowsMidtonesHighlights;
            GraphicsPostProcessingRenderWhiteBalance.value = _gameData.Settings.Graphics.PostProcessing.RenderWhiteBalance;
            GraphicsPostProcessingRenderAnalogGlitch.value = _gameData.Settings.Graphics.PostProcessing.RenderAnalogGlitch;
            GraphicsPostProcessingRenderDigitalGlitch.value = _gameData.Settings.Graphics.PostProcessing.RenderDigitalGlitch;
            
            GameEditorAutosave.value = _gameData.Settings.GameEditor.Autosave;
            GameEditorAutosaveRate.value = _gameData.Settings.GameEditor.AutosaveRate;
            GameEditorMaxAutosaveFiles.value = _gameData.Settings.GameEditor.MaxAutosaveFiles;
            GameEditorCameraMinSize.value = _gameData.Settings.GameEditor.CameraMinSize;
            GameEditorCameraMaxSize.value = _gameData.Settings.GameEditor.CameraMaxSize;
        }
        public void Pull()
        {
            _gameData.Settings.General.ResourceParallelLoadCount = GeneralResourceParallelLoadCount.value;
            _gameData.Settings.General.ResourceWebTimeout = GeneralResourceWebTimeout.value;

            _gameData.Settings.Controls.ClassicControlsType = (ClassicControlsType)ControlsClassicControlsType.value;

            _gameData.Settings.Audio.Volume = AudioVolume.value;
            _gameData.Settings.Audio.Game = AudioGame.value;
            _gameData.Settings.Audio.UI = AudioUI.value;

            _gameData.Settings.Graphics.FramerateTarget = (FramerateTarget)GraphicsFramerateTarget.value;
            _gameData.Settings.Graphics.FixedFramerate = GraphicsFixedFramerate.value;

            _gameData.Settings.Graphics.Audio.Render = GraphicsAudioRender.value;
            _gameData.Settings.Graphics.Audio.RenderEffects = GraphicsAudioRenderEffects.value;
            _gameData.Settings.Graphics.Audio.MaxDiffTime = GraphicsAudioMaxDiffTime.value;
            _gameData.Settings.Graphics.Audio.UseScrub = GraphicsAudioUseScrub.value;
            _gameData.Settings.Graphics.Audio.ScrubTime = GraphicsAudioScrubTime.value;

            _gameData.Settings.Graphics.Effects.Render = GraphicsEffectsRender.value;
            _gameData.Settings.Graphics.Effects.FramerateTarget = (FramerateTarget)GraphicsEffectsFramerateTarget.value;
            _gameData.Settings.Graphics.Effects.FixedFramerate = GraphicsEffectsFixedFramerate.value;
            _gameData.Settings.Graphics.Effects.MaxScrubTime = GraphicsEffectsMaxScrubTime.value;

            _gameData.Settings.Graphics.PostProcessing.Render = GraphicsPostProcessingRender.value;
            _gameData.Settings.Graphics.PostProcessing.RenderBloom = GraphicsPostProcessingRenderBloom.value;
            _gameData.Settings.Graphics.PostProcessing.RenderChroma = GraphicsPostProcessingRenderChroma.value;
            _gameData.Settings.Graphics.PostProcessing.RenderVignette = GraphicsPostProcessingRenderVignette.value;
            _gameData.Settings.Graphics.PostProcessing.RenderLens = GraphicsPostProcessingRenderLens.value;
            _gameData.Settings.Graphics.PostProcessing.RenderGrain = GraphicsPostProcessingRenderGrain.value;
            _gameData.Settings.Graphics.PostProcessing.RenderMotionBlur = GraphicsPostProcessingRenderMotionBlur.value;
            _gameData.Settings.Graphics.PostProcessing.RenderColorCurves = GraphicsPostProcessingRenderColorCurves.value;
            _gameData.Settings.Graphics.PostProcessing.RenderLiftGammaGain = GraphicsPostProcessingRenderLiftGammaGain.value;
            _gameData.Settings.Graphics.PostProcessing.RenderShadowsMidtonesHighlights = GraphicsPostProcessingRenderShadowsMidtonesHighlights.value;
            _gameData.Settings.Graphics.PostProcessing.RenderWhiteBalance = GraphicsPostProcessingRenderWhiteBalance.value;
            _gameData.Settings.Graphics.PostProcessing.RenderAnalogGlitch = GraphicsPostProcessingRenderAnalogGlitch.value;
            _gameData.Settings.Graphics.PostProcessing.RenderDigitalGlitch = GraphicsPostProcessingRenderDigitalGlitch.value;

            _gameData.Settings.GameEditor.Autosave = GameEditorAutosave.value;
            _gameData.Settings.GameEditor.AutosaveRate = GameEditorAutosaveRate.value;
            _gameData.Settings.GameEditor.MaxAutosaveFiles = GameEditorMaxAutosaveFiles.value;
            _gameData.Settings.GameEditor.CameraMinSize = GameEditorCameraMinSize.value;
            _gameData.Settings.GameEditor.CameraMaxSize = GameEditorCameraMaxSize.value;
        }
    }
}