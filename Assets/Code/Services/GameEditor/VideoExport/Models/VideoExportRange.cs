namespace BH.Services.GameEditor.VideoExport.Models
{
    /// <summary> Which part of the level an export renders. </summary>
    public enum VideoExportRange : byte
    {
        /// <summary> From the timeline's first frame to its end boundary. </summary>
        WholeLevel = 0,

        /// <summary> The editor's loop range, read before the export turns the loop off. </summary>
        LoopRange = 1,

        /// <summary> <see cref="VideoExportSettings.StartFrame"/> to <see cref="VideoExportSettings.EndBoundary"/>. </summary>
        Custom = 2,
    }
}
