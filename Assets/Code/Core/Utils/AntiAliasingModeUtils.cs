using BH.SDK.Models.Enums.Settings;

namespace BH.Core.Utils
{
    // A dropdown binds by INDEX, so the choices list and the selection read-back share one order here.
    // The MSAA list omits MsaaType.None on purpose (AntiAliasingType.None already says it): a stored None
    // displays as x2 and the model keeps None until the player picks something.
    public static class AntiAliasingModeUtils
    {
        /// <summary> Display names, index-aligned with the AntiAliasingType values themselves. </summary>
        public static readonly string[] TypeChoices = { "None", "MSAA", "FXAA" };

        /// <summary> Display names for the sample count, index-aligned with MsaaIndexed below -
        /// NOT with MsaaType's own values, since None is not offered. </summary>
        public static readonly string[] MsaaChoices = { "x2", "x4", "x8" };

        // The one place the UI's order is stated. MsaaToIndex/MsaaFromIndex both read it, so adding
        // a rung means editing this array and the choices above it, nothing else.
        private static readonly MsaaType[] MsaaIndexed = { MsaaType.X2, MsaaType.X4, MsaaType.X8 };

        public static string GetDisplayName(AntiAliasingType type) => TypeChoices[TypeToIndex(type)];

        public static int TypeToIndex(AntiAliasingType type)
        {
            return type switch
            {
                AntiAliasingType.None => 0,
                AntiAliasingType.Msaa => 1,
                AntiAliasingType.Fxaa => 2,
                _ => 0
            };
        }

        /// <summary> Out-of-range index resolves to None rather than throwing - a dropdown with no
        /// selection reports -1. </summary>
        public static AntiAliasingType TypeFromIndex(int index)
        {
            return index switch
            {
                0 => AntiAliasingType.None,
                1 => AntiAliasingType.Msaa,
                2 => AntiAliasingType.Fxaa,
                _ => AntiAliasingType.None
            };
        }

        public static string GetDisplayName(MsaaType type) => MsaaChoices[MsaaToIndex(type)];

        /// <summary> Index of the rung the UI shows for this count. A stored None has no rung of its
        /// own, so it shows as the default x2 - see the note on top. </summary>
        public static int MsaaToIndex(MsaaType type)
        {
            for (var i = 0; i < MsaaIndexed.Length; i++)
                if (MsaaIndexed[i] == type) return i;
            return 0;
        }

        /// <summary> Out-of-range index resolves to the default x2, which is also what an unselected
        /// dropdown's -1 means here. </summary>
        public static MsaaType MsaaFromIndex(int index)
            => index >= 0 && index < MsaaIndexed.Length ? MsaaIndexed[index] : MsaaType.X2;
    }
}
