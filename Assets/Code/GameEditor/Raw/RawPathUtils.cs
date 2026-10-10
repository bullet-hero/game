namespace BH.GameEditor.Raw
{
    // Grammar: dots between members, brackets around a list index or dictionary key, [JsonProperty] names. It
    // answers to nothing outside this folder, so nothing elsewhere reports a change. Each path starts with
    // its root segment ("level"/"meta"): the two roots share one namespace and fields could collide.

    /// <summary> Builds the dotted/indexed address of a Raw node. </summary>
    public static class RawPathUtils
    {
        public static string Member(string parentPath, string jsonName)
        {
            return string.IsNullOrEmpty(parentPath) ? jsonName : parentPath + "." + jsonName;
        }

        public static string Item(string parentPath, object key)
        {
            return parentPath + "[" + key + "]";
        }

        public static string Index(object key)
        {
            return "[" + key + "]";
        }
    }
}
