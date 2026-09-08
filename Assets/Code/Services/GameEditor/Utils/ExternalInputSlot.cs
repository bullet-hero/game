using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // A reflection-built form OWNS its container: GeneratorFormBuilder.Build clears it and refills
    // it with one row per parameter field. Everything a form cannot produce on its own - the native
    // file/folder pickers filling a generator's ExternalAnalysis inputs - is therefore placed by the
    // host afterwards, and "afterwards" used to mean appending, which put the folder picker BELOW
    // every value whose meaning it decides. An author filled in a name and a framerate, then found
    // the chooser at the bottom of the screen.
    //
    // Order is the whole content of this type: external inputs LEAD the form, in the order the host
    // adds them, generated rows follow. It is an insertion index rather than a second container
    // because the ordering has to hold inside ONE flex column - a wrapper would give those rows a
    // different parent and lose the spacing every "inspector-fields" row is laid out by.

    /// <summary> The head of a generator form, where the host's own external-input rows go. </summary>
    public class ExternalInputSlot
    {
        private readonly VisualElement _container;

        private int _count;

        /// <summary> How many rows are currently placed in the slot - i.e. the index the next
        /// generated row starts at. </summary>
        public int Count => _count;

        public ExternalInputSlot(VisualElement container) => _container = container;

        /// <summary> Forgets what was placed. Called whenever the form behind it is rebuilt: the
        /// builder clears the container, so the previous rows went with it. </summary>
        public void Reset() => _count = 0;

        /// <summary> Places one row after the rows already placed and above every generated one. </summary>
        public void Add(VisualElement element)
        {
            if (element == null) return;
            _container.Insert(_count++, element);
        }
    }
}
