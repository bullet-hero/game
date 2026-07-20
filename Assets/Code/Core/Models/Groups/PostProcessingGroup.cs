using System;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.SDK.Models.Game;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct PostProcessingGroup : IDisposable
    {
        /// <summary> Level-wide, non-keyframed on/off switch for the whole post-processing stack
        /// (PostProcessingEvents.Active) - mostly authored/toggled from the in-game editor, resolved
        /// straight into PostProcessingFrameState.Active every frame (see BuildPostProcessingJob). </summary>
        public bool Active;

        public NativeSortedList<int, BloomKeyState> Blooms;
        public NativeSortedList<int, ChromaticAberrationKeyState> Chromatics;
        public NativeSortedList<int, VignetteKeyState> Vignettes;
        public NativeSortedList<int, LensDistortionKeyState> Lenses;
        public NativeSortedList<int, FilmGrainKeyState> Grains;
        public NativeSortedList<int, MotionBlurKeyState> MotionBlurs;
        
        public NativeSortedList<int, ColorCurvesKeyState> ColorCurveses;
        public NativeSortedList<int, LiftGammaGainKeyState> LiftGammaGains;
        public NativeSortedList<int, ShadowsMidtonesHighlightsKeyState> ShadowsMidtonesHighlightses;
        public NativeSortedList<int, WhiteBalanceKeyState> WhiteBalances;
        
        public NativeSortedList<int, AnalogGlitchKeyState> AnalogGlitches;
        public NativeSortedList<int, DigitalGlitchKeyState> DigitalGlitches;
        
        public void Add(PostProcessingEvents events, int framerate)
        {
            Active = events.Active;

            foreach (var bloom in events.Blooms)
                Blooms.Add(bloom.Frame, new BloomKeyState(bloom, framerate));
            foreach (var chromatic in events.Chromatics)
                Chromatics.Add(chromatic.Frame, new ChromaticAberrationKeyState(chromatic, framerate));
            foreach (var vignette in events.Vignettes)
                Vignettes.Add(vignette.Frame, new VignetteKeyState(vignette, framerate));
            foreach (var lens in events.Lenses)
                Lenses.Add(lens.Frame, new LensDistortionKeyState(lens, framerate));
            foreach (var grain in events.Grains)
                Grains.Add(grain.Frame, new FilmGrainKeyState(grain, framerate));
            foreach (var motionBlur in events.MotionBlurs)
                MotionBlurs.Add(motionBlur.Frame, new MotionBlurKeyState(motionBlur, framerate));
            
            foreach (var colorCurves in events.ColorCurveses)
                ColorCurveses.Add(colorCurves.Frame, new ColorCurvesKeyState(colorCurves, framerate));
            foreach (var liftGammaGain in events.LiftGammaGains)
                LiftGammaGains.Add(liftGammaGain.Frame, new LiftGammaGainKeyState(liftGammaGain, framerate));
            foreach (var shadowsMidtonesHighlights in events.ShadowsMidtonesHighlightses)
                ShadowsMidtonesHighlightses.Add(shadowsMidtonesHighlights.Frame, 
                    new ShadowsMidtonesHighlightsKeyState(shadowsMidtonesHighlights, framerate));
            foreach (var whiteBalance in events.WhiteBalances)
                WhiteBalances.Add(whiteBalance.Frame, new WhiteBalanceKeyState(whiteBalance, framerate));
            
            foreach (var analogGlitch in events.AnalogGlitches)
                AnalogGlitches.Add(analogGlitch.Frame, new AnalogGlitchKeyState(analogGlitch, framerate));
            foreach (var digitalGlitch in events.DigitalGlitches)
                DigitalGlitches.Add(digitalGlitch.Frame, new DigitalGlitchKeyState(digitalGlitch, framerate));
        }
        public void Clear()
        {
            Active = false;

            Blooms.Clear();
            Chromatics.Clear();
            Vignettes.Clear();
            Lenses.Clear();
            Grains.Clear();
            MotionBlurs.Clear();
            
            ColorCurveses.Clear();
            LiftGammaGains.Clear();
            ShadowsMidtonesHighlightses.Clear();
            WhiteBalances.Clear();
            
            AnalogGlitches.Clear();
            DigitalGlitches.Clear();
        }
        
        public PostProcessingGroup(int postProcessingCapacity)
        {
            Active = false;

            Blooms = new NativeSortedList<int, BloomKeyState>(postProcessingCapacity, Allocator.Persistent);
            Chromatics = new NativeSortedList<int, ChromaticAberrationKeyState>(postProcessingCapacity, Allocator.Persistent);
            Vignettes = new NativeSortedList<int, VignetteKeyState>(postProcessingCapacity, Allocator.Persistent);
            Lenses = new NativeSortedList<int, LensDistortionKeyState>(postProcessingCapacity, Allocator.Persistent);
            Grains = new NativeSortedList<int, FilmGrainKeyState>(postProcessingCapacity, Allocator.Persistent);
            MotionBlurs = new NativeSortedList<int, MotionBlurKeyState>(postProcessingCapacity, Allocator.Persistent);
            
            ColorCurveses = new NativeSortedList<int, ColorCurvesKeyState>(postProcessingCapacity, Allocator.Persistent);
            LiftGammaGains = new NativeSortedList<int, LiftGammaGainKeyState>(postProcessingCapacity, Allocator.Persistent);
            ShadowsMidtonesHighlightses = new NativeSortedList<int, ShadowsMidtonesHighlightsKeyState>(postProcessingCapacity, Allocator.Persistent);
            WhiteBalances = new NativeSortedList<int, WhiteBalanceKeyState>(postProcessingCapacity, Allocator.Persistent);
            
            AnalogGlitches = new NativeSortedList<int, AnalogGlitchKeyState>(postProcessingCapacity, Allocator.Persistent);
            DigitalGlitches = new NativeSortedList<int, DigitalGlitchKeyState>(postProcessingCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            Blooms.Dispose();
            Chromatics.Dispose();
            Vignettes.Dispose();
            Lenses.Dispose();
            Grains.Dispose();
            MotionBlurs.Dispose();
            ColorCurveses.Dispose();
            LiftGammaGains.Dispose();
            ShadowsMidtonesHighlightses.Dispose();
            WhiteBalances.Dispose();
            AnalogGlitches.Dispose();
            DigitalGlitches.Dispose();
        }
    }
}