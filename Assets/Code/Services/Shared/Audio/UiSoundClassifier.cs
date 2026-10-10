using UnityEngine.UIElements;

namespace BH.Services.Shared.Audio
{
    // What a control sounds like is its USS CLASS, never its name or a registration; an unknown element is
    // silent. ORDER IS PRIORITY: classes compose (.btn-icon1 + .btn-icon--close), the specific one is tested
    // first - hence a chain, not a dictionary. Why: Docs/Architecture/INTERFACE_SOUND.md

    /// <summary> Resolves which interface sound an element's press or hover makes. </summary>
    public static class UiSoundClassifier
    {
        // The click target is a leaf (the Label in a Button), so the walk goes up. BOUNDED: the panel root
        // is an ancestor of everything, and an unbounded walk would report empty space as a button.

        /// <summary> How far above the pressed element a control class is still recognised. </summary>
        public const int MaxAncestorDepth = 4;

        // Unity's own class: a Tab header lives in the TabView, so it cannot wear a project class in UXML.
        private const string TabHeaderClass = "unity-tab__header";
        // A press that does nothing makes NO sound, checked HERE: a disabled element's own handlers do not
        // run, but the event still reaches the enabled ancestors (the router sits on the root), hence
        // `enabledInHierarchy` - BusyButtonView greys whole rows.

        /// <summary> The control an event on this element belongs to, and the sound its press
        /// makes. </summary>
        // `enabledInHierarchy`, not `enabledSelf`: BusyButtonView greys whole rows.
        public static bool TryResolveControl(VisualElement element, out VisualElement control,
            out UiSound sound)
        {
            var current = element;

            for (var depth = 0; depth <= MaxAncestorDepth && current != null; depth++)
            {
                if (TryResolveExact(current, out sound))
                {
                    control = current.enabledInHierarchy ? current : null;
                    return control != null;
                }

                current = current.parent;
            }

            control = null;
            sound = default;
            return false;
        }

        /// <summary> The sound a press on this element makes, if any. </summary>
        public static bool TryResolveClick(VisualElement element, out UiSound sound) =>
            TryResolveControl(element, out _, out sound);

        // Reads classes only, no type test: a Button subclass, a toggle-styled Button and a plain Button
        // are answered by what they wear.
        private static bool TryResolveExact(VisualElement element, out UiSound sound)
        {
            // Closing outranks the icon button it is drawn as.
            if (element.ClassListContains("btn-icon--close"))
            {
                sound = UiSound.Close;
                return true;
            }

            // Destructive outranks both the button and the checked-button it is drawn as.
            if (element.ClassListContains("btn-dangerous1") ||
                element.ClassListContains("btn-check-dangerous1"))
            {
                sound = UiSound.Drop;
                return true;
            }

            // Choosing one of several.
            if (element.ClassListContains("context-menu-item") ||
                element.ClassListContains(TabHeaderClass))
            {
                sound = UiSound.Select;
                return true;
            }

            // A real Toggle's press lands on its checkmark, two levels below `toggle1`, so the ancestor walk
            // reaches it. Never answer off ChangeEvent<bool>: SettingsView.Push() raises it at boot.
            if (element.ClassListContains("btn-check1") || element.ClassListContains("toggle1"))
            {
                sound = UiSound.Switch;
                return true;
            }

            if (element.ClassListContains("btn1") ||
                element.ClassListContains("btn-text1") ||
                element.ClassListContains("btn-icon1") ||
                element.ClassListContains("btn-safe1") ||
                element.ClassListContains("hint-btn"))
            {
                sound = UiSound.Click;
                return true;
            }

            sound = default;
            return false;
        }
    }
}
