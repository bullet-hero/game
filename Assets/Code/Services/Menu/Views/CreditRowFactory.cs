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
        // Runtime UI Toolkit has neither text-decoration nor cursors, so "this is a link" has to be
        // carried by color alone.
        private static readonly Color LinkColor = new(0.35f, 0.65f, 1f);

        public static Label CreateHeader(string text, int fontSize)
        {
            var label = new Label(text);
            label.AddToClassList("text1");
            label.style.fontSize = fontSize;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.marginTop = 8;
            return label;
        }

        /// <summary> One credited entry: a title, an optional details line, and an optional url that
        /// opens when clicked. </summary>
        public static VisualElement CreateRow(string title, IReadOnlyList<string> details, string url)
        {
            var row = new VisualElement { style = { flexGrow = 0 } };
            row.AddToClassList("container1");

            var titleLabel = new Label(title);
            titleLabel.AddToClassList("text1");
            titleLabel.style.fontSize = 22;
            row.Add(titleLabel);

            var joined = JoinNonEmpty(details);
            if (!string.IsNullOrEmpty(joined))
            {
                var detailsLabel = new Label(joined);
                detailsLabel.AddToClassList("text1");
                detailsLabel.style.fontSize = 16;
                detailsLabel.style.whiteSpace = WhiteSpace.Normal;
                row.Add(detailsLabel);
            }

            if (!string.IsNullOrWhiteSpace(url))
                row.Add(CreateLink(url));

            return row;
        }

        // The url is its own element rather than one more segment of the details line, because that
        // is what makes it clickable: attribution is only actionable if a player can reach the page.
        public static Label CreateLink(string url)
        {
            var label = new Label(url);
            label.AddToClassList("text1");
            label.style.fontSize = 16;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.color = LinkColor;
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
