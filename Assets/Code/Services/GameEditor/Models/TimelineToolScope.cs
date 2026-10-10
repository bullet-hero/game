namespace BH.Services.GameEditor.Models
{
    // One slot per timeline, so slots are an array rather than a dictionary keyed by a view. Not
    // BottomPanelTab: Beat is not in that TabView. TimelineToolTabResetService is the one place mapping them.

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
