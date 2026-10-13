using System;
using System.Collections.Generic;
using System.Linq;
using BH.GameEditor.Agent;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Enums.Text;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.GameEditor.Agent.Steps;
using BH.Services.GameEditor.Models;
using BH.Services.Shared.Agent;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> What a request parsed into: the atomic steps, and which of the caller's ops each came
    /// from. </summary>
    public sealed class ParsedBatch
    {
        public readonly List<IAgentStep> Steps = new();

        /// <summary> For each step, the index of the op in the request it came from. </summary>
        public readonly List<int> OpIndexOfStep = new();

        /// <summary> Creations in the batch. </summary>
        public int Creates;

        /// <summary> Oddities noticed from the request alone. </summary>
        public readonly List<string> Warnings = new();
    }

    /// <summary> Turns the ops of an <c>edit.batch</c> into steps: every field named and typed, nothing
    /// looked up in the level. A mistake is <c>invalid_params</c> naming the op index and the
    /// field. </summary>
    public static class AgentBatchParser
    {
        private static readonly string[] Verbs =
        {
            "create", "delete", "name", "parent", "layer", "span", "active", "shape", "effect", "text", "key",
            "unkey", "meta", "levelkey", "levelunkey", "audiotrack", "audioset", "audiodelete", "audiokey",
            "audiounkey", "setting", "resourcemeta", "shapedef", "shapedelete", "textstyle", "theme",
            "prefab_pack", "prefab_flatten",
        };

        /// <summary> Parses a request given as JSON text. </summary>
        public static ParsedBatch ParseJson(string requestJson, int framerate, LevelMeta meta,
            TimeAddressContext time = null)
            => Parse(JsonConvert.DeserializeObject<EditBatchRequest>(requestJson), framerate, meta, time);

        /// <summary> Parses a request; <paramref name="time"/> resolves musical times (the level's grid and
        /// markers), and without it only frames and seconds read. </summary>
        public static ParsedBatch Parse(EditBatchRequest request, int framerate, LevelMeta meta,
            TimeAddressContext time = null)
        {
            var parsed = new ParsedBatch();
            var declared = new HashSet<string>();
            var layered = new HashSet<string>();
            time = time?.WithMarkers(MarkersAdded(request, framerate, time));

            for (var index = 0; index < request.Ops.Count; index++)
            {
                var reader = new OpReader(request.Ops[index], index, framerate, time, declared);
                ParseOp(reader, parsed, layered);
            }

            // Lanes are settled once every op has run, in the same undo step.
            parsed.Steps.Add(new LaneStep());
            parsed.OpIndexOfStep.Add(request.Ops.Count - 1);

            // The AI flag rides in the batch that first changes the level (one undo step with it).
            if (meta == null || meta.LevelAiGenerated != AiGeneration.Yes)
            {
                parsed.Steps.Add(new AiGeneratedStep());
                parsed.OpIndexOfStep.Add(request.Ops.Count - 1);
            }

            return parsed;
        }

        // Markers a levelkey of this batch writes, by name: a later op may say "marker:drop" for one of them.
        private static Dictionary<string, int> MarkersAdded(EditBatchRequest request, int framerate,
            TimeAddressContext time)
        {
            var added = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (request.Ops == null) return added;

            foreach (var op in request.Ops)
            {
                if (!string.Equals(TextOf(op?["op"]), "levelkey", StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(TextOf(op["owner"]), AgentLevelTracks.Game, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(TextOf(op["track"]), "marker", StringComparison.OrdinalIgnoreCase))
                    continue;

                var name = TextOf((op["value"] as JObject)?["name"])?.Trim();
                if (string.IsNullOrEmpty(name)
                    || !TimeAddress.TryParseFrame(op["frame"], framerate, time, out var frame, out _))
                    continue;

                if (!added.TryGetValue(name, out var earlier) || frame < earlier) added[name] = frame;
            }

            return added;
        }

        private static string TextOf(JToken token) => token?.Type == JTokenType.String ? token.Value<string>() : null;

        private static void ParseOp(OpReader r, ParsedBatch parsed, HashSet<string> layered)
        {
            switch (r.Verb)
            {
                case "create": ParseCreate(r, parsed, layered); break;
                case "delete":
                    var delete = new DeleteStep();
                    var ids = r.Required("ids");
                    if (ids is not JArray list || list.Count == 0) throw r.Fail("ids", "a non-empty list of ids");
                    foreach (var item in list) delete.Ids.Add(r.ReadRef("ids", item));
                    r.Done();
                    Add(parsed, r, delete);
                    break;
                case "name":
                    Add(parsed, r, new NameStep { Target = r.Ref("id"), Value = r.String("value") });
                    r.Done();
                    break;
                case "parent":
                    var parent = new ParentStep { Target = r.Ref("id") };
                    var target = r.Required("parent");
                    if (target.Type == JTokenType.Null ||
                        (target.Type == JTokenType.Integer && target.Value<int>() == 0))
                        parent.ToRoot = true;
                    else
                        parent.Parent = r.ReadRef("parent", target);
                    r.Done();
                    if (layered.Contains(parent.Target.ToString()))
                        parsed.Warnings.Add($"ops[{r.Index}] (parent): {parent.Target} was given a layer earlier; " +
                                            "put layer after parent, or the effective layer is not what you set.");
                    Add(parsed, r, parent);
                    break;
                case "layer":
                    var layer = new LayerStep { Target = r.Ref("id"), Value = r.Int("value") };
                    r.Done();
                    layered.Add(layer.Target.ToString());
                    Add(parsed, r, layer);
                    break;
                case "span":
                    Add(parsed, r, ReadSpan(r));
                    break;
                case "active":
                    Add(parsed, r, new ActiveStep { Target = r.Ref("id"), Value = r.Bool("value") });
                    r.Done();
                    break;
                case "shape":
                    var shape = new ShapeStep
                    {
                        Target = r.Ref("id"), Shape = r.OptionalString("shape"),
                        Collider = r.OptionalString("collider"), Texture = r.OptionalIdOrName("texture"),
                    };
                    if (r.Has("shader")) shape.Shader = r.Choice<ShaderType>("shader");
                    r.Done();
                    if (shape.Shape == null && shape.Collider == null && shape.Texture == null
                        && !shape.Shader.HasValue)
                        throw new AgentException(AgentErrorCode.InvalidParams,
                            $"ops[{r.Index}] (shape): give at least one of shape, collider, texture, shader.");
                    Add(parsed, r, shape);
                    break;
                case "effect":
                    Add(parsed, r, new EffectStep
                    {
                        Target = r.Ref("id"), Effect = r.String("value"), NewName = r.OptionalString("effectName"),
                    });
                    r.Done();
                    break;
                case "text":
                    var text = new TextStep { Target = r.Ref("id") };
                    var value = r.Required("value");
                    if (value.Type == JTokenType.String) text.Plain = value.Value<string>();
                    else text.Value = r.Decode<IString>("value", value);
                    r.Done();
                    Add(parsed, r, text);
                    break;
                case "key":
                    var key = new KeyStep
                    {
                        Target = r.Ref("id"), Track = r.Track(), Frame = r.Frame("frame"),
                        Value = r.Required("value")
                    };
                    if (r.Has("ease")) key.Ease = r.Choice<EaseType>("ease");
                    if (r.Has("space"))
                    {
                        key.Space = r.Choice<AgentSpace>("space", "local", "world");
                        if (key.Space == AgentSpace.World && key.Track != KeyTrack.Position)
                            throw r.Fail("space", "\"local\" on any track but position");
                    }

                    r.Done();
                    Add(parsed, r, key);
                    break;
                case "unkey":
                    Add(parsed, r, new UnkeyStep { Target = r.Ref("id"), Track = r.Track(), Frame = r.Frame("frame") });
                    r.Done();
                    break;
                case "meta":
                    Add(parsed, r, ReadMeta(r));
                    break;
                default:
                    ParseLevelWide(r, parsed);
                    break;
            }
        }

        // Level keys, audio, settings and prefabs: the verbs that are not about one object's own fields.
        private static void ParseLevelWide(OpReader r, ParsedBatch parsed)
        {
            switch (r.Verb)
            {
                case "levelkey":
                    r.LevelTrackNames(out var owner, out var trackName);
                    var levelKey = new LevelKeyStep
                    {
                        Owner = owner, TrackName = trackName,
                        Frame = r.Frame("frame"), Value = r.Required("value")
                    };
                    if (r.Has("ease")) levelKey.Ease = r.Choice<EaseType>("ease");
                    r.Done();
                    Add(parsed, r, levelKey);
                    break;
                case "levelunkey":
                    r.LevelTrackNames(out var unkeyOwner, out var unkeyTrack);
                    var levelUnkey = new LevelUnkeyStep
                    {
                        Owner = unkeyOwner, TrackName = unkeyTrack,
                        Frame = r.Frame("frame")
                    };
                    r.Done();
                    Add(parsed, r, levelUnkey);
                    break;
                case "audiotrack":
                    ParseAudioTrack(r, parsed);
                    break;
                case "audioset":
                    var set = ReadAudioFields(r, new AudioSetStep { Target = r.Ref("id") });
                    if (!HasAudioFields(set)) throw r.Fail("name", "given with at least one field to set");
                    r.Done();
                    Add(parsed, r, set);
                    break;
                case "audiodelete":
                    var audioDelete = new AudioDeleteStep();
                    foreach (var item in r.IdList()) audioDelete.Ids.Add(r.ReadRef("ids", item));
                    r.Done();
                    Add(parsed, r, audioDelete);
                    break;
                case "audiokey":
                    var audioKey = new AudioKeyStep
                    {
                        Target = r.Ref("id"), Track = r.AudioTrack(),
                        Frame = r.Frame("frame"), Value = r.Required("value")
                    };
                    if (r.Has("ease")) audioKey.Ease = r.Choice<EaseType>("ease");
                    r.Done();
                    Add(parsed, r, audioKey);
                    break;
                case "audiounkey":
                    Add(parsed, r, new AudioUnkeyStep
                    {
                        Target = r.Ref("id"), Track = r.AudioTrack(),
                        Frame = r.Frame("frame")
                    });
                    r.Done();
                    break;
                case "setting":
                    Add(parsed, r, ReadSetting(r));
                    break;
                case "resourcemeta":
                    Add(parsed, r, ReadResourceMeta(r));
                    break;
                case "shapedef":
                    var shapeDef = new ShapeDefStep
                    {
                        Ref = r.NewRef(), Name = r.OptionalString("name"), Points = r.Points("points"),
                        Replace = r.OptionalString("replace"),
                    };
                    r.Done();
                    Add(parsed, r, shapeDef);
                    break;
                case "shapedelete":
                    var shapeDelete = new ShapeDeleteStep { Unused = r.Has("unused") && r.Bool("unused") };
                    if (r.Has("shapes"))
                    {
                        if (r.Required("shapes") is not JArray names || names.Count == 0)
                            throw r.Fail("shapes", "a non-empty list of level shapes (guid, name or ref)");
                        foreach (var item in names)
                            shapeDelete.Shapes.Add(item.Type == JTokenType.String
                                ? item.Value<string>()
                                : throw r.Fail("shapes", "a list of texts"));
                    }

                    if (shapeDelete.Shapes.Count == 0 && !shapeDelete.Unused)
                        throw r.Fail("shapes", "given, or unused: true");
                    r.Done();
                    Add(parsed, r, shapeDelete);
                    break;
                case "textstyle":
                    Add(parsed, r, ReadTextStyle(r));
                    break;
                case "theme":
                    Add(parsed, r, ReadTheme(r));
                    break;
                case "prefab_pack":
                    ParsePack(r, parsed);
                    break;
                case "prefab_flatten":
                    var flatten = new PrefabFlattenStep();
                    foreach (var item in r.IdList()) flatten.Ids.Add(r.ReadRef("ids", item));
                    if (r.Has("recursive")) flatten.Recursive = r.Bool("recursive");
                    r.Done();
                    Add(parsed, r, flatten);
                    break;
            }
        }

        private static void ParseAudioTrack(OpReader r, ParsedBatch parsed)
        {
            var reference = r.NewRef();
            var step = new AudioTrackStep { Ref = reference, Start = r.Frame("start") };
            var fields = ReadAudioFields(r, new AudioSetStep { Target = AgentObjectRef.OfRef(reference) }, step.Start);
            fields.FitToClip = !fields.Duration.HasValue
                               && (fields.Resource.HasValue || fields.ResourceName != null);
            r.Done();

            Add(parsed, r, step);
            if (HasAudioFields(fields)) Add(parsed, r, fields);
        }

        private static void ParsePack(OpReader r, ParsedBatch parsed)
        {
            var pack = new PrefabPackStep { Ref = r.NewRef() };
            foreach (var item in r.IdList()) pack.Ids.Add(r.ReadRef("ids", item));
            pack.Name = r.OptionalString("name");
            r.Done();

            parsed.Creates++;
            Add(parsed, r, pack);
        }

        // The optional fields of an audio track; "start" and "duration" are the span's two halves. A musical
        // duration counts from the start given in the same op, or needs a one-tempo grid.
        private static AudioSetStep ReadAudioFields(OpReader r, AudioSetStep step, int? start = null)
        {
            step.Name = r.OptionalString("name");
            if (r.Verb != "audiotrack" && r.Has("start")) step.Start = r.Frame("start");
            if (r.Has("duration")) step.Duration = r.Duration("duration", step.Start ?? start);
            if (r.Has("layer")) step.Layer = r.Int("layer");
            if (r.Has("resource"))
            {
                if (r.Required("resource").Type == JTokenType.String) step.ResourceName = r.String("resource");
                else step.Resource = r.Int("resource");
            }

            if (r.Has("offset")) step.Offset = r.Number("offset");
            if (r.Has("speed")) step.Speed = r.Number("speed");
            if (r.Has("volume")) step.Volume = r.Number("volume");
            return step;
        }

        private static bool HasAudioFields(AudioSetStep step)
            => step.Name != null || step.Start.HasValue || step.Duration.HasValue || step.Layer.HasValue
               || step.Resource.HasValue || step.ResourceName != null || step.Offset.HasValue || step.Speed.HasValue ||
               step.Volume.HasValue;

        private static SettingStep ReadSetting(OpReader r)
        {
            var field = r.Choice<AgentSettingField>("field", "framerate", "duration", "seed", "orientation");
            var step = new SettingStep { Field = field };
            switch (field)
            {
                case AgentSettingField.Duration: step.Number = r.Duration("value", FrameRules.MinFrame); break;
                case AgentSettingField.Orientation: step.Orientation = r.Choice<LevelOrientation>("value"); break;
                default: step.Number = r.Int("value"); break;
            }

            r.Done();
            return step;
        }

        private static void ParseCreate(OpReader r, ParsedBatch parsed, HashSet<string> layered)
        {
            var kind = r.Choice<AgentObjectKind>("type", "rect", "shape", "text", "effect", "prefab");
            var reference = r.NewRef();

            var create = new CreateStep { Kind = kind, Ref = reference, Start = r.Frame("start") };
            var template = r.OptionalString("prefab");
            if (kind == AgentObjectKind.Prefab)
            {
                if (template != null && template.StartsWith("$"))
                {
                    if (!r.IsDeclared(template))
                        throw r.Fail("prefab", $"a prefab id or the ref of an earlier prefab_pack, not {template}");
                    create.TemplateRef = template;
                }
                else if (template == null || !Guid.TryParse(template, out var guid) || guid == Guid.Empty)
                    throw r.Fail("prefab", "the prefab id (a GUID) a placement points at, or a prefab_pack ref");
                else create.Template = new PrefabId(guid);
            }
            else if (template != null) throw r.Fail("prefab", "given only for type \"prefab\"");

            // The camera is no object to be born under: the object is created at the root, then parented.
            AgentObjectRef? cameraParent = null;
            if (r.Has("parent"))
            {
                var parent = r.Ref("parent");
                if (!parent.IsRef && parent.Id == ObjectId.Camera.value) cameraParent = parent;
                else
                {
                    create.HasParent = true;
                    create.Parent = parent;
                }
            }

            var optionalName = r.OptionalString("name");
            var hasLayer = r.Has("layer");
            var layerValue = hasLayer ? r.Int("layer") : 0;
            var hasDuration = r.Has("duration");
            var duration = hasDuration ? r.Duration("duration", create.Start) : 0;
            var shape = r.OptionalString("shape");
            if (shape != null && kind != AgentObjectKind.Shape) throw r.Fail("shape", "only a shape object has one");
            var collider = r.OptionalString("collider");
            if (collider != null && kind != AgentObjectKind.Shape)
                throw r.Fail("collider", "only a shape object has one");
            var effect = r.OptionalString("effect");
            if (effect != null && kind != AgentObjectKind.Effect)
                throw r.Fail("effect", "only an effect object has one");
            var effectName = r.OptionalString("effectName");
            if (effectName != null && effect == null) throw r.Fail("effectName", "given with effect \"new\"");
            var texture = r.OptionalIdOrName("texture");
            if (texture != null && kind != AgentObjectKind.Shape)
                throw r.Fail("texture", "only a shape object has one");
            var polygon = r.Has("polygon") ? r.Points("polygon") : null;
            if (polygon != null && kind != AgentObjectKind.Shape)
                throw r.Fail("polygon", "only a shape object has one");
            if (polygon != null && shape != null) throw r.Fail("polygon", "given instead of shape, not beside it");

            r.Done();
            create.DurationGiven = hasDuration;
            parsed.Creates++;
            Add(parsed, r, create);

            var self = AgentObjectRef.OfRef(reference);
            if (cameraParent.HasValue) Add(parsed, r, new ParentStep { Target = self, Parent = cameraParent.Value });
            if (optionalName != null) Add(parsed, r, new NameStep { Target = self, Value = optionalName });
            if (hasLayer)
            {
                layered.Add(reference);
                Add(parsed, r, new LayerStep { Target = self, Value = layerValue });
            }

            // A child is born spanning its parent: with no duration it keeps the parent's end, not its start.
            if (hasDuration) Add(parsed, r, new SpanStep { Target = self, Start = create.Start, Duration = duration });
            else if (kind != AgentObjectKind.Prefab)
                Add(parsed, r, new SpanStep
                {
                    Target = self, Start = create.Start, KeepEnd = true, TemplateOnly = !create.HasParent,
                });
            if (polygon != null)
            {
                // The outline is in the parent's space: a shape fitted to its bounds, drawn at their size and
                // centre.
                var outlineRef = reference + "#shape";
                r.Declare(outlineRef);
                Add(parsed, r, new ShapeDefStep
                {
                    Ref = outlineRef, Name = optionalName ?? reference.TrimStart('$'), Points = polygon,
                    FromObject = true,
                });
                ShapePolygonUtils.FitToBox(polygon, out var cx, out var cy, out var width, out var height);
                shape = outlineRef;
                Add(parsed, r, new KeyStep
                {
                    Target = self, Track = KeyTrack.Size, Frame = create.Start, Value = Vector2(width, height),
                });
                Add(parsed, r, new KeyStep
                {
                    Target = self, Track = KeyTrack.Position, Frame = create.Start, Value = Vector2(cx, cy),
                });
            }

            if (shape != null || collider != null || texture != null)
                Add(parsed, r, new ShapeStep { Target = self, Shape = shape, Collider = collider, Texture = texture });
            if (effect != null)
                Add(parsed, r, new EffectStep { Target = self, Effect = effect, NewName = effectName });
        }

        private static JObject Vector2(float x, float y)
            => new() { [AgentValueCodec.KindKey] = nameof(Vector2Value), ["x"] = x, ["y"] = y };

        private static TextStyleStep ReadTextStyle(OpReader r)
        {
            var step = new TextStyleStep { Target = r.Ref("id"), Font = r.OptionalIdOrName("font") };
            if (r.Has("align")) step.Align = r.Choice<TextObjectHorizontalAlignment>("align");
            if (r.Has("valign")) step.VerticalAlign = r.Choice<TextObjectVerticalAlignment>("valign");
            if (r.Has("wrap")) step.Wrap = r.Bool("wrap");
            step.Mask = r.OptionalString("mask");
            r.Done();

            if (step.Font == null && !step.Align.HasValue && !step.VerticalAlign.HasValue && !step.Wrap.HasValue
                && step.Mask == null)
                throw r.Fail("font", "given with at least one of font, align, valign, wrap, mask");
            return step;
        }

        private static ThemeStep ReadTheme(OpReader r)
        {
            var step = new ThemeStep { Edit = r.OptionalString("id") };
            if (step.Edit == null) step.Ref = r.NewRef();
            else if (r.Has("ref")) throw r.Fail("ref", "left out when id names the theme to edit");
            step.From = r.OptionalString("from");
            if (step.From != null && step.Edit != null) throw r.Fail("from", "given only for a new theme (ref)");
            step.Name = r.OptionalString("name");

            if (r.Has("slots"))
            {
                if (r.Required("slots") is not JObject slots)
                    throw r.Fail("slots", "an object of slot number to colour, like {\"2\": \"#101820FF\"}");
                foreach (var pair in slots)
                {
                    if (!int.TryParse(pair.Key, out var slot))
                        throw r.Fail("slots", $"keyed by slot numbers 0-{ValueRules.ThemeCount - 1}");
                    step.Slots[slot] = r.Decode<Color4Value>("slots." + pair.Key, pair.Value);
                }
            }

            r.Done();
            if (step.Edit != null && step.Slots.Count == 0 && step.Name == null)
                throw r.Fail("slots", "given (or name) when editing a theme");
            return step;
        }

        private static SpanStep ReadSpan(OpReader r)
        {
            var span = new SpanStep { Target = r.Ref("id") };
            if (r.Has("start")) span.Start = r.Frame("start");
            if (r.Has("duration")) span.Duration = r.Duration("duration", span.Start);
            if (r.Has("anchorStart")) span.AnchorStart = r.Bool("anchorStart");
            if (r.Has("anchorEnd")) span.AnchorEnd = r.Bool("anchorEnd");
            if (!span.Start.HasValue && !span.Duration.HasValue && !span.AnchorStart.HasValue &&
                !span.AnchorEnd.HasValue)
                throw r.Fail("start", "give at least one of start, duration, anchorStart, anchorEnd");

            r.Done();
            return span;
        }

        private static ResourceMetaStep ReadResourceMeta(OpReader r)
        {
            var kind = r.Choice<AgentResourceKind>("kind", "texture", "font", "audio");
            var step = new ResourceMetaStep
            {
                Kind = kind switch
                {
                    AgentResourceKind.Texture => ResourceType.Texture,
                    AgentResourceKind.Font => ResourceType.Font,
                    _ => ResourceType.Audio,
                },
                Id = r.Int("id"),
                Title = r.OptionalString("title"),
                Description = r.OptionalString("description"),
                Url = r.OptionalString("url"),
            };

            if (r.Has("sources"))
            {
                if (r.Required("sources") is not JArray sources || sources.Any(s => s.Type != JTokenType.String))
                    throw r.Fail("sources", "a list of texts (where the file came from)");
                step.Sources = sources.Select(s => s.Value<string>()).ToList();
            }

            if (r.Has("authors"))
            {
                if (r.Required("authors") is not JArray authors)
                    throw r.Fail("authors", "a list of authors (text or { name, url })");
                step.Authors = authors.Select(a => ReadAuthor(r, a)).ToList();
            }

            r.Done();
            if (step.Title == null && step.Description == null && step.Url == null && step.Sources == null
                && step.Authors == null)
                throw r.Fail("title", "given with at least one of title, description, url, sources, authors");
            return step;
        }

        private enum AgentResourceKind
        {
            Texture,
            Font,
            Audio,
        }

        private static MetaStep ReadMeta(OpReader r)
        {
            var field = r.Choice<AgentMetaField>("field", "name", "description", "tags", "authors");
            var meta = new MetaStep { Field = field };
            var value = r.Required("value");
            switch (field)
            {
                case AgentMetaField.Name:
                case AgentMetaField.Description:
                    if (value.Type == JTokenType.String) meta.Plain = value.Value<string>();
                    else meta.Text = r.Decode<IString>("value", value);
                    break;
                case AgentMetaField.Tags:
                    if (value is not JArray tags || tags.Any(t => t.Type != JTokenType.String))
                        throw r.Fail("value", "a list of text tags");
                    meta.Tags = tags.Select(t => t.Value<string>()).ToList();
                    break;
                default:
                    if (value is not JArray authors) throw r.Fail("value", "a list of authors (text or { name, url })");
                    meta.Authors = authors.Select(a => ReadAuthor(r, a)).ToList();
                    break;
            }

            r.Done();
            return meta;
        }

        private static Author ReadAuthor(OpReader r, JToken token)
        {
            if (token.Type == JTokenType.String)
                return new Author(new StringValue { Value = token.Value<string>() }, string.Empty);

            if (token is not JObject obj || obj["name"]?.Type != JTokenType.String)
                throw r.Fail("value", "every author is a text or { name, url?, credit? }");

            // The format holds no null url: an author without one is an empty string, as the editor writes.
            var url = obj["url"]?.Type == JTokenType.String ? obj["url"].Value<string>() : string.Empty;
            IString credit = obj["credit"]?.Type == JTokenType.String
                ? new StringValue { Value = obj["credit"].Value<string>() }
                : null;
            return new Author(new StringValue { Value = obj["name"].Value<string>() }, url, credit);
        }

        private static void Add(ParsedBatch parsed, OpReader r, IAgentStep step)
        {
            parsed.Steps.Add(step);
            parsed.OpIndexOfStep.Add(r.Index);
        }

        // One op's fields: reads register the name, Done() rejects anything the verb never asked for.
        private sealed class OpReader
        {
            private readonly JObject _op;
            private readonly int _framerate;
            private readonly TimeAddressContext _time;
            private readonly HashSet<string> _declared;
            private readonly HashSet<string> _asked = new() { "op" };

            public readonly int Index;
            public readonly string Verb;

            public OpReader(JObject op, int index, int framerate, TimeAddressContext time, HashSet<string> declared)
            {
                _op = op;
                Index = index;
                _framerate = framerate;
                _time = time;
                _declared = declared;

                Verb = op?["op"]?.Type == JTokenType.String ? op["op"].Value<string>().ToLowerInvariant() : null;
                if (Verb == null || Array.IndexOf(Verbs, Verb) < 0)
                    throw new AgentException(AgentErrorCode.InvalidParams,
                        $"ops[{index}]: \"op\" must be one of {string.Join(", ", Verbs)}.");
            }

            public bool Declare(string reference) => _declared.Add(reference);

            public bool IsDeclared(string reference) => _declared.Contains(reference);

            // An id or a name: a number is read as its text, so one lookup handles both.
            public string OptionalIdOrName(string field)
            {
                if (!Has(field)) return null;
                var token = _op[field];
                return token.Type switch
                {
                    JTokenType.String => token.Value<string>(),
                    JTokenType.Integer => token.Value<long>()
                        .ToString(System.Globalization.CultureInfo.InvariantCulture),
                    _ => throw Fail(field, "an id or a name"),
                };
            }

            // An outline: corners in order, each [x, y] or {"x", "y"}.
            public List<Vector2Value> Points(string field)
            {
                if (Required(field) is not JArray list) throw Fail(field, "a list of corners in order, each [x, y]");

                var points = new List<Vector2Value>(list.Count);
                foreach (var item in list)
                {
                    var x = item is JArray { Count: 2 } pair ? pair[0] : (item as JObject)?["x"];
                    var y = item is JArray { Count: 2 } pairY ? pairY[1] : (item as JObject)?["y"];
                    if (x?.Type is not (JTokenType.Integer or JTokenType.Float)
                        || y?.Type is not (JTokenType.Integer or JTokenType.Float))
                        throw Fail(field, "a list of corners in order, each [x, y] with two numbers");
                    points.Add(new Vector2Value(x.Value<float>(), y.Value<float>()));
                }

                return points;
            }

            // The "ref" of an op that makes something: a new name starting with $.
            public string NewRef()
            {
                var name = Required("ref");
                if (name.Type != JTokenType.String || !name.Value<string>().StartsWith("$")
                                                   || name.Value<string>().Length < 2)
                    throw Fail("ref", "a name starting with $, like \"$a\"");

                var reference = name.Value<string>();
                if (!Declare(reference)) throw Fail("ref", $"{reference} is already declared by an earlier op");
                return reference;
            }

            public List<JToken> IdList()
            {
                var ids = Required("ids");
                if (ids is not JArray list || list.Count == 0) throw Fail("ids", "a non-empty list of ids");
                return list.ToList();
            }

            public float Number(string field)
            {
                var token = Required(field);
                return token.Type == JTokenType.Integer || token.Type == JTokenType.Float
                    ? token.Value<float>()
                    : throw Fail(field, "a number");
            }

            // "owner" and "track" of a level-wide key: the track must exist on that owner.
            public void LevelTrackNames(out string owner, out string track)
            {
                var ownerText = String("owner");
                if (!AgentLevelTracks.TryParseOwner(ownerText, out owner))
                    throw Fail("owner", $"one of {string.Join(", ", AgentLevelTracks.Owners)}");

                track = String("track");
                if (!AgentLevelTracks.TryParse(owner, track, out _))
                    throw Fail("track", $"one of {string.Join(", ", AgentLevelTracks.NamesOf(owner))} for {owner}");
            }

            public KeyTrack AudioTrack()
            {
                var name = String("track");
                if (AgentAudioTracks.TryParse(name, out var track)) return track;
                throw Fail("track", "volume or stereoPan");
            }

            public bool Has(string field)
            {
                _asked.Add(field);
                return _op[field] != null;
            }

            public AgentException Fail(string field, string expected)
                => new(AgentErrorCode.InvalidParams, $"ops[{Index}] ({Verb}): field \"{field}\" must be {expected}.");

            public JToken Required(string field)
            {
                _asked.Add(field);
                return _op[field] ?? throw new AgentException(AgentErrorCode.InvalidParams,
                    $"ops[{Index}] ({Verb}): field \"{field}\" is required.");
            }

            public string String(string field)
            {
                var token = Required(field);
                return token.Type == JTokenType.String ? token.Value<string>() : throw Fail(field, "text");
            }

            public string OptionalString(string field)
            {
                if (!Has(field)) return null;
                var token = _op[field];
                return token.Type == JTokenType.String ? token.Value<string>() : throw Fail(field, "text");
            }

            public int Int(string field)
            {
                var token = Required(field);
                return token.Type == JTokenType.Integer ? token.Value<int>() : throw Fail(field, "a whole number");
            }

            public bool Bool(string field)
            {
                var token = Required(field);
                return token.Type == JTokenType.Boolean ? token.Value<bool>() : throw Fail(field, "true or false");
            }

            public AgentObjectRef Ref(string field) => ReadRef(field, Required(field));

            public AgentObjectRef ReadRef(string field, JToken token)
            {
                if (token.Type == JTokenType.Integer) return AgentObjectRef.OfId(token.Value<int>());

                if (token.Type == JTokenType.String)
                {
                    var text = token.Value<string>();
                    if (text.StartsWith("$"))
                    {
                        if (!_declared.Contains(text))
                            throw new AgentException(AgentErrorCode.InvalidParams,
                                $"ops[{Index}] ({Verb}): {text} in \"{field}\" is not created by an earlier op.");
                        return AgentObjectRef.OfRef(text);
                    }

                    if (int.TryParse(text, out var id)) return AgentObjectRef.OfId(id);
                }

                throw Fail(field, "an object id or a $ref created earlier in this batch");
            }

            public int Frame(string field)
            {
                if (TimeAddress.TryParseFrame(Required(field), _framerate, _time, out var frame, out var error))
                    return frame;
                throw new AgentException(AgentErrorCode.InvalidParams, $"ops[{Index}] ({Verb}): \"{field}\": {error}");
            }

            /// <summary> A duration; a musical one counts from <paramref name="from"/> when it is known.
            /// </summary>
            public int Duration(string field, int? from = null)
            {
                if (TimeAddress.TryParseDuration(Required(field), _framerate, _time, from ?? FrameRules.NoFrame,
                        out var frames, out var error))
                    return frames;
                throw new AgentException(AgentErrorCode.InvalidParams, $"ops[{Index}] ({Verb}): \"{field}\": {error}");
            }

            public KeyTrack Track()
            {
                var name = String("track");
                if (AgentKeyTracks.TryParse(name, out var track)) return track;
                throw Fail("track", $"one of {string.Join(", ", AgentKeyTracks.Names)}");
            }

            public TEnum Choice<TEnum>(string field, params string[] names) where TEnum : struct, System.Enum
            {
                var token = Required(field);
                if (token.Type == JTokenType.String && System.Enum.TryParse<TEnum>(token.Value<string>(), true,
                                                        out var value)
                                                    && System.Enum.IsDefined(typeof(TEnum), value))
                    return value;

                var options = names.Length > 0 ? names : System.Enum.GetNames(typeof(TEnum));
                throw Fail(field, $"one of {string.Join(", ", options)}");
            }

            public T Decode<T>(string field, JToken token)
            {
                try
                {
                    return AgentValueCodec.Decode<T>(token);
                }
                catch (AgentValueException exception)
                {
                    throw new AgentException(AgentErrorCode.InvalidParams,
                        $"ops[{Index}] ({Verb}): \"{field}\": {exception.Message}");
                }
            }

            public void Done()
            {
                var extra = _op.Properties().Select(p => p.Name).FirstOrDefault(n => !_asked.Contains(n));
                if (extra == null) return;

                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"ops[{Index}] ({Verb}): unknown field \"{extra}\"; this op reads {string.Join(", ", _asked)}.");
            }
        }
    }
}