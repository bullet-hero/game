namespace BH.Core.Utils
{
    // "<Kind>_<id>" and "Track_<id>" read as identity: a copy gets a new id and must not advertise the old
    // one. Never ADDS a suffix, and only rewrites an ALL-DIGIT one ("Wave_2b" is what the author wrote).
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
