using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // GeneratorFormBuilder.Build owns its container, so the host's external inputs (native pickers) must LEAD
    // the form as an insertion index in ONE flex column: appending put the folder picker below the values it
    // decides, and a wrapper would lose the "inspector-fields" row spacing.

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
