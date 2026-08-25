using BH.GameEditor.Composites.Fields;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups.GameEditor;
using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Converts an IFloat between radians (how AngleKey.Angle is stored/processed everywhere -
    /// jobs, SDK) and the author's own EditorInterfaceSettings.RotationDisplayUnit (what
    /// InspectorKeyRotationView shows/accepts) - the only place this conversion happens, nothing
    /// else needs to know the display unit exists. Scales every numeric field of whichever IFloat
    /// variant is bound (Value/RandomMinMax/RandomMinMaxStep), including MinMaxStep's Step, since
    /// that's a granularity in the same unit as Min/Max.
    /// </summary>
    public static class AngleUnits
    {
        public static IFloat ToDisplay(IFloat radians, EditorInterfaceSettings settings)
            => settings.RotationDisplayUnit == AngleDisplayUnit.Degrees ? Scale(radians, Mathf.Rad2Deg) : radians;
        public static IFloat ToRadians(IFloat display, EditorInterfaceSettings settings)
            => settings.RotationDisplayUnit == AngleDisplayUnit.Degrees ? Scale(display, Mathf.Deg2Rad) : display;

        // The rotation field holds DISPLAY units, so the bound it clamps against has to be
        // converted too - a degrees field checked against a radian range would refuse everything
        // past ~57. Built here for the same reason the two conversions above are: this is the one
        // place that knows the display unit exists.
        /// <summary> ValueRules' rotation bound, in whatever unit the inspector currently shows. </summary>
        public static ValueRange DisplayRange(EditorInterfaceSettings settings) =>
            settings.RotationDisplayUnit == AngleDisplayUnit.Degrees
                ? ValueRange.Of(ValueRules.MinRotation * Mathf.Rad2Deg, ValueRules.MaxRotation * Mathf.Rad2Deg, 0f, "deg")
                : ValueRange.Of(ValueRules.MinRotation, ValueRules.MaxRotation, 0f, "rad");

        private static IFloat Scale(IFloat value, float factor) => value switch
        {
            FloatValue v => new FloatValue(v.Value * factor),
            FloatMinMax v => new FloatMinMax(v.Min * factor, v.Max * factor),
            FloatMinMaxStep v => new FloatMinMaxStep(v.Min * factor, v.Max * factor, v.Step * factor),
            _ => value,
        };
    }
}
