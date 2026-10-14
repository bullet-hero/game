using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Menu.Views
{
    // Classes are AchievementsStyle.uss'. A locked row is the unlocked one with a modifier class: the same
    // sprite, dimmed by the stylesheet - the atlas carries one texture per achievement, not two.

    /// <summary> The visual vocabulary of the achievements screen. </summary>
    public static class AchievementRowFactory
    {
        public const string LockedClass = "achievements-row--locked";

        public static VisualElement CreateSectionHeader(string title, string summary)
        {
            var header = new VisualElement();
            header.AddToClassList("achievements-section-header");

            var titleLabel = new Label(title);
            titleLabel.AddToClassList("text1");
            titleLabel.AddToClassList("achievements-section-title");
            header.Add(titleLabel);

            var summaryLabel = new Label(summary);
            summaryLabel.AddToClassList("text1");
            summaryLabel.AddToClassList("achievements-summary");
            header.Add(summaryLabel);

            return header;
        }

        /// <summary> One achievement. <paramref name="progress"/> is null for no bar (unlocked, or a secret),
        /// <paramref name="date"/> null for no date. </summary>
        public static VisualElement CreateRow(Sprite icon, string name, string description, bool locked,
            float? progress, string progressText, string date)
        {
            var row = new VisualElement();
            row.AddToClassList("bg3");
            row.AddToClassList("achievements-row");
            if (locked) row.AddToClassList(LockedClass);

            var image = new VisualElement();
            image.AddToClassList("achievements-icon");
            if (icon != null) image.style.backgroundImage = Background.FromSprite(icon);
            row.Add(image);

            var texts = new VisualElement();
            texts.AddToClassList("achievements-texts");
            texts.Add(CreateLabel(name, "text1", "achievements-name"));
            texts.Add(CreateLabel(description, "text1", "achievements-desc"));
            row.Add(texts);

            var state = new VisualElement();
            state.AddToClassList("achievements-state");
            if (progress.HasValue)
            {
                state.Add(CreateLabel(progressText, "text1", "achievements-progress-value"));

                var bar = new ProgressBar { lowValue = 0f, highValue = 1f, value = progress.Value };
                bar.AddToClassList("progress-bar1");
                bar.AddToClassList("achievements-progress");
                state.Add(bar);
            }

            if (date != null) state.Add(CreateLabel(date, "text1", "achievements-date"));
            row.Add(state);

            return row;
        }

        private static Label CreateLabel(string text, string style, string own)
        {
            var label = new Label(text);
            label.AddToClassList(style);
            label.AddToClassList(own);
            return label;
        }
    }
}
