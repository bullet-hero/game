using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Settings;
using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Converts an IFloat between radians (how AngleKey.Angle is stored/processed everywhere -
    /// jobs, SDK) and EditorSettings.RotationDisplayUnit (what InspectorKeyRotationView shows/
    /// accepts) - the only place this conversion happens, nothing else needs to know the display
    /// unit exists. Scales every numeric field of whichever IFloat variant is bound (Value/
    /// RandomMinMax/RandomMinMaxStep), including MinMaxStep's Step, since that's a granularity in
    /// the same unit as Min/Max.
    /// </summary>
    public static class AngleUnits
    {
        public static IFloat ToDisplay(IFloat radians, EditorSettings settings)
            => settings.RotationDisplayUnit == AngleDisplayUnit.Degrees ? Scale(radians, Mathf.Rad2Deg) : radians;
        public static IFloat ToRadians(IFloat display, EditorSettings settings)
            => settings.RotationDisplayUnit == AngleDisplayUnit.Degrees ? Scale(display, Mathf.Deg2Rad) : display;

        private static IFloat Scale(IFloat value, float factor) => value switch
        {
            FloatValue v => new FloatValue(v.Value * factor),
            FloatMinMax v => new FloatMinMax(v.Min * factor, v.Max * factor),
            FloatMinMaxStep v => new FloatMinMaxStep(v.Min * factor, v.Max * factor, v.Step * factor),
            _ => value,
        };
    }
}
