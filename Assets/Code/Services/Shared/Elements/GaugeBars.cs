using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // Bar heights follow from the count, so they are set here; colours, widths and gaps are USS
    // (Style.uss, "gauge-bars"). Cells are pooled, so the previous colour class is always taken off first.

    /// <summary> A row of rising bars, some lit in a caller's colour: a signal-strength gauge. </summary>
    [UxmlElement("GaugeBars")]
    public partial class GaugeBars : VisualElement
    {
        public const string UssClassName = "gauge-bars";
        public const string BarUssClassName = UssClassName + "__bar";
        public const string LitUssClassName = BarUssClassName + "--lit";
        public const int DefaultSteps = 5;

        private string _colorClass;
        private int _lit;

        public GaugeBars()
        {
            AddToClassList(UssClassName);
            pickingMode = PickingMode.Ignore;
            Steps = DefaultSteps;
        }

        /// <summary> How many bars the gauge has. </summary>
        [UxmlAttribute("steps")]
        public int Steps
        {
            get => childCount;
            set
            {
                Clear();
                var steps = value < 1 ? 1 : value;
                for (var i = 0; i < steps; i++)
                {
                    var bar = new VisualElement { pickingMode = PickingMode.Ignore };
                    bar.AddToClassList(BarUssClassName);
                    bar.style.height = Length.Percent(100f * (i + 1) / steps);
                    Add(bar);
                }

                Set(_lit, _colorClass);
            }
        }

        /// <summary> Lights the first <paramref name="lit"/> bars; <paramref name="colorClass"/> colours
        /// them. </summary>
        public void Set(int lit, string colorClass)
        {
            _lit = lit;
            for (var i = 0; i < childCount; i++) this[i].EnableInClassList(LitUssClassName, i < lit);

            if (!string.IsNullOrEmpty(_colorClass)) RemoveFromClassList(_colorClass);
            _colorClass = colorClass;
            if (!string.IsNullOrEmpty(_colorClass)) AddToClassList(_colorClass);
        }
    }
}
