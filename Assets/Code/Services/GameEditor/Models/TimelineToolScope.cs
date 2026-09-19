namespace BH.Services.GameEditor.Models
{
    // ONE SLOT PER TIMELINE, and the enum exists so the slots can be an array rather than a
    // dictionary keyed by a view. A timeline is not a value and its view is built long after the
    // service that holds its tool, so the address has to be a plain number the two agree on.
    //
    // It is NOT BottomPanelTab, even though five of the six members line up with it: Beat is the
    // Beat window's own strip, which is not in that TabView at all, and a scope must exist for a
    // surface that has no tab. TimelineToolTabResetService is the one place that maps the two, and
    // that is the whole of the coupling between them.

    /// <summary> Which timeline a tool selection belongs to. </summary>
    public enum TimelineToolScope : byte
    {
        Level = 0,
        Local = 1,
        Audio = 2,
        Events = 3,
        Prefab = 4,
        Beat = 5,
    }
}
