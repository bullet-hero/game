using System.Globalization;
using BH.Shared.Localization;
using UnityEngine;

namespace BH.Services.Root.Utils
{
    // The cap the engine actually holds, not the dropdown: vsync outranks targetFrameRate, and -1 reads as
    // the platform's own 30 on a phone.

    /// <summary> The frame cap in force right now, derived from the engine's own three inputs. </summary>
    public static class FramerateReadout
    {
        /// <summary> What a mobile platform runs at when targetFrameRate is left at -1. </summary>
        public const int MobileDefault = 30;

        /// <summary> Returned when nothing caps the frame rate at all. </summary>
        public const int Unlimited = 0;

        /// <summary> The cap in frames per second, or <see cref="Unlimited"/>. </summary>
        public static int Resolve(int vSyncCount, int targetFrameRate, double refreshHz, bool mobile)
        {
            if (vSyncCount > 0 && refreshHz > 0d)
                return Mathf.Max(1, (int)System.Math.Round(refreshHz / vSyncCount));

            if (targetFrameRate > 0) return targetFrameRate;

            return mobile ? MobileDefault : Unlimited;
        }

        /// <summary> The localized entry for a capped rate - "{0} fps", Smart-formatted. </summary>
        public const string CurrentKey = "settings_graphics_framerate-current";

        /// <summary> The localized entry for no cap at all. </summary>
        public const string UnlimitedKey = "settings_graphics_framerate-unlimited";

        /// <summary> The readout's text: the rate with its unit, or the word for no cap. </summary>
        public static string Format(int fps, ILocalizedText text)
            => fps == Unlimited
                ? text.Get(UnlimitedKey)
                : text.Get(CurrentKey, fps.ToString(CultureInfo.InvariantCulture));
    }
}
