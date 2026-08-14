using System;
using BH.Shared.Logging;

namespace BH.GameEditor.Composites.Fields
{
    // Every bounded editor field commits through Apply, and this is the ONLY place a clamp is
    // reported. One place because the report is a policy, not a per-field detail: an author fixing
    // twenty numbers in a row wants one switch, not twenty. Sink is what decides where the message
    // goes (BHLogger by default, the editor's own UserLogger once a scope repoints it), Enabled is
    // the blunt off switch - clamping itself never stops, only the telling.
    //
    // Snapping is deliberately NOT reported. A step is the field's own resolution, so landing on a
    // multiple of it is the control working; only leaving the interval is the author being told
    // something they could not otherwise see.

    /// <summary> The single clamp-and-report funnel for every bounded editor field. </summary>
    public static class ValueClampReporter
    {
        /// <summary> Where a clamp report goes. Null silences it exactly like <see cref="Enabled"/> false. </summary>
        public static Action<string> Sink = message => BHLogger.LogWarning(message, memberNameManual: nameof(ValueClampReporter));

        /// <summary> Master switch for reporting. Clamping is unaffected. </summary>
        public static bool Enabled = true;

        /// <summary>
        /// Clamps <paramref name="raw"/> into <paramref name="range"/>, snaps it to the range's own
        /// step, and reports the clamp (never the snap) when the value was actually outside.
        /// </summary>
        /// <param name="fieldPath">What the author sees named in the report, e.g. "Bloom.Intensity".</param>
        public static float Apply(float raw, in ValueRange range, string fieldPath)
        {
            var clamped = range.Clamp(raw);

            // Exact comparison on purpose: Clamp returns the very same float it was handed when the
            // value is already inside, so this is an identity test, not a tolerance one. An
            // Approximately here would swallow a clamp that moved the value by less than epsilon.
            if (clamped != raw && Enabled)
                Sink?.Invoke($"{fieldPath} clamped {raw} -> {clamped} {range.Describe()}");

            return range.Snap(clamped);
        }

        /// <summary> Integer counterpart - same funnel, so both share the switch and the wording. </summary>
        public static int ApplyInt(int raw, in ValueRange range, string fieldPath) =>
            (int)Math.Round(Apply(raw, range, fieldPath), MidpointRounding.AwayFromZero);
    }
}
