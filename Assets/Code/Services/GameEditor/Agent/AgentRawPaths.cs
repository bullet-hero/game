using System;
using BH.GameEditor.Raw;
using BH.SDK.Models;

namespace BH.Services.GameEditor.Agent
{
    // RawPathUtils' grammar read backwards: "level" or "meta", then ".jsonName" members and "[key]" items.
    // A child is found by comparing its own Path, so the two directions cannot disagree.

    /// <summary> Finds the Raw node a path names, building only the nodes on the way. </summary>
    public static class AgentRawPaths
    {
        private const int Everything = 1 << 20;

        /// <summary> Resolves <paramref name="path"/> against a level and its metadata. False carries a message
        /// naming where the walk stopped. </summary>
        public static bool TryResolve(RawTreeBuilder builder, Level level, LevelMeta meta, string path,
            out RawNode node, out string error)
        {
            node = null;
            error = null;
            path = path?.Trim();

            if (string.IsNullOrEmpty(path))
            {
                error = "path is empty.";
                return false;
            }

            if (!TryRoot(builder, level, meta, path, out node))
            {
                error = $"A path starts with \"{RawRules.LevelRootPath}\" or \"{RawRules.MetaRootPath}\"; " +
                        $"got \"{path}\".";
                return false;
            }

            var index = node.Path.Length;
            while (index < path.Length)
            {
                RawNode child;
                if (path[index] == '.')
                {
                    var end = path.IndexOfAny(new[] { '.', '[' }, index + 1);
                    if (end < 0) end = path.Length;

                    child = FindMember(builder, node, path.Substring(index, end - index));
                    index = end;
                }
                else if (path[index] == '[')
                {
                    var end = path.IndexOf(']', index);
                    if (end < 0)
                    {
                        error = $"Unclosed \"[\" in \"{path}\".";
                        return false;
                    }

                    child = FindItem(builder, node, path.Substring(index + 1, end - index - 1));
                    index = end + 1;
                }
                else
                {
                    error = $"Unexpected \"{path[index]}\" at {index} in \"{path}\".";
                    return false;
                }

                if (child == null)
                {
                    error = $"There is no node below {node.Path} for \"{path.Substring(node.Path.Length)}\"; " +
                            "raw_get its parent to list the children.";
                    return false;
                }

                node = child;
            }

            return true;
        }

        private static bool TryRoot(RawTreeBuilder builder, Level level, LevelMeta meta, string path,
            out RawNode root)
        {
            root = null;
            if (StartsWithRoot(path, RawRules.LevelRootPath))
                root = builder.BuildRoot(RawRules.LevelRootName, RawRules.LevelRootPath, level);
            else if (StartsWithRoot(path, RawRules.MetaRootPath))
                root = builder.BuildRoot(RawRules.MetaRootName, RawRules.MetaRootPath, meta);

            return root != null;
        }

        private static bool StartsWithRoot(string path, string root)
            => path.StartsWith(root, StringComparison.Ordinal)
               && (path.Length == root.Length || path[root.Length] == '.' || path[root.Length] == '[');

        private static RawNode FindMember(RawTreeBuilder builder, RawNode parent, string segment)
        {
            if (parent.Kind != RawNodeKind.Object) return null;

            builder.ExpandChunk(parent, Everything);
            var expected = parent.Path + segment;
            return parent.Children?.Find(child => child.Path == expected);
        }

        private static RawNode FindItem(RawTreeBuilder builder, RawNode parent, string key)
        {
            if (parent.Kind is not (RawNodeKind.List or RawNodeKind.Dictionary)) return null;

            builder.ExpandChunk(parent, 1);
            var position = -1;
            if (parent.Kind == RawNodeKind.List)
            {
                if (int.TryParse(key, out var number) && number >= 0 && number < parent.TotalCount) position = number;
            }
            else if (parent.ItemKeys != null)
            {
                for (var i = 0; i < parent.ItemKeys.Length; i++)
                {
                    if (parent.ItemKeys[i]?.ToString() != key) continue;
                    position = i;
                    break;
                }
            }

            if (position < 0) return null;

            var missing = position + 1 - parent.LoadedCount;
            if (missing > 0) builder.ExpandChunk(parent, missing);

            var child = parent.Children[position];
            return child.Path == parent.Path + "[" + key + "]" ? child : null;
        }
    }
}
