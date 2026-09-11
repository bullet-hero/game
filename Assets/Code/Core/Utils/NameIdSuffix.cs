namespace BH.Core.Utils
{
    // A created object is named "<Kind>_<its own id>" (GameEditor's CreateObjectOperation), and an
    // unnamed audio track is LISTED as "Track_<its own id>" (Services.GameEditor's timelines), so
    // the digits after the last underscore read as identity rather than as part of the name. A copy
    // is minted a new id and must not go on advertising the one it was made from - two objects both
    // called Shape_12 is exactly the confusion that suffix exists to prevent.
    //
    // Two things this deliberately does NOT do. It never ADDS a suffix: a copy of "intro" stays
    // "intro", since inventing one would name objects the author chose not to name. And it only
    // touches a suffix that is ENTIRELY digits - "Wave_2b" and "Boss_v2_intro" are names an author
    // wrote, and rewriting either would lose what they said.
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class NameIdSuffix
    {
        /// <summary> <paramref name="name"/> with a trailing "_&lt;digits&gt;" replaced by
        /// "_&lt;<paramref name="id"/>&gt;", or unchanged when it carries no such suffix. </summary>
        public static string Rewrite(string name, int id)
        {
            if (string.IsNullOrEmpty(name)) return name;

            var separator = name.LastIndexOf('_');
            if (separator < 0 || separator == name.Length - 1) return name;

            // char.IsDigit would accept every Unicode decimal digit, which no id is ever written in.
            for (var i = separator + 1; i < name.Length; i++)
            {
                if (name[i] < '0' || name[i] > '9') return name;
            }

            return name[..(separator + 1)] + id;
        }
    }
}
