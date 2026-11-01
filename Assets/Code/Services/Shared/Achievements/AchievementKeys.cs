using System.Text;

namespace BH.Services.Shared.Achievements
{
    // The one derivation of every achievement string key. An id's underscores become hyphens: the key
    // grammar keeps one segment per word group (Assets/Addressables/AGENTS.md).

    /// <summary> String keys of the achievements: per entry, per group, and the screen's own. </summary>
    public static class AchievementKeys
    {
        private const string Prefix = "menu_achievements_";

        public const string Title = "menu_achievements_title";
        public const string Back = "menu_achievements_back-btn";
        public const string Summary = "menu_achievements_summary";
        public const string GroupSummary = "menu_achievements_group-summary";
        public const string Progress = "menu_achievements_progress";
        public const string UnlockedOn = "menu_achievements_unlocked-on";
        public const string HiddenName = "menu_achievements_hidden_name";
        public const string HiddenDescription = "menu_achievements_hidden_desc";
        public const string Toast = "root_achievements_unlocked-toast";

        /// <summary> An achievement's name. </summary>
        public static string Name(string id) => Prefix + Kebab(id) + "_name";

        /// <summary> An achievement's description. </summary>
        public static string Description(string id) => Prefix + Kebab(id) + "_desc";

        /// <summary> A group's heading. </summary>
        public static string Group(AchievementGroup group) => Prefix + "group_" + Kebab(group.ToString());

        // snake_case and PascalCase alike: `tutorial_done` -> `tutorial-done`, `FirstSteps` -> `first-steps`.
        private static string Kebab(string value)
        {
            var builder = new StringBuilder(value.Length + 4);
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (c == '_')
                {
                    builder.Append('-');
                    continue;
                }

                if (char.IsUpper(c))
                {
                    if (i > 0 && value[i - 1] != '_') builder.Append('-');
                    builder.Append(char.ToLowerInvariant(c));
                    continue;
                }

                builder.Append(c);
            }

            return builder.ToString();
        }
    }
}
