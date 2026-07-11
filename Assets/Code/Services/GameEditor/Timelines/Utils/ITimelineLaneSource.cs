namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> Source of lane labels for the vertical panel. Version semantics — as above. </summary>
    public interface ITimelineLaneSource
    {
        int Version { get; }
        string GetLaneText(int lane);
    }
}