using System;
using System.Collections.Generic;
using BH.SDK.Agent;
using BH.SDK.Models;

namespace BH.Services.GameEditor.Agent.Music
{
    /// <summary> What a musical time address resolves against in the open level: its beat segments as one
    /// <see cref="MusicGrid"/> and its markers by name. Built once per call; it copies what it needs.
    /// </summary>
    public static class AgentTimeContext
    {
        /// <summary> The level's grid at its framerate and its markers. </summary>
        public static TimeAddressContext Of(Level level)
            => level == null ? null : new TimeAddressContext(Grid(level), Markers(level));

        /// <summary> <see cref="Of"/> at level scope; inside a prefab template, where the level's music says
        /// nothing about a template's own frames, a context that refuses every musical time. </summary>
        public static TimeAddressContext OfScope(Level level, bool inTemplate)
            => inTemplate ? TimeAddressContext.Unavailable(TemplateHasNoMusic) : Of(level);

        /// <summary> Why a bar, beat or marker is refused inside a prefab template. </summary>
        public const string TemplateHasNoMusic = "a prefab template has no beat grid and no markers: its frames " +
                                                 "count from 1 at the template's own start, so give a frame or seconds";

        /// <summary> The level's beat segments as one bar count. </summary>
        public static MusicGrid Grid(Level level) => new(level.Game.Events.Beats, level.Settings.Fps);

        /// <summary> Marker name to global frame, ignoring case and surrounding spaces; a name used twice
        /// resolves to its earliest marker, a nameless marker to nothing. </summary>
        public static Dictionary<string, int> Markers(Level level)
        {
            var markers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var list = level.Game.Events.Markers;
            if (list == null) return markers;

            foreach (var marker in list)
            {
                var name = marker?.Name?.Trim();
                if (string.IsNullOrEmpty(name)) continue;
                if (!markers.TryGetValue(name, out var frame) || marker.Frame < frame) markers[name] = marker.Frame;
            }

            return markers;
        }
    }
}
