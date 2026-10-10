using System;
using System.Collections;
using System.Reflection;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Interfaces.Primitives;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using Newtonsoft.Json;

namespace BH.GameEditor.Raw
{
    // Every method reports a refusal (fixed-size array, taken key) as a message in the row, never an
    // exception. SyncKeyProperty runs on INSERT: DictionaryAsListConverter drops the key on save and recovers
    // it from the value, so an entry filed under another key comes back elsewhere (Raw/CLAUDE.md).

    /// <summary> Insert/remove over a Raw collection node, by reflection. </summary>
    public static class RawCollectionOps
    {
        public static Type GetElementType(RawNode node)
        {
            var value = node?.Read();
            if (value == null) return null;

            var type = value.GetType();
            if (type.IsArray) return type.GetElementType();
            if (node.Kind == RawNodeKind.Dictionary) return type.GetDictionaryValueGenericParameterOrDefault();
            return type.GetListGenericParameterOrDefault();
        }

        public static Type GetKeyType(RawNode node)
        {
            if (node == null || node.Kind != RawNodeKind.Dictionary) return null;
            var type = node.Read()?.GetType();
            if (type == null || !type.IsDictionary()) return null;
            return type.GetGenericArguments()[0];
        }

        public static bool TryCreateInstance(Type type, out object instance, out string error)
        {
            instance = null;
            error = null;
            if (type == null)
            {
                error = "no type to create";
                return false;
            }

            try
            {
                instance = Activator.CreateInstance(type);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        /// <summary> Appends to a list. Arrays are refused: their length is part of the format (a
        /// ThemeData matrix is exactly 64 slots), so growing one is not an edit the format has a
        /// shape for. </summary>
        public static bool TryAppend(RawNode node, object value, out string error)
        {
            error = null;
            if (node == null || node.Kind != RawNodeKind.List)
            {
                error = "not a list";
                return false;
            }

            var collection = node.Read();
            if (collection is Array)
            {
                error = "an array has a fixed length";
                return false;
            }
            if (collection is not IList list)
            {
                error = "not a list";
                return false;
            }

            try
            {
                list.Add(value);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        public static bool ContainsKey(RawNode node, object key)
        {
            return node?.Read() is IDictionary dictionary && key != null && dictionary.Contains(key);
        }

        public static bool TryInsert(RawNode node, object key, object value, out string error)
        {
            error = null;
            if (node == null || node.Kind != RawNodeKind.Dictionary || node.Read() is not IDictionary dictionary)
            {
                error = "not a dictionary";
                return false;
            }
            if (key == null)
            {
                error = "no key";
                return false;
            }
            if (dictionary.Contains(key))
            {
                error = "key " + key + " is already taken";
                return false;
            }

            try
            {
                SyncKeyProperty(value, key);
                dictionary.Add(key, value);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        public static bool TryRemove(RawNode itemNode, out string error)
        {
            error = null;
            if (itemNode == null || !itemNode.IsRemovable)
            {
                error = "not a collection item";
                return false;
            }

            try
            {
                switch (itemNode.Slot)
                {
                    case RawSlot.ListItem:
                        if (itemNode.Owner is Array)
                        {
                            error = "an array has a fixed length";
                            return false;
                        }
                        ((IList)itemNode.Owner).RemoveAt((int)itemNode.Key);
                        return true;

                    case RawSlot.DictItem:
                        ((IDictionary)itemNode.Owner).Remove(itemNode.Key);
                        return true;

                    default:
                        error = "not a collection item";
                        return false;
                }
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        // Only the three id families a level mints are handled; anything else is typed by the author. A
        // guessed texture id is a dangling reference either way, and a typed one was at least a decision.

        /// <summary> A free key for a dictionary, or false when the author has to supply one. </summary>
        public static bool TryMintKey(RawNode node, Level level, out object key, out string error)
        {
            key = null;
            error = null;

            var keyType = GetKeyType(node);
            if (keyType == null)
            {
                error = "not a dictionary";
                return false;
            }

            if (keyType == typeof(ObjectId))
            {
                var counter = FindIdCounter(node) ?? level?.Settings;
                if (counter == null)
                {
                    error = "no id counter for this scope";
                    return false;
                }
                if (!counter.CanMintObjectIds(1))
                {
                    error = "this scope has no object id left to mint";
                    return false;
                }
                key = counter.GetNextObjectId();
                return true;
            }

            if (keyType == typeof(AudioId))
            {
                if (level == null)
                {
                    error = "no level to mint an audio id from";
                    return false;
                }
                key = level.Settings.GetNextAudioId();
                return true;
            }

            if (typeof(IPrimitiveGuid).IsAssignableFrom(keyType))
            {
                key = Activator.CreateInstance(keyType, Guid.NewGuid());
                return true;
            }

            if (typeof(IPrimitiveInt).IsAssignableFrom(keyType))
            {
                key = Activator.CreateInstance(keyType, NextFreeUserDefinedId(node));
                return true;
            }

            error = "this key type has to be entered by hand";
            return false;
        }

        /// <summary> Parses a key the author typed, through the same codec every other value uses. </summary>
        public static bool TryParseKey(RawNode node, string text, JsonSerializer serializer,
            out object key, out string error)
        {
            key = null;
            var keyType = GetKeyType(node);
            if (keyType == null)
            {
                error = "not a dictionary";
                return false;
            }
            return RawValueCodec.TryParse(text, keyType, serializer, out key, out error);
        }

        // A user-defined resource id lives in the negative range (TypedResourceId's convention), so a
        // fresh one is one below the lowest already used rather than one above the highest.
        private static int NextFreeUserDefinedId(RawNode node)
        {
            var lowest = 0;
            if (node.Read() is IDictionary dictionary)
            {
                foreach (var key in dictionary.Keys)
                {
                    if (key is IPrimitiveInt primitive && primitive.Value < lowest)
                        lowest = primitive.Value;
                }
            }
            return lowest - 1;
        }

        // The scope that owns a dictionary's ObjectId namespace: a Prefab template mints from itself,
        // everything else from the level (numbering is scope-relative, so the level's counter would hand out
        // ids already used inside).
        private static IObjectIdCounter FindIdCounter(RawNode node)
        {
            for (var current = node?.Parent; current != null; current = current.Parent)
            {
                if (current.Read() is IObjectIdCounter counter) return counter;
            }
            return null;
        }

        /// <summary> Writes the dictionary key into the value's own matching id property, so the entry
        /// survives the key-dropping serializers. </summary>
        public static void SyncKeyProperty(object value, object key)
        {
            if (value == null || key == null) return;

            var keyType = key.GetType();
            var property = FindKeyProperty(value.GetType(), keyType);
            property?.SetValue(value, key);
        }

        // Name first, type second: RectObject carries TWO ObjectId properties (its own and its
        // parent's), and picking "the one of that type" would be a coin flip that silently reparents
        // every object inserted here.
        private static PropertyInfo FindKeyProperty(Type ownerType, Type keyType)
        {
            PropertyInfo single = null;
            var ambiguous = false;

            foreach (var property in ownerType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!property.CanWrite || property.PropertyType != keyType) continue;
                if (property.GetCustomAttribute<JsonPropertyAttribute>() == null) continue;
                if (property.Name == keyType.Name) return property;

                if (single != null) ambiguous = true;
                single = property;
            }

            return ambiguous ? null : single;
        }
    }
}
