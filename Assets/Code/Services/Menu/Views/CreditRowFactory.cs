using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Menu.Views
{
    // Shared row/header/link building for the two credits modals (LevelAuthorsView,
    // LevelLicensesView). They show different data - people vs. licensed works - but the same shape:
    // a title, a details line, and an openable url. Keeping the shape in one place is what stops
    // the two screens from drifting into looking like different products.

    /// <summary> The visual vocabulary of the credits modals. </summary>
    public static class CreditRowFactory
    {
        public static Label CreateHeader(string text, int fontSize)
        {
            var label = new Label(text);
            label.AddToClassList("text1");
            label.style.fontSize = fontSize;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.marginTop = 8;
            return label;
        }

        // THE SIZE IS SET ON THE TOGGLE'S OWN LABEL, not on the Foldout, and that is not a detail:
        // `.foldout1 > .unity-foldout__toggle` in the shared sheet sets `font-size` directly, and a
        // direct rule beats a value inherited from the parent however large the parent's is. Setting
        // it inline on the label wins over both.

        /// <summary> A collapsible credits heading. <paramref name="expanded"/> is its state when the
        /// modal opens - it is rebuilt on every Show, so nothing here is remembered. </summary>
        public static Foldout CreateFoldoutHeader(string text, int fontSize, bool expanded)
        {
            var foldout = new Foldout { text = text, value = expanded };
            foldout.AddToClassList("foldout1");
            foldout.style.marginTop = 8;

            var label = foldout.Q<Label>(className: Foldout.textUssClassName);
            if (label != null)
            {
                label.style.fontSize = fontSize;
                label.style.unityFontStyleAndWeight = FontStyle.Bold;
            }

            return foldout;
        }

        /// <summary> One credited entry: a title, an optional details line, and an optional url that
        /// opens when clicked. </summary>
        public static VisualElement CreateRow(string title, IReadOnlyList<string> details, string url)
        {
            var row = new VisualElement { style = { flexGrow = 0 } };
            row.AddToClassList("container1");

            var titleLabel = new Label(title);
            titleLabel.AddToClassList("text1");
            titleLabel.style.fontSize = 30;
            row.Add(titleLabel);

            var joined = JoinNonEmpty(details);
            if (!string.IsNullOrEmpty(joined))
            {
                var detailsLabel = new Label(joined);
                detailsLabel.AddToClassList("text1");
                detailsLabel.style.fontSize = 24;
                detailsLabel.style.whiteSpace = WhiteSpace.Normal;
                row.Add(detailsLabel);
            }

            if (!string.IsNullOrWhiteSpace(url))
                row.Add(CreateLink(url));

            return row;
        }

        // The url is its own element rather than one more segment of the details line, because that
        // is what makes it clickable: attribution is only actionable if a player can reach the page.
        // Runtime UI Toolkit has neither text-decoration nor cursors, so colour is the only thing
        // saying "this is a link" - which is why it is `link1` in the shared stylesheet rather than
        // a Color here: the Community tab draws the same thing and the two must not drift.
        public static Label CreateLink(string url)
        {
            var label = new Label(url);
            label.AddToClassList("text1");
            label.AddToClassList("link1");
            label.style.fontSize = 24;
            label.RegisterCallback<ClickEvent>(_ => Application.OpenURL(url));
            return label;
        }

        private static string JoinNonEmpty(IReadOnlyList<string> parts)
        {
            if (parts == null || parts.Count == 0) return string.Empty;

            var kept = new List<string>(parts.Count);
            foreach (var part in parts)
            {
                if (string.IsNullOrWhiteSpace(part)) continue;
                kept.Add(part);
            }

            return string.Join(" - ", kept);
        }
    }
}