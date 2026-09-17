using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.SDK.Generators;
using BH.SDK.Generators.External;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Utils;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.Shared;
using BH.Shared.Logging;
using UnityEngine;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.Services
{
    // The host half of GeneratorRequirements.ExternalAnalysis. A generator declares WHAT it needs by
    // implementing one of the SDK's input interfaces; this decides HOW that is obtained here, from
    // things only the running editor has: decoded clips, registered textures, the level's own
    // markers. The SDK deliberately carries no decoder, no FFT and no image loader.
    //
    // Everything is best-effort and silent-by-default: a generator handed nothing produces nothing
    // (see AudioWaveformGenerator), which is a better outcome than a modal error the author cannot
    // act on. What the author does see is the estimate going to zero.

    /// <summary>
    /// Fills a generator's ExternalAnalysis parameters from the running editor, right before a run.
    /// </summary>
    public class GeneratorExternalInputsService
    {
        private readonly GameData _gameData;
        private readonly ILocalizedText _text;
        private readonly RegistryManager _registryManager;
        private readonly AudioWaveformCache _waveformCache = new();
        private readonly List<int> _beatBuffer = new();

        public GeneratorExternalInputsService(GameData gameData, RegistryManager registryManager,
            ILocalizedText text)
        {
            _gameData = gameData;
            _registryManager = registryManager;
            _text = text;
        }

        /// <summary> True when this generator needs anything filled in at all - a caller uses it to
        /// decide whether to show the "external data" part of its UI. </summary>
        public static bool NeedsExternalInput(IGenerator generator)
            => generator.Requirements.HasFlag(GeneratorRequirements.ExternalAnalysis);

        /// <summary> Fills whatever the parameters object asks for. Returns a short human-readable
        /// summary of what was supplied, or null when the generator needed nothing. </summary>
        public string Fill(object parameters)
        {
            if (parameters == null) return null;

            var supplied = new List<string>();

            // Deliberately not counted as "supplied": this one is not analysis and not an input to
            // the run at all - the generator reads the real framerate off its own context. It is
            // mirrored in purely so the form can show it, so reporting it would make an
            // ExternalAnalysis summary appear for a generator that needs nothing.
            if (parameters is ICurrentFramerateInput framerate && _gameData.ValidLevel)
                framerate.CurrentFramerate = _gameData.Level.Settings.Fps;

            if (parameters is IWaveformInput waveform && TryFillPeaks(waveform))
                supplied.Add(_text.Get("editor_generators_input_peaks", waveform.Peaks.Length));

            if (parameters is IBeatFramesInput beats && TryFillBeats(beats))
                supplied.Add(_text.Get("editor_generators_input_beats", beats.BeatFrames.Length));

            if (parameters is IPixelTextureInput image && TryFillTexture(image))
                supplied.Add(_text.Get("editor_generators_input_image",
                    image.Texture.Width, image.Texture.Height));

            return supplied.Count == 0 ? null : string.Join(", ", supplied);
        }

        // The peaks the audio timeline already computed for this clip - reusing them means the bars
        // a generator draws line up with the waveform the author was looking at when they ran it.
        private bool TryFillPeaks(IWaveformInput input)
        {
            if (!_gameData.ValidLevel) return false;

            var source = input.Source.value != AudioResourceId.NullValue
                ? input.Source
                : FirstTrackResource();
            if (source.value == AudioResourceId.NullValue) return false;
            if (!_registryManager.Audios.TryGetClip(source, out var clip) || clip == null) return false;
            if (!_waveformCache.TryGetPeaks(clip, out var peaks)) return false;

            var values = new float[peaks.Max.Length];
            for (var i = 0; i < values.Length; i++)
            {
                // One bar per bucket, using whichever way the wave swung furthest - a bar chart of
                // only the positive half would read as half the loudness it actually is.
                var high = peaks.Max[i];
                var low = peaks.Min[i] < 0f ? -peaks.Min[i] : peaks.Min[i];
                values[i] = high > low ? high : low;
            }

            input.Source = source;
            input.Peaks = values;
            return values.Length > 0;
        }

        // There is still no beat detector here, and adding one would mean shipping DSP nobody asked
        // for. What the grid comes from now is the level's own tempo map (GameEvents.Beats), resolved
        // through the very same BeatMath the editor draws and snaps with - so a generator acts on
        // exactly the beats the author can see.
        //
        // Markers stay as the fallback, and not merely for old levels: they are individually placed
        // frames, which is what a section with no steady tempo (a rubato intro, a hand-tapped hit
        // list) actually is. A level carrying both gets the tempo map, since that is the one it was
        // authored against.
        private bool TryFillBeats(IBeatFramesInput input)
        {
            if (!_gameData.ValidLevel) return false;

            var events = _gameData.Level.Game.Events;
            var framerate = _gameData.Level.Settings.Fps;

            _beatBuffer.Clear();
            BeatMath.CollectBeats(events.Beats, framerate, _beatBuffer);

            if (_beatBuffer.Count > 0)
            {
                input.BeatFrames = _beatBuffer.ToArray();
                return true;
            }

            var markers = events.Markers;
            if (markers == null || markers.Count == 0) return false;

            var frames = new int[markers.Count];
            for (var i = 0; i < markers.Count; i++) frames[i] = markers[i].Frame;

            input.BeatFrames = frames;
            return true;
        }

        // Two things make this more than a GetPixels32 call. A game-defined texture is a SUB-RECT of
        // a shared atlas (RegistryManager hands back the atlas plus a uv scale/offset), so reading
        // the Texture2D whole would convert the entire 2048px atlas instead of the picked sprite.
        // And that atlas is imported without Read/Write, so GetPixels32 throws outright - which is
        // what the author hit. Both are solved by the same GPU path: blit the uv rect into a small
        // RenderTexture and read THAT back, which works regardless of the source's import settings.
        private bool TryFillTexture(IPixelTextureInput input)
        {
            if (input.Source.value == TextureResourceId.NullValue) return false;
            if (!_registryManager.Textures.Indexes.TryGetValue(input.Source, out var entry)) return false;
            if (entry.Texture is not Texture2D texture) return false;

            try
            {
                // (scale.x, scale.y, offset.z, offset.w) - see TextureRegistry.Register.
                var uv = entry.UV;
                input.Texture = ToPixelTexture(texture, new Rect(uv.z, uv.w, uv.x, uv.y));
                return input.Texture != null;
            }
            catch (Exception exception)
            {
                // Never let this take the estimate down with it: Fill runs on every keystroke in the
                // generator form, and a texture that cannot be read is a "produces nothing" case,
                // not an error the author can act on mid-edit.
                BHLogger.LogWarning<GeneratorExternalInputsService>(
                    $"Texture {input.Source.value} could not be read: {exception.Message}");
                return false;
            }
        }

        // BulletHeroSDK.UnityExtensions already has a Texture2D->PixelTexture conversion
        // (ResourceExtensions.ToPixelTexture), but this assembly does not reference that asmdef and
        // only the author adds assembly references (project Rule 5) - and it would not do the atlas
        // cropping or the unreadable-source path anyway.
        private static PixelTexture ToPixelTexture(Texture2D texture, Rect uv)
        {
            var width = Mathf.Clamp(Mathf.RoundToInt(texture.width * uv.width), 1, MaxSide);
            var height = Mathf.Clamp(Mathf.RoundToInt(texture.height * uv.height), 1, MaxSide);

            // sRGB rather than Linear, and it is a no-op today: the project renders in Gamma
            // (Docs/Issues/COLOR_SPACE_HISTORY.md), where RenderTextureReadWrite is ignored
            // entirely. What
            // it states is the INTENT this conversion has to keep - the byte in the author's image
            // becomes the byte in the object's colour, unaltered - which is what sRGB preserves and
            // Linear would silently break the day the project's colour space moved.
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            Texture2D readable = null;
            try
            {
                // Graphics.Blit's scale/offset is exactly the atlas uv rect, so the sub-rect lands
                // in the whole target - no manual pixel offsetting afterwards.
                Graphics.Blit(texture, target, new Vector2(uv.width, uv.height), new Vector2(uv.x, uv.y));

                RenderTexture.active = target;
                readable = new Texture2D(width, height, TextureFormat.RGBA32, false);
                readable.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                readable.Apply(false, false);

                var source = readable.GetPixels32();
                var pixels = new Pixel[source.Length];
                for (var i = 0; i < source.Length; i++)
                {
                    var color = source[i];
                    pixels[i] = new Pixel(color.r, color.g, color.b, color.a);
                }

                return new PixelTexture(width, height, pixels);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (readable != null) UnityEngine.Object.Destroy(readable);
            }
        }

        // The SDK caps a converted image at 256 a side anyway (ShapeObjectsGenerator.MaxSide), and
        // an atlas read back at full size is a 4-megapixel allocation on every estimate refresh.
        private const int MaxSide = 256;

        private AudioResourceId FirstTrackResource()
        {
            foreach (var track in _gameData.Level.Audio.Tracks.Values)
                if (track.AudioResourceId.value != AudioResourceId.NullValue)
                    return track.AudioResourceId;
            return AudioResourceId.Null;
        }
    }
}