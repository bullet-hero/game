namespace BH.GameEditor.Composites.Values
{
    /// <summary>
    /// Optional capability (Color3/Color4ValueView): the GLOBAL frame of the bound keyframe, to resolve a
    /// ThemeRef on the level-wide Theme track (never the playhead; per-object tracks use Span.ToGlobalFrame).
    /// </summary>
    public interface IThemeRefAware
    {
        void SetGlobalFrame(int globalFrame);
    }
}
