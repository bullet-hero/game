using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.SDK.Generators;
using BH.SDK.Generators.External;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.Shared;
using BH.Shared.Logging;
using UnityEngine;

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
        private readonly RegistryManager _registryManager;
        private readonly AudioWaveformCache _waveformCache = new();

        public GeneratorExternalInputsService(GameData gameData, RegistryManager registryManager)
        {
            _gameData = gameData;
            _registryManager = registryManager;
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

            if (parameters is IWaveformInput waveform && TryFillPeaks(waveform))
                supplied.Add($"{waveform.Peaks.Length} waveform peaks");

            if (parameters is IBeatFramesInput beats && TryFillBeats(beats))
                supplied.Add($"{beats.BeatFrames.Length} beat frames");

            if (parameters is IPixelTextureInput image && TryFillTexture(image))
                supplied.Add($"{image.Texture.Width}x{image.Texture.Height} image");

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

        // There is no beat detector here, and adding one would mean shipping DSP nobody asked for.
        // Markers are what an author already places on the beat by hand (or imports from another
        // editor), so they are the beat grid this project actually has.
        private bool TryFillBeats(IBeatFramesInput input)
        {
            if (!_gameData.ValidLevel) return false;

            var markers = _gameData.Level.Game.Events.Markers;
            if (markers == null || markers.Count == 0) return false;

            var frames = new int[markers.Count];
            for (var i = 0; i < markers.Count; i++) frames[i] = markers[i].Frame;

            input.BeatFrames = frames;
            return true;
        }

        private bool TryFillTexture(IPixelTextureInput input)
        {
            if (input.Source.value == TextureResourceId.NullValue) return false;
            if (!_registryManager.Textures.Indexes.TryGetValue(input.Source, out var entry)) return false;
            if (entry.Item2 is not Texture2D texture) return false;

            try
            {
                input.Texture = ToPixelTexture(texture);
                return input.Texture != null;
            }
            catch (UnityException exception)
            {
                // An unreadable texture (Read/Write disabled on import) throws rather than returning
                // null. That is an import setting on the author's own asset, not a bug here.
                BHLogger.LogWarning<GeneratorExternalInputsService>(
                    $"Texture {input.Source.value} is not readable: {exception.Message}");
                return false;
            }
        }

        // BulletHeroSDK.UnityExtensions already has exactly this conversion (ResourceExtensions
        // .ToPixelTexture), but this assembly does not reference that asmdef and only the author
        // adds assembly references (project Rule 5). Six lines here beats blocking on that; if the
        // reference is ever added, delete this and call the extension instead.
        private static PixelTexture ToPixelTexture(Texture2D texture)
        {
            var source = texture.GetPixels32();
            var pixels = new Pixel[source.Length];
            for (var i = 0; i < source.Length; i++)
            {
                var color = source[i];
                pixels[i] = new Pixel(color.r, color.g, color.b, color.a);
            }
            return new PixelTexture(texture.width, texture.height, pixels);
        }

        private AudioResourceId FirstTrackResource()
        {
            foreach (var track in _gameData.Level.Audio.Tracks.Values)
                if (track.AudioResourceId.value != AudioResourceId.NullValue)
                    return track.AudioResourceId;
            return AudioResourceId.Null;
        }
    }
}
