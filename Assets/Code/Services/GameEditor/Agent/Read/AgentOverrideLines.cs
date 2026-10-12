using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BH.Core.Services;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> The overrides of one prefab placement, one text line each. </summary>
    public static class AgentOverrideLines
    {
        private const int MaxValueChars = 160;

        private static Dictionary<int, string> _fieldNames;

        /// <summary> The overrides an id answers for: all of a placement's, or only those of one object
        /// materialized from it. False when the id is neither. </summary>
        public static bool TryBuild(IObjectScope scope, ObjectId id, out List<string> lines, out string error)
        {
            lines = null;
            error = null;
            if (scope == null || !scope.TryGetObject(id, out var obj) || obj == null)
            {
                error = $"There is no object #{id.value} in this scope.";
                return false;
            }

            PrefabObject placement;
            var filter = false;
            var inner = ObjectId.Null;
            if (obj is PrefabObject own)
            {
                placement = own;
            }
            else if (PrefabMaterializer.TryFindOwningPlacement(scope, id, out placement)
                     && PrefabRootUtils.TryGetInnerId(placement, id, out inner))
            {
                filter = true;
            }
            else
            {
                error = $"#{id.value} is neither a prefab placement nor an object materialized from one.";
                return false;
            }

            var rows = new List<ModificationKey>();
            foreach (var pair in placement.Modifications)
                if (!filter || pair.Key.ObjectId == inner) rows.Add(pair.Key);

            rows.Sort((a, b) => a.CompareTo(b));

            lines = new List<string>(rows.Count);
            foreach (var key in rows)
                lines.Add(Line(placement, key, placement.Modifications[key].Value));
            return true;
        }

        public static string FieldName(int field)
        {
            _fieldNames ??= ReadFieldNames();
            return _fieldNames.TryGetValue(field, out var name) ? name : "0x" + field.ToString("X");
        }

        // The key names the TEMPLATE's id; the copy the caller can address is ObjectIds' outer id.
        private static string Line(PrefabObject placement, ModificationKey key, object value)
        {
            var target = key.ObjectId == ObjectId.PrefabRoot ? "root" : "#" + key.ObjectId.value;
            if (key.ObjectId != ObjectId.PrefabRoot && placement.ObjectIds != null
                && placement.ObjectIds.TryGetValue(key.ObjectId, out var copy))
                target += " (copy #" + copy.value + ")";
            var index = key.Index == ModificationKey.WholeField ? string.Empty : "[" + key.Index + "]";
            return $"{target} {FieldName(key.Field)}{index} = {Show(value)}";
        }

        private static string Show(object value)
        {
            string text;
            try
            {
                text = value switch
                {
                    null => "null",
                    string s => JsonConvert.SerializeObject(s),
                    IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
                    _ => Readable(value).ToString(Formatting.None),
                };
            }
            catch (Exception)
            {
                text = value.ToString();
            }

            return text.Length <= MaxValueChars ? text : text.Substring(0, MaxValueChars) + "...";
        }

        // The form keys_get and object_get print, so an override reads like the value it replaces. Key frames
        // stay LOCAL to the placement (localFrame): a placement can be moved without its overrides changing.
        private static JToken Readable(object value)
        {
            switch (value)
            {
                case IKeyframe key:
                    return new JObject
                    {
                        ["localFrame"] = key.Frame,
                        ["ease"] = key.Ease.ToString(),
                        ["value"] = AgentObjectJson.ValueOf(key),
                    };
                case IList list:
                    var array = new JArray();
                    foreach (var item in list) array.Add(Readable(item));
                    return array;
                default:
                    try
                    {
                        return AgentValueCodec.Encode(value);
                    }
                    catch (AgentValueException)
                    {
                        return JToken.FromObject(value);
                    }
            }
        }

        private static Dictionary<int, string> ReadFieldNames()
        {
            var names = new Dictionary<int, string>();
            foreach (var field in typeof(ModificationFields).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!field.IsLiteral || field.FieldType != typeof(int)) continue;

                var number = (int)field.GetRawConstantValue();
                if (number != ModificationFields.None) names.TryAdd(number, field.Name);
            }

            return names;
        }
    }
}
