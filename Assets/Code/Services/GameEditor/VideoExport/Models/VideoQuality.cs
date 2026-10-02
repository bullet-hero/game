namespace BH.Services.GameEditor.VideoExport.Models
{
    /// <summary> How an encoder trades size for fidelity; each preset maps it to its own flags
    /// (<c>FfmpegArguments</c>). A preset that is lossless by nature ignores it. </summary>
    public enum VideoQuality : byte
    {
        Draft = 0,
        Standard = 1,
        High = 2,
        Lossless = 3,
    }
}
