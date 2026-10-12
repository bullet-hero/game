using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>levelkey</c>: sets the value of a level-wide key (camera, game events, player, post
    /// processing) on a global frame. A new frame is added, then given its value. </summary>
    public sealed class LevelKeyStep : AgentStep
    {
        public string Owner;
        public string TrackName;
        public int Frame;
        public JToken Value;
        public EaseType? Ease;

        public override string Verb => "levelkey";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (RefuseInTemplate(ctx, Verb, out error)) return false;
            if (!AgentLevelTracks.TryParse(Owner, TrackName, out var track))
            {
                error = $"{Owner} has no track {TrackName}.";
                return false;
            }

            var frame = Clamp(ctx, "frame", Frame, FrameRules.MinFrame, FrameRules.MaxFrame);
            var model = AgentLevelTracks.Get(level, track);
            var existing = model.Find(frame);
            if (existing == null && model.Count >= AgentLevelTracks.MaxKeys(track))
            {
                error = $"{Owner} {TrackName} already has {AgentLevelTracks.MaxKeys(track)} keys.";
                return false;
            }

            if (track == KeyTrack.Theme && Value?.Type == JTokenType.String
                && !System.Guid.TryParse(Value.Value<string>(), out _))
            {
                if (!ThemeStep.TryFind(ctx, level, Value.Value<string>(), out var themeId, out error)) return false;
                Value = new JValue(themeId.value.ToString());
            }

            // A value track holds its first key from frame 1, so a lone later key recolours the start too.
            if (model.Count == 0 && frame > FrameRules.MinFrame && track is not (KeyTrack.Marker or KeyTrack.Checkpoint))
                ctx.Warn($"{Owner} {TrackName} had no keys, so this one at f{frame} also holds on frames 1-{frame - 1}; " +
                         "key frame 1 with the value the start should keep.");

            try
            {
                var ease = Ease ?? (existing as IKeyframe)?.Ease ?? FrameRules.DefaultEase;
                var key = AgentKeyTracks.BuildFrame(AgentLevelTracks.KeyframeTypeOf(track), Value, frame, ease);

                if (existing == null)
                {
                    var add = (ILevelKeyframeOperation)ctx.Pool.Get(LevelKeyOperationTypes.GetStructural(track));
                    add.InitAdd(frame);
                    children.Add((LevelEditorOperation)add);
                }

                var value = (ILevelKeyframeValueOperation)ctx.Pool.Get(LevelKeyValueOperationTypes.GetValue(track));
                value.Init(frame, key);
                children.Add((LevelEditorOperation)value);

                if (track == KeyTrack.CameraZoom) WarnSmallZoom(ctx, key);
                if (track == KeyTrack.CameraRotation) WarnDegreesAsRadians(ctx, "camera rotation", Frame, Value);
            }
            catch (AgentValueException exception)
            {
                var form = Read.AgentKeyForms.OfLevelTrack(track);
                error = form == null
                    ? exception.Message
                    : $"{exception.Message} A {Owner} {TrackName} value reads like " +
                      $"{form.ToString(Newtonsoft.Json.Formatting.None)} (levelkeys_get shows the forms).";
                return false;
            }

            return true;
        }

        // Zoom is the visible height in world units, not a factor; 1.5 meant as "zoom in a bit" shows a
        // fifteenth of the default view.
        private void WarnSmallZoom(AgentStepContext ctx, IFrame key)
        {
            var value = Read.AgentObjectJson.ValueOf(key);
            if (value is not JObject obj || obj["value"]?.Type is not (JTokenType.Float or JTokenType.Integer)) return;

            var height = obj["value"].Value<float>();
            if (height >= ValueRules.DefaultZoom / 4f) return;

            ctx.Warn(System.FormattableString.Invariant(
                $"camera zoom {height} at frame {Frame} shows {height} world units of height; zoom is the ") +
                     System.FormattableString.Invariant(
                         $"visible height (default {ValueRules.DefaultZoom}), not a multiplier."));
        }
    }
}
