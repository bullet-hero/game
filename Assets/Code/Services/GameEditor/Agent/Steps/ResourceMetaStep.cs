using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Values;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>resourcemeta</c>: the attribution record of one texture, font or audio file - title,
    /// description, url, sources and authors. The fields given replace theirs; the rest stay. </summary>
    public sealed class ResourceMetaStep : AgentStep
    {
        public ResourceType Kind;
        public int Id;
        public string Title;
        public string Description;
        public string Url;
        public List<string> Sources;
        public List<Author> Authors;

        public override string Verb => "resourcemeta";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (RefuseInTemplate(ctx, Verb, out error)) return false;
            if (!Exists(level))
            {
                error = $"the level has no {Kind.ToString().ToLowerInvariant()} resource {Id}; resources_list " +
                        "prints them.";
                return false;
            }

            if ((Authors?.Count ?? 0) > ResourceRules.MaxAuthors)
            {
                error = $"a resource holds at most {ResourceRules.MaxAuthors} authors.";
                return false;
            }

            var records = new List<ResourceMeta>(meta.ResourcesMeta.Count + 1);
            ResourceMeta record = null;
            foreach (var existing in meta.ResourcesMeta)
            {
                var copy = existing.Copy();
                if (copy.ResourceType == Kind && copy.ResourceId.value == Id) record = copy;
                records.Add(copy);
            }

            if (record == null)
            {
                record = new ResourceMeta { ResourceType = Kind, ResourceId = new TypedResourceId(Id) };
                records.Add(record);
            }

            if (Title != null) record.ResourceTitle = Text(ctx, "title", Title, ValueRules.MaxGameString);
            if (Description != null)
                record.ResourceDescription = Text(ctx, "description", Description, ValueRules.MaxEditorDescription);
            if (Url != null) record.ResourceUrl = Url;
            if (Sources != null)
            {
                record.ResourceSources = new List<IString>();
                foreach (var source in Sources) record.ResourceSources.Add(new StringValue { Value = source });
            }

            if (Authors != null) record.ResourceAuthors = new List<Author>(Authors);

            var operation = ctx.Pool.Get<OpMetaResourcesMeta>();
            operation.Init(records);
            children.Add(operation);
            return true;
        }

        private bool Exists(Level level)
        {
            var resources = level.Resources;
            return Kind switch
            {
                ResourceType.Texture => resources.Textures.ContainsKey(new TextureResourceId(Id)),
                ResourceType.Font => resources.Fonts.ContainsKey(new FontResourceId(Id)),
                ResourceType.Audio => resources.Audios.ContainsKey(new AudioResourceId(Id)),
                _ => false,
            };
        }

        private static IString Text(AgentStepContext ctx, string field, string value, int max)
            => new StringValue { Value = ClampText(ctx, field, value, max) };
    }
}
