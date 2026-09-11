namespace BH.GameEditor.Composites.Values
{
    /// <summary>
    /// Optional capability some IValueView&lt;T&gt; implementations (currently just
    /// Color3ValueView/Color4ValueView) have: knowing the GLOBAL frame of whatever keyframe they're
    /// currently bound to, needed to resolve/pick a ThemeRef color at the right point on the
    /// level's Theme timeline (never the level editor's scrub position - a ThemeRef value is
    /// authored per-keyframe, so its picker/preview must reflect that keyframe's own frame, not
    /// wherever the playhead happens to be - see IThemeRefPicker).
    ///
    /// Generic track-view bases that don't know their TValueViewImpl's concrete type (e.g.
    /// InspectorEventKeyValueTrackView&lt;TValue,TKeyframe,TValueViewImpl&gt;) test for this via
    /// `ValueView is IThemeRefAware` rather than adding a frame parameter to the shared
    /// IValueView&lt;T&gt;.Bind(value), which would ripple into every non-color value view
    /// (FloatValueView, Vector2ValueView, ...) that has no use for it.
    ///
    /// The frame passed here must always be GLOBAL, never local - ThemeKeyframe.Frame (what the
    /// picker compares against) is always global (Theme is a level-wide GameEvents track, not
    /// per-object), so a per-object color track (e.g. InspectorKeyColorView) must convert its own
    /// local keyframe frame via `obj.Span.ToGlobalFrame(localFrame)` before calling SetGlobalFrame -
    /// passing the raw local frame would compare against the wrong point on the Theme timeline for
    /// any object that doesn't start on the timeline's own first frame.
    /// </summary>
    public interface IThemeRefAware
    {
        void SetGlobalFrame(int globalFrame);
    }
}
