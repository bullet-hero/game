using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> Which level setting <c>setting</c> writes. </summary>
    public enum AgentSettingField
    {
        Framerate,
        Duration,
        Seed,
        Orientation,
    }

    /// <summary> <c>setting</c>: the level's framerate, length, random seed or orientation. </summary>
    public sealed class SettingStep : AgentStep
    {
        public AgentSettingField Field;
        public int Number;
        public LevelOrientation Orientation;

        public override string Verb => "setting";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            error = null;
            if (RefuseInTemplate(ctx, Verb, out error)) return false;

            switch (Field)
            {
                case AgentSettingField.Framerate:
                    var framerate = Clamp(ctx, "framerate", Number, FrameRules.MinFramerate, FrameRules.MaxFramerate);
                    if (framerate == level.Settings.Fps) return true;

                    var rate = ctx.Pool.Get<OpLevelSettingsFramerate>();
                    rate.Init(framerate);
                    children.Add(rate);
                    ctx.Warn("framerate: only the number changed; every object keeps its frame numbers, so the " +
                             "level now plays at other times, and \"s:\" times in this batch used the old rate.");
                    return true;
                case AgentSettingField.Duration:
                    var duration = Clamp(ctx, "duration", Number, FrameRules.MinFrameDuration,
                        FrameRules.MaxFrameDuration);
                    if (duration == level.Settings.FrameDuration) return true;

                    var length = ctx.Pool.Get<OpLevelSettingsFrameDuration>();
                    length.Init(duration);
                    children.Add(length);
                    return true;
                case AgentSettingField.Seed:
                    var seed = Clamp(ctx, "seed", Number, LevelRules.MinSeed, LevelRules.MaxValidSeed);
                    if (seed == level.Settings.Seed) return true;

                    var roll = ctx.Pool.Get<OpLevelSettingsSeed>();
                    roll.Init(seed);
                    children.Add(roll);
                    return true;
                default:
                    if (Orientation == level.Settings.Orientation) return true;

                    var orientation = ctx.Pool.Get<OpLevelSettingsOrientation>();
                    orientation.Init(Orientation);
                    children.Add(orientation);
                    return true;
            }
        }
    }
}
