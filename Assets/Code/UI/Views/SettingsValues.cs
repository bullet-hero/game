using System;
using BHSDK.Models;
using BHSDK.Models.Enum.Settings;
using Core;
using UnityEngine.UIElements;

namespace UI.Views
{
    public class SettingsValues
    {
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
        
        public SettingsValues(VisualElement root)
        {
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
        
        private static void GeneralResourceParallelLoadCountChanged(ChangeEvent<int> e)
            => Game.Settings.General.ResourceParallelLoadCount = e.newValue;
        private static void GeneralResourceWebTimeoutChanged(ChangeEvent<float> e)
            => Game.Settings.General.ResourceWebTimeout = e.newValue;
        private static void ControlsClassicControlsTypeChanged(ChangeEvent<Enum> e)
            => Game.Settings.Controls.ClassicControlsType = (ClassicControlsType)e.newValue;
        
        private static void AudioVolumeChanged(ChangeEvent<float> e)
            => Game.Settings.Audio.Volume = e.newValue;
        private static void AudioGameChanged(ChangeEvent<float> e)
            => Game.Settings.Audio.Game = e.newValue;
        private static void AudioUIChanged(ChangeEvent<float> e)
            => Game.Settings.Audio.UI = e.newValue;
        
        private static void GraphicsFramerateTargetChanged(ChangeEvent<Enum> e)
            => Game.Settings.Graphics.FramerateTarget = (FramerateTarget)e.newValue;
        private static void GraphicsFixedFramerateChanged(ChangeEvent<int> e)
            => Game.Settings.Graphics.FixedFramerate = e.newValue;
        
        private static void GraphicsAudioRenderChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.Audio.Render = e.newValue;
        private static void GraphicsAudioRenderEffectsChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.Audio.RenderEffects = e.newValue;
        private static void GraphicsAudioMaxDiffTimeChanged(ChangeEvent<float> e)
            => Game.Settings.Graphics.Audio.MaxDiffTime = e.newValue;
        private static void GraphicsAudioUseScrubChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.Audio.UseScrub = e.newValue;
        private static void GraphicsAudioScrubTimeChanged(ChangeEvent<float> e)
            => Game.Settings.Graphics.Audio.ScrubTime = e.newValue;
        
        private static void GraphicsEffectsRenderChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.Effects.Render = e.newValue;
        private static void GraphicsEffectsFramerateTargetChanged(ChangeEvent<Enum> e)
            => Game.Settings.Graphics.Effects.FramerateTarget = (FramerateTarget)e.newValue;
        private static void GraphicsEffectsFixedFramerateChanged(ChangeEvent<int> e)
            => Game.Settings.Graphics.Effects.FixedFramerate = e.newValue;
        private static void GraphicsEffectsMaxScrubTimeChanged(ChangeEvent<float> e)
            => Game.Settings.Graphics.Effects.MaxScrubTime = e.newValue;
        
        private static void GraphicsPostProcessingRenderChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.PostProcessing.Render = e.newValue;
        private static void GraphicsPostProcessingRenderBloomChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.PostProcessing.RenderBloom = e.newValue;
        private static void GraphicsPostProcessingRenderChromaChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.PostProcessing.RenderChroma = e.newValue;
        private static void GraphicsPostProcessingRenderVignetteChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.PostProcessing.RenderVignette = e.newValue;
        private static void GraphicsPostProcessingRenderLensChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.PostProcessing.RenderLens = e.newValue;
        private static void GraphicsPostProcessingRenderGrainChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.PostProcessing.RenderGrain = e.newValue;
        private static void GraphicsPostProcessingRenderMotionBlurChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.PostProcessing.RenderMotionBlur = e.newValue;
        private static void GraphicsPostProcessingRenderColorCurvesChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.PostProcessing.RenderColorCurves = e.newValue;
        private static void GraphicsPostProcessingRenderLiftGammaGainChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.PostProcessing.RenderLiftGammaGain = e.newValue;
        private static void GraphicsPostProcessingRenderShadowsMidtonesHighlightsChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.PostProcessing.RenderShadowsMidtonesHighlights = e.newValue;
        private static void GraphicsPostProcessingRenderWhiteBalanceChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.PostProcessing.RenderWhiteBalance = e.newValue;
        private static void GraphicsPostProcessingRenderAnalogGlitchChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.PostProcessing.RenderAnalogGlitch = e.newValue;
        private static void GraphicsPostProcessingRenderDigitalGlitchChanged(ChangeEvent<bool> e)
            => Game.Settings.Graphics.PostProcessing.RenderDigitalGlitch = e.newValue;
        
        private static void GameEditorAutosaveChanged(ChangeEvent<bool> e)
            => Game.Settings.GameEditor.Autosave = e.newValue;
        private static void GameEditorAutosaveRateChanged(ChangeEvent<float> e)
            => Game.Settings.GameEditor.AutosaveRate = e.newValue;
        private static void GameEditorMaxAutosaveFilesChanged(ChangeEvent<int> e)
            => Game.Settings.GameEditor.MaxAutosaveFiles = e.newValue;
        private static void GameEditorCameraMinSizeChanged(ChangeEvent<float> e)
            => Game.Settings.GameEditor.CameraMinSize = e.newValue;
        private static void GameEditorCameraMaxSizeChanged(ChangeEvent<float> e)
            => Game.Settings.GameEditor.CameraMaxSize = e.newValue;
        
        public void Push(UserSettings userSettings)
        {
            GeneralResourceParallelLoadCount.value = userSettings.General.ResourceParallelLoadCount;
            GeneralResourceWebTimeout.value = userSettings.General.ResourceWebTimeout;

            ControlsClassicControlsType.value = userSettings.Controls.ClassicControlsType;
            
            AudioVolume.value = userSettings.Audio.Volume;
            AudioGame.value = userSettings.Audio.Game;
            AudioUI.value = userSettings.Audio.UI;
            
            GraphicsFramerateTarget.value = userSettings.Graphics.FramerateTarget;
            GraphicsFixedFramerate.value = userSettings.Graphics.FixedFramerate;
            
            GraphicsAudioRender.value = userSettings.Graphics.Audio.Render;
            GraphicsAudioRenderEffects.value = userSettings.Graphics.Audio.RenderEffects;
            GraphicsAudioMaxDiffTime.value = userSettings.Graphics.Audio.MaxDiffTime;
            GraphicsAudioUseScrub.value = userSettings.Graphics.Audio.UseScrub;
            GraphicsAudioScrubTime.value = userSettings.Graphics.Audio.ScrubTime;
            
            GraphicsEffectsRender.value = userSettings.Graphics.Effects.Render;
            GraphicsEffectsFramerateTarget.value = userSettings.Graphics.Effects.FramerateTarget;
            GraphicsEffectsFixedFramerate.value = userSettings.Graphics.Effects.FixedFramerate;
            GraphicsEffectsMaxScrubTime.value = userSettings.Graphics.Effects.MaxScrubTime;
            
            GraphicsPostProcessingRender.value = userSettings.Graphics.PostProcessing.Render;
            GraphicsPostProcessingRenderBloom.value = userSettings.Graphics.PostProcessing.RenderBloom;
            GraphicsPostProcessingRenderChroma.value = userSettings.Graphics.PostProcessing.RenderChroma;
            GraphicsPostProcessingRenderVignette.value = userSettings.Graphics.PostProcessing.RenderVignette;
            GraphicsPostProcessingRenderLens.value = userSettings.Graphics.PostProcessing.RenderLens;
            GraphicsPostProcessingRenderGrain.value = userSettings.Graphics.PostProcessing.RenderGrain;
            GraphicsPostProcessingRenderMotionBlur.value = userSettings.Graphics.PostProcessing.RenderMotionBlur;
            GraphicsPostProcessingRenderColorCurves.value = userSettings.Graphics.PostProcessing.RenderColorCurves;
            GraphicsPostProcessingRenderLiftGammaGain.value = userSettings.Graphics.PostProcessing.RenderLiftGammaGain;
            GraphicsPostProcessingRenderShadowsMidtonesHighlights.value = userSettings.Graphics.PostProcessing.RenderShadowsMidtonesHighlights;
            GraphicsPostProcessingRenderWhiteBalance.value = userSettings.Graphics.PostProcessing.RenderWhiteBalance;
            GraphicsPostProcessingRenderAnalogGlitch.value = userSettings.Graphics.PostProcessing.RenderAnalogGlitch;
            GraphicsPostProcessingRenderDigitalGlitch.value = userSettings.Graphics.PostProcessing.RenderDigitalGlitch;
            
            GameEditorAutosave.value = userSettings.GameEditor.Autosave;
            GameEditorAutosaveRate.value = userSettings.GameEditor.AutosaveRate;
            GameEditorMaxAutosaveFiles.value = userSettings.GameEditor.MaxAutosaveFiles;
            GameEditorCameraMinSize.value = userSettings.GameEditor.CameraMinSize;
            GameEditorCameraMaxSize.value = userSettings.GameEditor.CameraMaxSize;
        }
        public void Pull(UserSettings userSettings)
        {
            userSettings.General.ResourceParallelLoadCount = GeneralResourceParallelLoadCount.value;
            userSettings.General.ResourceWebTimeout = GeneralResourceWebTimeout.value;

            userSettings.Controls.ClassicControlsType = (ClassicControlsType)ControlsClassicControlsType.value;

            userSettings.Audio.Volume = AudioVolume.value;
            userSettings.Audio.Game = AudioGame.value;
            userSettings.Audio.UI = AudioUI.value;

            userSettings.Graphics.FramerateTarget = (FramerateTarget)GraphicsFramerateTarget.value;
            userSettings.Graphics.FixedFramerate = GraphicsFixedFramerate.value;

            userSettings.Graphics.Audio.Render = GraphicsAudioRender.value;
            userSettings.Graphics.Audio.RenderEffects = GraphicsAudioRenderEffects.value;
            userSettings.Graphics.Audio.MaxDiffTime = GraphicsAudioMaxDiffTime.value;
            userSettings.Graphics.Audio.UseScrub = GraphicsAudioUseScrub.value;
            userSettings.Graphics.Audio.ScrubTime = GraphicsAudioScrubTime.value;

            userSettings.Graphics.Effects.Render = GraphicsEffectsRender.value;
            userSettings.Graphics.Effects.FramerateTarget = (FramerateTarget)GraphicsEffectsFramerateTarget.value;
            userSettings.Graphics.Effects.FixedFramerate = GraphicsEffectsFixedFramerate.value;
            userSettings.Graphics.Effects.MaxScrubTime = GraphicsEffectsMaxScrubTime.value;

            userSettings.Graphics.PostProcessing.Render = GraphicsPostProcessingRender.value;
            userSettings.Graphics.PostProcessing.RenderBloom = GraphicsPostProcessingRenderBloom.value;
            userSettings.Graphics.PostProcessing.RenderChroma = GraphicsPostProcessingRenderChroma.value;
            userSettings.Graphics.PostProcessing.RenderVignette = GraphicsPostProcessingRenderVignette.value;
            userSettings.Graphics.PostProcessing.RenderLens = GraphicsPostProcessingRenderLens.value;
            userSettings.Graphics.PostProcessing.RenderGrain = GraphicsPostProcessingRenderGrain.value;
            userSettings.Graphics.PostProcessing.RenderMotionBlur = GraphicsPostProcessingRenderMotionBlur.value;
            userSettings.Graphics.PostProcessing.RenderColorCurves = GraphicsPostProcessingRenderColorCurves.value;
            userSettings.Graphics.PostProcessing.RenderLiftGammaGain = GraphicsPostProcessingRenderLiftGammaGain.value;
            userSettings.Graphics.PostProcessing.RenderShadowsMidtonesHighlights = GraphicsPostProcessingRenderShadowsMidtonesHighlights.value;
            userSettings.Graphics.PostProcessing.RenderWhiteBalance = GraphicsPostProcessingRenderWhiteBalance.value;
            userSettings.Graphics.PostProcessing.RenderAnalogGlitch = GraphicsPostProcessingRenderAnalogGlitch.value;
            userSettings.Graphics.PostProcessing.RenderDigitalGlitch = GraphicsPostProcessingRenderDigitalGlitch.value;

            userSettings.GameEditor.Autosave = GameEditorAutosave.value;
            userSettings.GameEditor.AutosaveRate = GameEditorAutosaveRate.value;
            userSettings.GameEditor.MaxAutosaveFiles = GameEditorMaxAutosaveFiles.value;
            userSettings.GameEditor.CameraMinSize = GameEditorCameraMinSize.value;
            userSettings.GameEditor.CameraMaxSize = GameEditorCameraMaxSize.value;
        }
    }
}