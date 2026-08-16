using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BH.SDK.Utils;
using Newtonsoft.Json;

namespace BH.GameEditor.Raw
{
    // The Raw tree is built out of [JsonProperty] members and nothing else, which is the one decision
    // the rest of this feature hangs off: what Raw shows IS what the file holds, so a field added to
    // the SDK appears here with no code written on this side, and a field that never reaches the disk
    // never appears at all.
    //
    // Member order is sorted by C# name rather than left as GetProperties() hands it over. Reflection
    // does not contract that order - GeneratorFormBuilder already documents the same trap on
    // GetFields(), where a form silently reshuffled itself after an unrelated recompile - and a tree
    // whose rows move between sessions is unreadable.
    //
    // Expansion is CHUNKED and synchronous, and deliberately not async here: this assembly is
    // engine-agnostic and testable precisely because it does no scheduling. The caller loops
    // ExpandChunk and yields between calls (Services.GameEditor's RawView), so the yielding policy
    // lives with the thing that owns a frame.

    /// <summary> Builds Raw nodes on demand out of a level model's [JsonProperty] members. </summary>
    public sealed class RawTreeBuilder
    {
        private readonly Dictionary<Type, RawMember[]> _members = new();

        /// <summary> Makes a collapsed root over an aggregate the tree is opened on. </summary>
        public RawNode BuildRoot(string name, string path, object value)
        {
            return new RawNode
            {
                Parent = null,
                Slot = RawSlot.Root,
                Kind = ResolveKind(value?.GetType(), value),
                Depth = 0,
                Name = name,
                Version = RawVersionUtils.Resolve(value?.GetType()),
                Path = path,
                DeclaredType = value?.GetType(),
                RootValue = value,
            };
        }

        /// <summary> Materializes up to <paramref name="count"/> more children, returning how many
        /// were actually added (0 means the node is fully loaded). </summary>
        public int ExpandChunk(RawNode node, int count)
        {
            if (node == null || !node.IsExpandable) return 0;
            if (count <= 0) return 0;

            BeginExpand(node);
            if (!node.HasMore) return 0;

            var value = node.Read();
            if (value == null) return 0;

            var from = node.LoadedCount;
            var to = Math.Min(from + count, node.TotalCount);

            switch (node.Kind)
            {
                case RawNodeKind.Object:
                    AddMembers(node, value, from, to);
                    break;
                case RawNodeKind.List:
                    AddItems(node, (IList)value, from, to);
                    break;
                case RawNodeKind.Dictionary:
                    AddEntries(node, (IDictionary)value, from, to);
                    break;
            }

            node.LoadedCount = to;
            return to - from;
        }

        /// <summary> Throws away everything below a node, so the next expansion re-reads the model.
        /// This is what an edit to a collection uses - a shifted index makes every node under it a
        /// lie, and patching them one by one is how a raw editor grows a stale-cache bug. </summary>
        public static void Invalidate(RawNode node)
        {
            if (node == null) return;
            node.Children = null;
            node.ItemKeys = null;
            node.LoadedCount = 0;
            node.TotalCount = 0;
            node.Expanded = false;
        }

        /// <summary> Reference types unfold, value types do not - and that is correctness, not taste:
        /// reflection writing into a nested STRUCT property writes into a boxed copy and the edit
        /// silently disappears. A struct is therefore always edited as a whole. </summary>
        public static RawNodeKind ResolveKind(Type declaredType, object value)
        {
            var type = value?.GetType() ?? declaredType;
            if (type == null) return RawNodeKind.Leaf;
            if (value == null) return RawNodeKind.Leaf; // a null reference has nothing below it
            if (type == typeof(string) || type.IsValueType) return RawNodeKind.Leaf;
            if (type.IsArray || type.IsList()) return RawNodeKind.List;
            if (type.IsDictionary()) return RawNodeKind.Dictionary;
            return RawNodeKind.Object;
        }

        private void BeginExpand(RawNode node)
        {
            if (node.Children != null) return;

            node.Children = new List<RawNode>();
            node.LoadedCount = 0;
            node.TotalCount = 0;

            var value = node.Read();
            if (value == null) return;

            switch (node.Kind)
            {
                case RawNodeKind.Object:
                    node.TotalCount = GetMembers(value.GetType()).Length;
                    break;
                case RawNodeKind.List:
                    node.TotalCount = value is IList list ? list.Count : 0;
                    break;
                case RawNodeKind.Dictionary:
                    node.ItemKeys = CollectKeys(value as IDictionary);
                    node.TotalCount = node.ItemKeys.Length;
                    break;
            }
        }

        private void AddMembers(RawNode node, object owner, int from, int to)
        {
            var members = GetMembers(owner.GetType());
            for (var i = from; i < to; i++)
            {
                var member = members[i];
                var value = member.Property.GetValue(owner);
                node.Children.Add(new RawNode
                {
                    Parent = node,
                    Slot = RawSlot.Property,
                    Kind = ResolveKind(member.Property.PropertyType, value),
                    Depth = node.Depth + 1,
                    Name = member.Property.Name,
                    Version = RawVersionUtils.Resolve(value?.GetType()),
                    Path = RawPathUtils.Member(node.Path, member.JsonName),
                    DeclaredType = member.Property.PropertyType,
                    Owner = owner,
                    Property = member.Property,
                });
            }
        }

        private static void AddItems(RawNode node, IList list, int from, int to)
        {
            var elementType = GetElementType(list.GetType());
            for (var i = from; i < to; i++)
            {
                var value = list[i];
                node.Children.Add(new RawNode
                {
                    Parent = node,
                    Slot = RawSlot.ListItem,
                    Kind = ResolveKind(elementType, value),
                    Depth = node.Depth + 1,
                    Name = RawPathUtils.Index(i),
                    Version = RawVersionUtils.Resolve(value?.GetType()),
                    Path = RawPathUtils.Item(node.Path, i),
                    DeclaredType = elementType,
                    Owner = list,
                    Key = i,
                });
            }
        }

        private static void AddEntries(RawNode node, IDictionary dictionary, int from, int to)
        {
            var valueType = dictionary.GetType().GetDictionaryValueGenericParameterOrDefault();
            for (var i = from; i < to; i++)
            {
                var key = node.ItemKeys[i];
                var value = dictionary.Contains(key) ? dictionary[key] : null;
                node.Children.Add(new RawNode
                {
                    Parent = node,
                    Slot = RawSlot.DictItem,
                    Kind = ResolveKind(valueType, value),
                    Depth = node.Depth + 1,
                    Name = RawPathUtils.Index(key),
                    Version = RawVersionUtils.Resolve(value?.GetType()),
                    Path = RawPathUtils.Item(node.Path, key),
                    DeclaredType = valueType,
                    Owner = dictionary,
                    Key = key,
                });
            }
        }

        private static object[] CollectKeys(IDictionary dictionary)
        {
            if (dictionary == null) return Array.Empty<object>();

            var keys = new object[dictionary.Count];
            var index = 0;
            foreach (var key in dictionary.Keys)
                keys[index++] = key;
            return keys;
        }

        /// <summary> An array's element type, a List&lt;T&gt;'s T, or object for anything else that
        /// still happens to be an IList. </summary>
        private static Type GetElementType(Type collectionType)
        {
            if (collectionType.IsArray) return collectionType.GetElementType();
            return collectionType.GetListGenericParameterOrDefault() ?? typeof(object);
        }

        private RawMember[] GetMembers(Type type)
        {
            if (_members.TryGetValue(type, out var cached)) return cached;

            var members = new List<RawMember>();
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!property.CanRead || !property.CanWrite) continue;
                if (property.GetIndexParameters().Length != 0) continue;

                var attribute = property.GetCustomAttribute<JsonPropertyAttribute>();
                if (attribute?.PropertyName == null) continue;

                members.Add(new RawMember(property, attribute.PropertyName));
            }

            members.Sort(CompareMembers);
            var result = members.ToArray();
            _members[type] = result;
            return result;
        }

        private static int CompareMembers(RawMember left, RawMember right)
            => string.CompareOrdinal(left.Property.Name, right.Property.Name);

        private readonly struct RawMember
        {
            public readonly PropertyInfo Property;
            public readonly string JsonName;

            public RawMember(PropertyInfo property, string jsonName)
            {
                Property = property;
                JsonName = jsonName;
            }
        }
    }
}
