using UnityEngine.UIElements;

namespace BH.Services.Shared.Audio
{
    // WHAT A CONTROL SOUNDS LIKE IS DECIDED BY ITS USS CLASS, never by its name and never by a
    // registration. That is the same call Style.uss' --radius-* scale makes - a rule picks the rung
    // its ROLE sits on - and it is what lets one registration on the panel root serve the whole
    // game: a button cloned into a pooled row at frame 40000 carries .btn1 exactly as one authored
    // in UXML does, so it sounds without anyone having wired it. The alternative was a subscription
    // per view, and there are over 190 view files.
    //
    // AN UNKNOWN ELEMENT IS SILENT, and that is the default the whole design rests on. A press on a
    // background, a label, a panel or a drag surface produces nothing, so the sound says "you hit
    // something pressable" rather than "you pressed".
    //
    // ORDER IS PRIORITY, because the classes compose: a close button is .btn-icon1 AND
    // .btn-icon--close, a dangerous toggle is .btn-check1 AND .btn-check-dangerous1. The more
    // specific answer is tested first, and that is the only reason this is a chain rather than a
    // dictionary.

    /// <summary> Resolves which interface sound an element's press or hover makes. </summary>
    public static class UiSoundClassifier
    {
        // A click's target is whatever leaf sat under the cursor - the Label inside a Button, the
        // image inside an icon button - so the walk goes up. It is BOUNDED because the panel root
        // is an ancestor of everything: an unbounded walk would eventually find some container
        // carrying a control class and report a press on empty space as a button.

        /// <summary> How far above the pressed element a control class is still recognised. </summary>
        public const int MaxAncestorDepth = 4;

        // Unity's own class on a TabView's header. Tabs are the one control here that is not a
        // Button and carries none of this project's classes - a Tab's header lives in the TabView
        // rather than in the Tab, so it cannot be given one in UXML either. Reaching for Unity's
        // name is what TabHeaderScroll already does for the same element and the same reason.
        private const string TabHeaderClass = "unity-tab__header";

        /// <summary> The control an event on this element belongs to, and the sound its press
        /// makes. </summary>
        // The CONTROL is handed back as well as the sound. Nothing shipped needs it now that hover
        // is gone - TryResolveClick is the whole caller - but it is what makes the walk's answer
        // checkable: which element was recognised, rather than only what it would sound like.
        //
        // A PRESS THAT DOES NOTHING MAKES NO SOUND, and that has to be checked HERE rather than at
        // each caller. UI Toolkit does not run a disabled element's own handlers, so the button
        // itself never fires - but the event still travels to the handlers on its enabled
        // ANCESTORS, and this router listens on the panel root, which is the outermost of them. So
        // a click on a greyed-out Save arrived with `target` set to that button and sounded exactly
        // like one that worked. `enabledInHierarchy`, not `enabledSelf`: a control inside a
        // disabled panel is just as unpressable as one disabled directly, and BusyButtonView greys
        // whole rows that way.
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

        // Everything below reads classes and nothing else - no type test. A Button subclass
        // (HintTooltipButton), a Button styled as a toggle (.btn-check1) and a plain Button are all
        // answered by what they were given to wear, which is what keeps this from having to know
        // the project's element types.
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

            // A Button used as a two-state control, and the real Toggle beside it. A Toggle's press
            // lands on its checkmark, which carries none of these classes - but the checkmark is two
            // levels below the Toggle itself, so the ancestor walk reaches `toggle1` and no separate
            // event is needed. Answering a Toggle off its ChangeEvent<bool> instead is what made the
            // game click on its own at boot: SettingsView's Push() writes every control from the
            // settings file, and a written value raises the same change a press does.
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
