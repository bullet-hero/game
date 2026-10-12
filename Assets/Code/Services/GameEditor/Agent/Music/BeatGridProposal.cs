using System;
using System.Collections.Generic;
using System.Globalization;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Services.AudioAnalysis;
using BH.SDK.Utils;

namespace BH.Services.GameEditor.Agent.Music
{
    // Beat 0 of the segment is a downbeat (BeatMath.IsDownbeat), so the offset points at one; when beats come
    // before it inside the span, the offset steps back a bar and those beats form a pickup bar.

    /// <summary> The beat segment an analysis suggests over a range of frames: the fitted tempo as the level
    /// hears it, phased so its downbeats land on the analysed ones. </summary>
    public static class BeatGridProposal
    {
        /// <summary> One segment over [<paramref name="from"/>, <paramref name="to"/>], or null with a note
        /// when the analysis found no usable tempo. A <paramref name="window"/> range fits its own tempo
        /// from its onsets alone, so each part of a track whose tempo changes gets its own. </summary>
        public static BeatSegment Propose(AudioMap map, AgentAudioPlacement placement, int from, int to,
            List<string> notes, bool window = false)
        {
            if (to < from) throw new ArgumentException($"to ({to}) is before from ({from}).");

            var tempo = map.Tempo;
            var downbeatSeconds = map.Downbeat.Seconds;
            if (window && WindowTempo(map, placement, from, to, notes, out var own, out var ownDownbeat))
            {
                tempo = own;
                downbeatSeconds = ownDownbeat.Seconds;
            }

            if (!(tempo.Bpm > 0))
            {
                notes.Add("The analysis found no tempo, so there is nothing to propose; tap the beat in the Beat " +
                          "window or give the segment by hand.");
                return null;
            }

            var framerate = placement.Framerate;
            var bpm = (float)placement.LevelBpm(tempo.Bpm);
            var framesPerBeat = BeatMath.FramesPerBeat(bpm, framerate);
            if (bpm < LevelRules.MinBpm || bpm > LevelRules.MaxBpm || framesPerBeat < 1f)
            {
                notes.Add($"The tempo {Number(bpm)} bpm does not make a grid at {framerate} fps.");
                return null;
            }

            var perBar = Math.Max(LevelRules.MinBeatsPerBar, Math.Min(LevelRules.MaxBeatsPerBar, map.BeatsPerBar));
            var downbeat = placement.FramePosition(downbeatSeconds);
            var offset = Offset(downbeat, from, framesPerBeat, perBar);

            if (tempo.Confidence < AudioAnalysisRules.LowConfidence)
                notes.Add($"Tempo confidence is {Number(tempo.Confidence)}; check the grid against the music " +
                          "(music_play) before relying on it.");
            if (tempo.Ambiguity > AudioAnalysisRules.AmbiguityNote)
                notes.Add($"Half or double the tempo scored close (ambiguity {Number(tempo.Ambiguity)}); " +
                          $"{Number(bpm / 2f)} or {Number(bpm * 2f)} bpm may be the one that feels right.");
            if (Math.Abs(tempo.DriftMs) > AudioAnalysisRules.DriftNoteMs)
                notes.Add($"The beat drifts {Number(tempo.DriftMs)} ms across the track; one segment will slide " +
                          "off the music towards its end - split it where it does.");

            return new BeatSegment(new FrameSpan(from, to - from + 1), bpm, offset, perBar, string.Empty,
                new Color4Value());
        }

        // The whole clip's tempo is kept when the range is too sparse to fit one of its own.
        private static bool WindowTempo(AudioMap map, AgentAudioPlacement placement, int from, int to,
            List<string> notes, out AudioTempo tempo, out AudioDownbeat downbeat)
        {
            var a = placement.ClipSecondsOf(from);
            var b = placement.ClipSecondsOf(to + 1);
            tempo = AudioAnalyzer.FitWindow(map, Math.Min(a, b), Math.Max(a, b), null, out downbeat);
            if (!(tempo.Bpm > 0))
            {
                notes.Add($"f{from}-f{to} holds too few attacks for a tempo of its own; the whole clip's " +
                          $"({Number(placement.LevelBpm(map.Tempo.Bpm))} bpm) is used.");
                return false;
            }

            if (Math.Abs(tempo.Bpm - map.Tempo.Bpm) > map.Tempo.Bpm * 0.005)
                notes.Add($"The tempo is f{from}-f{to}'s own, {Number(placement.LevelBpm(tempo.Bpm))} bpm; the " +
                          $"whole clip's is {Number(placement.LevelBpm(map.Tempo.Bpm))}.");
            return true;
        }

        /// <summary> Frames from <paramref name="start"/> to beat 0 of a grid whose downbeats sit at
        /// <paramref name="downbeat"/> + k bars (fractional frames that round as <c>BeatMath</c> rounds).
        /// In (-1 bar, 1 beat): negative only when beats precede the first downbeat in the span. </summary>
        public static float Offset(double downbeat, int start, float framesPerBeat, int beatsPerBar)
        {
            var bar = (double)framesPerBeat * beatsPerBar;
            var steps = Math.Floor((start - downbeat) / bar);
            var offset = downbeat + steps * bar - start;

            // The first downbeat at or after the start; -0.5 rounds away from zero, to frame -1.
            while (offset <= -0.5) offset += bar;
            while (offset - bar > -0.5) offset -= bar;

            if (offset - framesPerBeat > -0.5) offset -= bar;
            return (float)offset;
        }

        private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
