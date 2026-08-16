namespace BH.GameEditor.Raw
{
    // One grammar for addressing a slot, shared with the SDK's ModificationKey.Path: dots between
    // members, square brackets around a list index or a dictionary key, and [JsonProperty] names
    // rather than C# ones. Keeping the two identical is what lets a path shown in Raw be pasted into
    // a prefab override, and vice versa.
    //
    // Two roots share one namespace, so each path starts with its own root segment ("level"/"meta").
    // Without it a field of Level and a field of LevelMeta could collide on the same string, and the
    // set of changed paths would light up the override dot in the wrong tree.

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
