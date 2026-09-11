using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace BH.GameEditor.Raw
{
    // One row of the Raw tree, and the only thing that knows how to reach its own value. A node is
    // built lazily by RawTreeBuilder when its parent is expanded, so the tree that exists at any
    // moment is exactly the part the author has opened - the whole level would be millions of these.
    //
    // Owner means different things per slot on purpose: for a Property it is the object carrying the
    // property, for a ListItem/DictItem it is the COLLECTION itself. That is what lets Read/Write
    // stay three lines instead of walking the path string from the root on every access.
    //
    // A node holds a live reference into the model it was built from. Whoever rebuilds that model -
    // a level load, entering or leaving Edit Mode, an operation applied from elsewhere - invalidates
    // every node, and the owner of the tree is expected to drop it whole rather than patch it.

    /// <summary> One addressable slot of the level model: a field, a collection, or one item of one. </summary>
    public sealed class RawNode
    {
        public RawNode Parent;
        public RawSlot Slot;
        public RawNodeKind Kind;

        /// <summary> Indent level, 0 for a root. </summary>
        public int Depth;

        /// <summary> What the row shows - the C# property name, or "[key]" for a collection item. </summary>
        public string Name;

        /// <summary> "v1.0" when the value's own type is a versioned aggregate root, null otherwise.
        /// Kept apart from Name so the two can be drawn differently and asserted separately. </summary>
        public string Version;

        /// <summary> Dotted/indexed address from this node's own root, built out of [JsonProperty]
        /// names - RawPathUtils' own grammar, shared with nothing since the prefab override became a
        /// number. </summary>
        public string Path;

        /// <summary> The slot's STATIC type. The value's runtime type can be narrower (a polymorphic
        /// IFloat holding a FloatValue), which is why unfolding always asks the value. </summary>
        public Type DeclaredType;

        /// <summary> The owning object for a Property, the owning collection for an item, null for a root. </summary>
        public object Owner;

        /// <summary> Set for a Property slot only. </summary>
        public PropertyInfo Property;

        /// <summary> An int index for a ListItem, the dictionary key for a DictItem, null otherwise. </summary>
        public object Key;

        /// <summary> Set for a Root slot only - a root has no owner to read itself out of. </summary>
        public object RootValue;

        public List<RawNode> Children;

        /// <summary> A Dictionary node's keys, snapshotted once when it is first expanded. Enumerating
        /// the dictionary again per chunk would be quadratic, and its order is only stable while
        /// nothing is inserted - which a Raw edit is free to do mid-expansion. </summary>
        public object[] ItemKeys;

        /// <summary> How many children are materialized so far; the rest arrive chunk by chunk. </summary>
        public int LoadedCount;

        /// <summary> How many children exist in total, known before any of them is built. </summary>
        public int TotalCount;

        public bool Expanded;

        /// <summary> A chunk is being materialized right now - the row ignores further clicks. </summary>
        public bool Loading;

        public bool IsExpandable => Kind != RawNodeKind.Leaf;
        public bool HasMore => LoadedCount < TotalCount;

        // A root is the aggregate itself - there is no slot holding it to write a replacement into,
        // and serializing a whole Level into a text field to offer the attempt is not a cheap way to
        // find that out.

        /// <summary> Collections are edited structurally (+/-), everything else textually. </summary>
        public bool IsEditable => Slot != RawSlot.Root && Kind is RawNodeKind.Leaf or RawNodeKind.Object;

        /// <summary> An item of a collection can be removed; a property cannot. </summary>
        public bool IsRemovable => Slot is RawSlot.ListItem or RawSlot.DictItem;

        public object Read()
        {
            switch (Slot)
            {
                case RawSlot.Root: return RootValue;
                case RawSlot.Property: return Property.GetValue(Owner);
                case RawSlot.ListItem: return ((IList)Owner)[(int)Key];
                case RawSlot.DictItem: return ((IDictionary)Owner)[Key];
                default: throw new ArgumentOutOfRangeException(nameof(Slot), Slot, null);
            }
        }

        /// <summary> Writes straight through, with no rule check of any kind - see this folder's own
        /// note on why Raw refuses nothing. </summary>
        public bool Write(object value)
        {
            switch (Slot)
            {
                case RawSlot.Root: return false; // a root is the aggregate itself, never replaced
                case RawSlot.Property:
                    Property.SetValue(Owner, value);
                    return true;
                case RawSlot.ListItem:
                    ((IList)Owner)[(int)Key] = value;
                    return true;
                case RawSlot.DictItem:
                    ((IDictionary)Owner)[Key] = value;
                    return true;
                default: return false;
            }
        }
    }
}
