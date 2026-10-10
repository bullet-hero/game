using BH.GameEditor.Composites.Fields;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups.GameEditor;
using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    /// <summary> Converts an IFloat between radians (storage, jobs, SDK) and the author's RotationDisplayUnit
    /// (what InspectorKeyRotationView shows) - the only place it happens. Scales every numeric field of the
    /// bound variant, MinMaxStep's Step included (same unit as Min/Max). </summary>
    public static class AngleUnits
    {
        private const string DegreesSuffix = "deg";
        private const string RadiansSuffix = "rad";

        // The scalar pair is for a READOUT: the Resolved foldout spells an already-resolved angle, a plain
        // float off RectTransform2D and never an IFloat. It lives here because one place must know the unit.

        /// <summary> A resolved angle in radians, in whatever unit the inspector currently shows. </summary>
        public static float ToDisplay(float radians, EditorInterfaceSettings settings)
            => settings.RotationDisplayUnit == AngleDisplayUnit.Degrees ? radians * Mathf.Rad2Deg : radians;

        /// <summary> What that unit is called, for a caption beside the number. </summary>
        public static string UnitSuffix(EditorInterfaceSettings settings)
            => settings.RotationDisplayUnit == AngleDisplayUnit.Degrees ? DegreesSuffix : RadiansSuffix;

        /// <summary> The multiplier <see cref="ToDisplay(float, EditorInterfaceSettings)"/> applies -
        /// for a caller converting many angles per frame without re-reading the setting each time. </summary>
        public static float DisplayFactor(EditorInterfaceSettings settings)
            => settings.RotationDisplayUnit == AngleDisplayUnit.Degrees ? Mathf.Rad2Deg : 1f;

        public static IFloat ToDisplay(IFloat radians, EditorInterfaceSettings settings)
            => settings.RotationDisplayUnit == AngleDisplayUnit.Degrees ? Scale(radians, Mathf.Rad2Deg) : radians;
        public static IFloat ToRadians(IFloat display, EditorInterfaceSettings settings)
            => settings.RotationDisplayUnit == AngleDisplayUnit.Degrees ? Scale(display, Mathf.Deg2Rad) : display;

        // The field holds DISPLAY units, so the bound it clamps against is converted too: a degrees field
        // checked against a radian range would refuse everything past ~57.
        /// <summary> ValueRules' rotation bound, in whatever unit the inspector currently shows. </summary>
        public static ValueRange DisplayRange(EditorInterfaceSettings settings) =>
            settings.RotationDisplayUnit == AngleDisplayUnit.Degrees
                ? ValueRange.Of(ValueRules.MinRotation * Mathf.Rad2Deg, ValueRules.MaxRotation * Mathf.Rad2Deg, 0f, DegreesSuffix)
                : ValueRange.Of(ValueRules.MinRotation, ValueRules.MaxRotation, 0f, RadiansSuffix);

        private static IFloat Scale(IFloat value, float factor) => value switch
        {
            FloatValue v => new FloatValue(v.Value * factor),
            FloatMinMax v => new FloatMinMax(v.Min * factor, v.Max * factor),
            FloatMinMaxStep v => new FloatMinMaxStep(v.Min * factor, v.Max * factor, v.Step * factor),
            _ => value,
        };
    }
}
