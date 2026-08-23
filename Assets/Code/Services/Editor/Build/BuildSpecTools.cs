using System.Collections.Generic;
using System.Text;
using BH.Services.Shared.Build;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BH.Services.Editor.Build
{
    // The Editor's half of the spec system: what the BUILD does automatically
    // (BuildSpecSceneProcessor), a human has to be able to do on purpose while working. Play mode
    // runs whatever `RootScope` points at, so an author testing the Google Play build's link set
    // needs one command to point it there - and one report answering "which spec does my current
    // target even use", which is otherwise three questions spread across the profile, the player
    // settings and the asset folder.

    /// <summary> Editor commands for the per-build spec assets. </summary>
    public static class BuildSpecTools
    {
        [MenuItem("Tools/Build/Assign Active Build Spec")]
        public static void AssignActive()
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            var platform = BuildSpecCatalog.ResolvePlatform(target);
            var channel = BuildSpecCatalog.ResolveChannel(target);

            var matching = BuildSpecCatalog.FindMatching(platform, channel);
            if (matching.Count != 1)
            {
                Debug.LogError($"[Build] {matching.Count} BuildSpecs match {platform}/{channel} - exactly one must. " +
                               $"Expected '{BuildSpecCatalog.SpecAssetName(platform, channel)}'.");
                return;
            }

            var scene = EditorSceneManager.GetActiveScene();
            var scope = BuildSpecSceneProcessor.FindScope(scene);
            if (scope == null)
            {
                Debug.LogError($"[Build] The open scene ('{scene.name}') holds no RootScope to assign into.");
                return;
            }

            BuildSpecSceneProcessor.Assign(scope, matching[0]);
            EditorUtility.SetDirty(scope);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[Build] {scene.name} now points at '{matching[0].name}' for {platform}/{channel}. Save the scene to keep it.");
        }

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

            Debug.Log(body.ToString());
        }
    }
}
