using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;

namespace BH.GameEditor.Base
{
    // WHAT AN OPERATION DID, IN NUMBERS, and deliberately NOT a localized sentence. The name of an
    // operation is a sentence and is translated (OperationNameKey, one key per type); the DETAIL is
    // an object id, a track, a frame and a value, which say the same thing in every language and
    // cannot be written as 216 more sentences without inventing a grammar per operation. So the
    // history row and the undo console line read "Move keyframe" in the author's language and
    // "#12 "spike" - Positions - f150 -> f160" beside it in nobody's.
    //
    // A TRACK IS NAMED BY REFLECTION over ModificationFields rather than by a written table: every
    // field an operation can record already has a name there, and a hand-written map is one that
    // silently goes stale the day a field is added. The map is built once and the constants are
    // compile-time, so the cost is one reflection pass per session.
    //
    // EVERY HELPER TOLERATES MISSING DATA. A detail is a diagnostic, so an object that has already
    // been deleted, a null scope or an unnamed field degrade to the id alone rather than throwing -
    // an exception here would take down the edit itself, which is the one thing a label may not do.

    /// <summary> Formats the numbers behind an applied operation: ids, names, tracks, frames and
    /// values. See <see cref="LevelEditorOperation.Describe"/>. </summary>
    public static class OperationDetails
    {
        /// <summary> What separates the parts of one detail line. </summary>
        public const string Separator = " · ";

        private static Dictionary<int, string> _fieldNames;

        /// <summary> The ModificationFields constant's own member name, or the raw id when it has
        /// none. </summary>
        public static string Field(int modificationField)
        {
            if (modificationField == ModificationFields.None) return null;

            _fieldNames ??= BuildFieldNames();
            return _fieldNames.TryGetValue(modificationField, out var name)
                ? name
                : "0x" + modificationField.ToString("X4", CultureInfo.InvariantCulture);
        }

        /// <summary> An object as <c>#12 "name"</c>, or <c>#12</c> when the scope no longer holds
        /// it - which is the ordinary case for a delete, whose detail is built after the object is
        /// gone. </summary>
        public static string Object(IObjectScope scope, ObjectId objectId)
        {
            var id = "#" + objectId.value.ToString(CultureInfo.InvariantCulture);
            if (scope == null || !scope.TryGetObject(objectId, out var obj)) return id;

            var name = obj?.Name;
            return string.IsNullOrEmpty(name) ? id : id + " \"" + name + "\"";
        }

        /// <summary> A frame as <c>f150</c>, or null for <see cref="FrameRules.NoFrame"/>. </summary>
        public static string Frame(int frame)
            => frame == FrameRules.NoFrame ? null : "f" + frame.ToString(CultureInfo.InvariantCulture);

        /// <summary> A move as <c>f150 -> f160</c>, falling back to the target alone when there is
        /// no source frame. </summary>
        public static string FrameMove(int sourceFrame, int targetFrame)
        {
            var source = Frame(sourceFrame);
            var target = Frame(targetFrame);
            return source == null ? target : source + " -> " + target;
        }

        /// <summary> A span as <c>f10..f70</c> - inclusive at both ends, which is what an author
        /// reads off the timeline. </summary>
        public static string Span(FrameSpan span)
            => "f" + span.StartFrame.ToString(CultureInfo.InvariantCulture) + ".." +
               span.LastFrame.ToString(CultureInfo.InvariantCulture);

        /// <summary> One written value, invariant so a decimal point stays a point whatever the
        /// author's locale is. Null and empty both answer null, so the caller drops the part. </summary>
        public static string Value(object value)
        {
            switch (value)
            {
                case null: return null;
                case string text: return text.Length == 0 ? null : "\"" + text + "\"";
                case float single: return single.ToString("0.###", CultureInfo.InvariantCulture);
                case double d: return d.ToString("0.###", CultureInfo.InvariantCulture);
                case IFormattable formattable: return formattable.ToString(null, CultureInfo.InvariantCulture);
                default: return value.ToString();
            }
        }

        /// <summary> Joins the parts that exist, dropping the ones that answered null. </summary>
        public static string Join(params string[] parts)
        {
            if (parts == null || parts.Length == 0) return null;

            var result = (string)null;
            for (var i = 0; i < parts.Length; i++)
            {
                if (string.IsNullOrEmpty(parts[i])) continue;
                result = result == null ? parts[i] : result + Separator + parts[i];
            }
            return result;
        }

        private static Dictionary<int, string> BuildFieldNames()
        {
            var map = new Dictionary<int, string>(64);
            var fields = typeof(ModificationFields).GetFields(BindingFlags.Public | BindingFlags.Static);

            foreach (var field in fields)
            {
                if (!field.IsLiteral || field.FieldType != typeof(int)) continue;

                var id = (int)field.GetRawConstantValue();
                if (id == ModificationFields.None) continue;

                map[id] = field.Name; // a duplicate id would be a bug in the table, so last wins
            }
            return map;
        }
    }
}
