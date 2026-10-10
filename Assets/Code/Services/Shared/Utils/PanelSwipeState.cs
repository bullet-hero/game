namespace BH.Services.Shared.Utils
{
    // One panel's state machine: press, drag, release and click are where this feature went wrong, and a
    // service needing a VisualElement is out of EditMode's reach. `Dragging` is raised by MOVEMENT, never by
    // a press, or Step refuses to animate after a click. Docs/Editor/PANELS.md

    /// <summary>
    /// A docked panel's width and the gesture acting on it, in percent of the screen. Pure state:
    /// every transition is a method here, and the service only applies the result.
    /// </summary>
    public struct PanelSwipeState
    {
        /// <summary> The width applied right now. Zero is closed. </summary>
        public float Percent;

        /// <summary> Where an animation is heading. Equal to <see cref="Percent"/> while idle. </summary>
        public float Target;

        /// <summary> What a click reopens to. Zero until a swipe has said otherwise. </summary>
        public float Remembered;

        /// <summary> The width the running drag started from; travel is measured against it. </summary>
        public float DragStart;

        /// <summary> True only between the first MOVE of a swipe and its release. </summary>
        public bool Dragging;

        public readonly bool IsOpen => Percent > 0f;

        /// <summary> Closes the panel outright, cancelling whatever it was doing. </summary>
        public void Reset()
        {
            Percent = 0f;
            Target = 0f;
            DragStart = 0f;
            Dragging = false;
        }

        /// <summary>
        /// Opens to the remembered width (or the authored default) or closes. Animated leaves the
        /// travelling to <see cref="Step"/>; otherwise it lands at once.
        /// </summary>
        public void SetOpen(bool open, PanelRange range, bool animated)
        {
            Target = open ? PanelSwipeMath.ResolveOpen(Remembered, range) : 0f;
            if (!animated) Percent = Target;
        }

        /// <summary>
        /// A pointer went down on the handle: stop any running animation where it stands and
        /// remember the width the gesture is measured from. Says nothing about which gesture it is.
        /// </summary>
        public void Press()
        {
            Target = Percent;
            DragStart = Percent;
        }

        /// <summary> Total travel since the press, applied to the width the press started from. </summary>
        public void Drag(float travelPixels, float framePixels, PanelEdge edge, PanelRange range)
        {
            Dragging = true;
            Percent = PanelSwipeMath.Clamp(
                PanelSwipeMath.Resolve(DragStart, travelPixels, framePixels, edge), range);
            Target = Percent;
        }

        /// <summary>
        /// The swipe ended: settle where it was let go, or close under Min. A swipe that closed the panel
        /// remembers nothing new (a click reopens to the last width it was left open at).
        /// </summary>
        public void Release(PanelRange range)
        {
            Dragging = false;

            var settled = PanelSwipeMath.Release(Percent, range);
            if (settled > 0f) Remembered = settled;
            Target = settled;
        }

        /// <summary> One animation frame. Returns whether the width moved. </summary>
        public bool Step(float deltaSeconds)
        {
            if (Dragging || Percent == Target) return false;
            Percent = PanelSwipeMath.Step(Percent, Target, deltaSeconds);
            return true;
        }
    }
}
