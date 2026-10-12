using System;
using System.Collections.Generic;
using System.Reflection;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Rules;
using BH.Services.GameEditor.Agent.Steps;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> The value a track's first key gets when the author adds it, in the form <c>key</c> and
    /// <c>levelkey</c> take: the editor's own empty-track default, so a copied form changes nothing on
    /// screen. A bare constructor would read visible false, speed 0, scale 0. </summary>
    public static class AgentKeyForms
    {
        private const string BuildMethod = "BuildNewKeyframe";
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly Dictionary<KeyTrack, JToken> LevelForms = new();

        /// <summary> The first key <paramref name="obj"/> would get on <paramref name="track"/>, as the
        /// editor builds it; the codec's bare form when the operation has no builder. </summary>
        public static JToken OfObjectTrack(KeyTrack track, RectObject obj)
            => Build(KeyOperationTypes.GetStructural(track, obj), obj)
               ?? AgentObjectJson.FormOf(AgentKeyTracks.KeyframeTypeOf(track, obj));

        /// <summary> The first key an empty level track gets, as the editor builds it. </summary>
        public static JToken OfLevelTrack(KeyTrack track)
        {
            lock (LevelForms)
            {
                if (LevelForms.TryGetValue(track, out var cached)) return cached?.DeepClone();
            }

            var form = Build(LevelKeyOperationTypes.GetStructural(track), new Level())
                       ?? AgentObjectJson.FormOf(AgentLevelTracks.KeyframeTypeOf(track));
            lock (LevelForms) LevelForms[track] = form;
            return form?.DeepClone();
        }

        private static JToken Build(Type operationType, object owner)
        {
            var method = FindBuilder(operationType, owner.GetType());
            if (method == null) return null;

            try
            {
                var operation = Activator.CreateInstance(operationType);
                return method.Invoke(operation, new[] { owner, FrameRules.MinFrame }) is IFrame key
                    ? AgentObjectJson.ValueOf(key)
                    : null;
            }
            catch (TargetInvocationException)
            {
                return null;
            }
        }

        private static MethodInfo FindBuilder(Type operationType, Type ownerType)
        {
            for (var type = operationType; type != null; type = type.BaseType)
            {
                foreach (var method in type.GetMethods(Instance | BindingFlags.DeclaredOnly))
                {
                    if (method.Name != BuildMethod || method.IsAbstract) continue;

                    var parameters = method.GetParameters();
                    if (parameters.Length == 2 && parameters[0].ParameterType.IsAssignableFrom(ownerType)
                                               && parameters[1].ParameterType == typeof(int))
                        return method;
                }
            }

            return null;
        }
    }
}
