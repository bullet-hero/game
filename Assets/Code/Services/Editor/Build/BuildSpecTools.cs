using System.Collections.Generic;
using System.Text;
using BH.Services.Shared.Build;
using UnityEditor;
using UnityEngine;

namespace BH.Services.Editor.Build
{
    // The Editor's report on the spec system: "which spec does my target use, and are its symbols set".
    // It writes nothing; BuildSpecEditorResolver answers the rest continuously.

    /// <summary> Editor report on the per-build spec assets. </summary>
    public static class BuildSpecTools
    {
        // Reports and never repairs, the same call every audit in this project makes: a duplicate
        // pair is two authors' intent and a missing one may be a build nobody makes yet.
        [MenuItem("Tools/Build/Audit Build Specs")]
        public static void Audit()
        {
            var specs = BuildSpecCatalog.FindAll();
            var byPair = new Dictionary<string, List<BuildSpec>>();

            var body = new StringBuilder();
            body.AppendLine($"{specs.Count} BuildSpec assets:");

            foreach (var spec in specs)
            {
                var pair = spec.Platform + "/" + spec.Channel;
                if (!byPair.TryGetValue(pair, out var list))
                {
                    list = new List<BuildSpec>();
                    byPair.Add(pair, list);
                }

                list.Add(spec);

                body.AppendLine($"  {spec.name} - {pair}, {spec.CommunityLinks.Length} links, " +
                                $"{spec.Texts.Length} texts, {spec.Assets.Length} assets");
            }

            foreach (var pair in byPair)
            {
                if (pair.Value.Count > 1)
                    body.AppendLine($"DUPLICATE {pair.Key}: {pair.Value.Count} specs claim it.");
            }

            foreach (var spec in specs)
            {
                if (spec.Platform == GamePlatform.Undefined)
                    body.AppendLine($"UNDEFINED PLATFORM: '{spec.name}' matches no build.");
            }

            var target = EditorUserBuildSettings.activeBuildTarget;
            var platform = BuildSpecCatalog.ResolvePlatform(target);
            var channel = BuildSpecCatalog.ResolveChannel(target);
            body.AppendLine($"Active target {target} resolves to {platform}/{channel}, " +
                            $"expecting '{BuildSpecCatalog.SpecAssetName(platform, channel)}'.");

            var present = BuildSpecCatalog.Symbols(target);
            foreach (var symbol in BuildSpecCatalog.ExpectedSymbols(platform, channel))
                body.AppendLine($"  {symbol} - {(present.Contains(symbol) ? "set" : "MISSING")}");

            // What Play mode will actually use, which is the question the deleted Assign command
            // used to answer by writing into the scene. It can differ from the line above by
            // falling back to the default pair, and that is exactly the case worth seeing.
            var resolved = BuildSpecEditorResolver.Resolve();
            body.AppendLine($"Play mode resolves to '{(resolved == null ? "none" : resolved.name)}'.");

            Debug.Log(body.ToString());
        }
    }
}