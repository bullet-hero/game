namespace BH.GameEditor.Raw
{
    /// <summary> What a Raw node can be unfolded into, decided by its value's runtime type. </summary>
    public enum RawNodeKind : byte
    {
        /// <summary> Nothing below it - edited as a whole. </summary>
        Leaf = 0,
        /// <summary> A reference type, unfolded into its own [JsonProperty] members. </summary>
        Object = 1,
        /// <summary> A List&lt;T&gt; or an array, unfolded into indexed items. </summary>
        List = 2,
        /// <summary> A Dictionary&lt;K, V&gt;, unfolded into keyed items. </summary>
        Dictionary = 3,
    }

    // How a node's value is reached. Read/Write branch on this instead of null-checking Property,
    // because a collection item has no PropertyInfo of its own and a root has neither owner nor key -
    // three genuinely different accessors that would otherwise be told apart by which field happens
    // to be null.

    /// <summary> Which kind of slot a Raw node addresses in its parent. </summary>
    public enum RawSlot : byte
    {
        /// <summary> A tree root, holding its value directly. </summary>
        Root = 0,
        /// <summary> A [JsonProperty] member of the owning object. </summary>
        Property = 1,
        /// <summary> One index of the owning list or array. </summary>
        ListItem = 2,
        /// <summary> One key of the owning dictionary. </summary>
        DictItem = 3,
    }
}
