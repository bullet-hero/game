namespace BH.GameEditor.Raw
{
    // One grammar for addressing a slot: dots between members, square brackets around a list index
    // or a dictionary key, and [JsonProperty] names rather than C# ones.
    //
    // IT USED TO BE SHARED WITH THE SDK'S ModificationKey.Path, and keeping the two identical was
    // what let a path shown in Raw be pasted into a prefab override and back. That address is a
    // numeric ModificationFields id now (Docs/Issues/MODIFICATION_FIELD_IDS_HISTORY.md), so this
    // grammar answers to nothing outside this folder - which is worth knowing in both directions: it
    // may change freely, and nothing elsewhere will report it if it does.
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
