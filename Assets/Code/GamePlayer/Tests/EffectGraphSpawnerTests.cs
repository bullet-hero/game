using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // WHAT THE SPAWNER HALF OF THE GRAPH IS SHAPED LIKE IS A CONTRACT WITH C# CODE, and none of it
    // is expressible in C#. `EffectTimeData.GetReplayStart` returns nothing to replay for a
    // non-looping effect past its own LifetimeMax, and that is only correct because the two spawners
    // are the WHOLE vocabulary and both feed one Initialize that assigns lifetime - a one-shot
    // really has nothing left. Add a second spawner context, or move the lifetime out of that
    // Initialize, and the replay shortcut silently starts drawing the wrong thing.
    //
    // The activation slots are the other half. `Loop` used to drive them directly, which is the same
    // shape as the per-frame `SetBool` that answered with ENOMEM on an Adreno 618 (see
    // Docs/Issues/EFFECTS_HISTORY.md, sections 1-2 and ONESHOT_SPAWN_FIXES). It is gated by the rate
    // and the count now, and nothing must quietly link an activation again.
    //
    // It reads the .vfx as TEXT, like EffectGraphCapacityTests and for the same reason: this is
    // about what the author wired, and a structural question about the graph has no compiled-side
    // answer that does not need GamePlayer.Tests to reference the VFX Graph editor assembly.
    // EffectGraphCompiledTests is the opposite half - it asks the imported artifact.

    /// <summary> The two effect graphs keep the spawner shape the replay logic is written
    /// against. </summary>
    public class EffectGraphSpawnerTests
    {
        private const string LocalGraph = "Assets/Art/VisualEffects/UniversalVFX_Local.vfx";
        private const string WorldGraph = "Assets/Art/VisualEffects/UniversalVFX_World.vfx";

        private const string SpawnerContextClass = "UnityEditor.VFX.VFXBasicSpawner";
        private const string InitializeClass = "UnityEditor.VFX.VFXBasicInitialize";
        private const string ConstantRateClass = "UnityEditor.VFX.VFXSpawnerConstantRate";
        private const string BurstClass = "UnityEditor.VFX.VFXSpawnerBurst";
        private const string ParameterClass = "UnityEditor.VFX.VFXParameter";
        private const string SetAttributeClass = "UnityEditor.VFX.Block.SetAttribute";

        // `IsLocal` selects WHICH ASSET a slot runs (EffectsProvider.GetAssetIndex - world and local
        // are two files), so the parameter of that name inside either graph is connected to nothing
        // and never pushed. It is exposed only because removing an exposed parameter is an edit to
        // both assets nobody has made. Delete this entry when that happens; do not add to it without
        // the same kind of reason, since every name here is a hole in the check below.
        private static readonly string[] KnownOrphanParameters = { "IsLocal" };

        [TestCase(LocalGraph)]
        [TestCase(WorldGraph)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SpawnSystem_IsOneContext_HoldingBothSpawners(string path)
        {
            var documents = Parse(path);

            var contexts = FindByClass(documents, SpawnerContextClass);
            Assert.That(contexts, Has.Count.EqualTo(1),
                $"'{path}' has {contexts.Count} spawner contexts, expected exactly one. " +
                "EffectTimeData's replay window assumes the two spawner blocks are the whole " +
                "vocabulary of the graph - a second context spawns outside what a replay rebuilds.");

            var children = ReadFileIdList(contexts[0].Body, "m_Children");
            var rates = 0;
            var bursts = 0;
            foreach (var childId in children)
            {
                var childClass = documents[childId].Class;
                if (childClass == ConstantRateClass) rates++;
                else if (childClass == BurstClass) bursts++;
            }

            Assert.That(rates, Is.EqualTo(1),
                $"'{path}' holds {rates} constant-rate blocks in its spawner context, expected one.");
            Assert.That(bursts, Is.EqualTo(1),
                $"'{path}' holds {bursts} burst blocks in its spawner context, expected one.");

            Assert.That(FindByClass(documents, ConstantRateClass), Has.Count.EqualTo(1),
                $"'{path}' carries a constant-rate block outside the one spawner context.");
            Assert.That(FindByClass(documents, BurstClass), Has.Count.EqualTo(1),
                $"'{path}' carries a burst block outside the one spawner context.");
        }

        [TestCase(LocalGraph)]
        [TestCase(WorldGraph)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SpawnSystem_FeedsTheInitialize_CarryingTheLifetime(string path)
        {
            var documents = Parse(path);
            var spawnerId = FindByClass(documents, SpawnerContextClass)[0].Id;

            string lifetimeOwner = null;
            foreach (var document in documents.Values)
            {
                if (document.Class != SetAttributeClass) continue;
                if (!document.Body.Contains("attribute: lifetime")) continue;

                Assert.That(lifetimeOwner, Is.Null,
                    $"'{path}' assigns lifetime in more than one block - which one a particle ends " +
                    "up with is then an ordering question, and the replay window reads only one.");
                lifetimeOwner = ReadFileId(document.Body, "m_Parent");
            }

            Assert.That(lifetimeOwner, Is.Not.Null,
                $"'{path}' has no 'SetAttribute lifetime' block at all. Every particle then lives " +
                "the graph's own default, and EffectControlData.LifetimeMax describes nothing.");

            Assert.That(documents[lifetimeOwner].Class, Is.EqualTo(InitializeClass),
                $"'{path}' assigns lifetime outside an Initialize context, so it is no longer a " +
                "property of a particle's birth.");

            Assert.That(ReadInputFlowContexts(documents[lifetimeOwner].Body), Contains.Item(spawnerId),
                $"'{path}' does not feed the Initialize carrying the lifetime from its spawner " +
                "context. That link is what makes 'a one-shot has a lifetime' true, and it is what " +
                "EffectTimeData.GetReplayStart relies on to replay nothing past it.");
        }

        [TestCase(LocalGraph)]
        [TestCase(WorldGraph)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void BothSpawners_AreGatedByNumbers_NotByActivation(string path)
        {
            var documents = Parse(path);

            AssertActivationIsConstant(documents, FindByClass(documents, ConstantRateClass)[0], path);
            AssertActivationIsConstant(documents, FindByClass(documents, BurstClass)[0], path);
        }

        [TestCase(LocalGraph)]
        [TestCase(WorldGraph)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryExposedParameter_DrivesSomething(string path)
        {
            var documents = Parse(path);
            var orphans = new List<string>();

            foreach (var document in documents.Values)
            {
                if (document.Class != ParameterClass) continue;

                var name = ReadValue(document.Body, "m_ExposedName");
                if (string.IsNullOrEmpty(name)) continue;
                if (System.Array.IndexOf(KnownOrphanParameters, name) >= 0) continue;

                // A parameter's links live in its own m_Nodes, one entry per node instance dropped
                // into the graph - so a parameter wired to nothing carries no inputSlot at all.
                if (document.Body.Contains("inputSlot: {fileID:")) continue;

                orphans.Add($"'{name}' ({document.Id})");
            }

            Assert.That(orphans, Is.Empty,
                $"'{path}' exposes {orphans.Count} parameters that drive nothing: " +
                $"{string.Join(", ", orphans)}. The game pushes BY NAME through Shader.PropertyToID, " +
                "so an orphaned parameter takes the push and changes nothing, silently. The usual " +
                "cause is pasting nodes in from the other graph: VFX Graph refuses the name " +
                "collision by suffixing, leaving the original driving nothing and a 'Name 1' " +
                "nobody pushes wired in its place.");
        }

        private static void AssertActivationIsConstant(IReadOnlyDictionary<string, Document> documents,
            Document spawner, string path)
        {
            var activationId = ReadFileId(spawner.Body, "m_ActivationSlot");
            Assert.That(activationId, Is.Not.Null,
                $"'{path}': {spawner.Class} carries no activation slot - the asset's shape changed.");

            var linked = ReadFileIdList(documents[activationId].Body, "m_LinkedSlots");
            Assert.That(linked, Is.Empty,
                $"'{path}': {spawner.Class}'s activation is linked to {linked.Count} slot(s). " +
                "A spawner activation is structural state, and writing one per frame is the shape " +
                "that killed an Adreno 618 - gate the spawner by its Rate/Count instead, both of " +
                "which take a zero that spawns nothing.");
        }

        // ---------------------------------------------------------------------------------
        // The parse
        // ---------------------------------------------------------------------------------

        private sealed class Document
        {
            public string Id;
            public string Class;
            public string Body;
        }

        private static readonly Regex DocumentPattern =
            new(@"--- !u!\d+ &(-?\d+)\r?\n(.*?)(?=\r?\n--- !u!|$)", RegexOptions.Singleline);

        private static Dictionary<string, Document> Parse(string path)
        {
            Assert.That(File.Exists(path), Is.True, $"No effect graph at {path}");

            var documents = new Dictionary<string, Document>();
            foreach (Match match in DocumentPattern.Matches(File.ReadAllText(path)))
            {
                var body = match.Groups[2].Value;
                var identifier = ReadValue(body, "m_EditorClassIdentifier");
                var separator = identifier?.LastIndexOf("::", System.StringComparison.Ordinal) ?? -1;

                documents[match.Groups[1].Value] = new Document
                {
                    Id = match.Groups[1].Value,
                    Class = separator >= 0 ? identifier[(separator + 2)..] : identifier,
                    Body = body,
                };
            }

            Assert.That(documents, Is.Not.Empty,
                $"'{path}' parsed into no YAML documents - the asset's shape changed.");
            return documents;
        }

        private static List<Document> FindByClass(Dictionary<string, Document> documents, string name)
        {
            var found = new List<Document>();
            foreach (var document in documents.Values)
                if (document.Class == name)
                    found.Add(document);
            return found;
        }

        private static string ReadValue(string body, string key)
        {
            var match = Regex.Match(body, $@"^\s*{Regex.Escape(key)}: ?(.*)$", RegexOptions.Multiline);
            return match.Success ? match.Groups[1].Value.Trim() : null;
        }

        private static string ReadFileId(string body, string key)
        {
            var match = Regex.Match(body, $@"^\s*{Regex.Escape(key)}: \{{fileID: (-?\d+)\}}",
                RegexOptions.Multiline);
            return match.Success ? match.Groups[1].Value : null;
        }

        // An empty list serializes as `key: []` on one line and a filled one as a `- {fileID: n}`
        // block under a bare `key:`, so the two shapes are read by the presence of the header alone.
        private static List<string> ReadFileIdList(string body, string key)
        {
            var found = new List<string>();

            var header = Regex.Match(body, $@"^(\s*){Regex.Escape(key)}: ?\r?$", RegexOptions.Multiline);
            if (!header.Success) return found;

            var item = new Regex($@"\G\r?\n{header.Groups[1].Value}- \{{fileID: (-?\d+)\}}");
            var cursor = header.Index + header.Length;
            for (var match = item.Match(body, cursor); match.Success; match = item.Match(body, cursor))
            {
                found.Add(match.Groups[1].Value);
                cursor = match.Index + match.Length;
            }

            return found;
        }

        private static List<string> ReadInputFlowContexts(string body)
        {
            var found = new List<string>();

            var start = body.IndexOf("m_InputFlowSlot:", System.StringComparison.Ordinal);
            if (start < 0) return found;

            var end = body.IndexOf("m_OutputFlowSlot:", System.StringComparison.Ordinal);
            if (end < 0) end = body.Length;

            foreach (Match match in Regex.Matches(body[start..end], @"context: \{fileID: (-?\d+)\}"))
                found.Add(match.Groups[1].Value);
            return found;
        }
    }
}
