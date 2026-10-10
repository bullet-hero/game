using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Values;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> Which level metadata field <c>meta</c> writes. </summary>
    public enum AgentMetaField
    {
        Name,
        Description,
        Tags,
        Authors,
    }

    /// <summary> <c>meta</c>: the level's name, description, tags or authors. </summary>
    public sealed class MetaStep : AgentStep
    {
        public AgentMetaField Field;
        public string Plain;
        public IString Text;
        public List<string> Tags;
        public List<Author> Authors;

        public override string Verb => "meta";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            error = null;
            switch (Field)
            {
                case AgentMetaField.Name:
                    var name = ctx.Pool.Get<OpMetaLevelName>();
                    name.Init(AsText(ctx, "name", ValueRules.MaxGameString));
                    children.Add(name);
                    return true;
                case AgentMetaField.Description:
                    var description = ctx.Pool.Get<OpMetaLevelDescription>();
                    description.Init(AsText(ctx, "description", ValueRules.MaxEditorDescription));
                    children.Add(description);
                    return true;
                case AgentMetaField.Tags:
                    var tags = ctx.Pool.Get<OpMetaLevelTags>();
                    tags.Init(new List<string>(Tags ?? new List<string>()));
                    children.Add(tags);
                    return true;
                default:
                    if ((Authors?.Count ?? 0) > ResourceRules.MaxAuthors)
                    {
                        error = $"a level holds at most {ResourceRules.MaxAuthors} authors.";
                        return false;
                    }

                    var authors = ctx.Pool.Get<OpMetaLevelAuthors>();
                    authors.Init(new List<Author>(Authors ?? new List<Author>()));
                    children.Add(authors);
                    return true;
            }
        }

        private IString AsText(AgentStepContext ctx, string field, int max)
            => Text ?? new StringValue { Value = ClampText(ctx, field, Plain ?? string.Empty, max) };
    }
}
