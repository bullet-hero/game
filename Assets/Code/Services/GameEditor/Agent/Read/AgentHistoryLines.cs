using System;
using System.Collections.Generic;
using System.Globalization;
using BH.GameEditor.Agent;
using BH.GameEditor.Services;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> The history as the AI reads it: the line the author can undo and redo along, newest first,
    /// AI batches marked. Side branches are not on it. </summary>
    public static class AgentHistoryLines
    {
        public const string Redo = "redo";
        public const string Current = "current";
        public const string Done = "done";
        public const string AiMark = "ai";
        public const string AuthorMark = "author";

        /// <summary> <c>#41 current ai op_group_ai-batch "Chorus 1" 12s</c>, the furthest redo step first, the
        /// current node next, then its ancestors down to (not including) the root. </summary>
        public static List<string> Build(OperationGraph graph, DateTime now, Func<OperationNode, bool> isAi = null,
            Func<string, string> nameOf = null)
        {
            isAi ??= node => node.NameKey == OpAgentBatch.NameKey;
            var forward = new List<OperationNode>();
            for (var node = graph.Current.PreferredChild; node != null; node = node.PreferredChild) forward.Add(node);

            var lines = new List<string>();
            for (var i = forward.Count - 1; i >= 0; i--) lines.Add(Line(forward[i], Redo, now, isAi, nameOf));

            for (var node = graph.Current; node != null && !node.IsRoot; node = node.Parent)
                lines.Add(Line(node, node == graph.Current ? Current : Done, now, isAi, nameOf));

            return lines;
        }

        /// <summary> <c>#41 ai op_group_ai-batch [AI Batch] "Chorus 1"</c>: one step, without its state and age;
        /// the bracket is <paramref name="nameOf"/>'s English name for the key, when it has one. </summary>
        public static string Describe(OperationNode node, Func<OperationNode, bool> isAi = null,
            Func<string, string> nameOf = null)
            => Describe(node, null, isAi ?? (n => n.NameKey == OpAgentBatch.NameKey), nameOf);

        private static string Describe(OperationNode node, string state, Func<OperationNode, bool> isAi,
            Func<string, string> nameOf)
        {
            var source = isAi(node) ? AiMark : AuthorMark;
            var line = state == null
                ? $"#{node.Id} {source} {node.NameKey}"
                : $"#{node.Id} {state} {source} {node.NameKey}";

            var name = nameOf?.Invoke(node.NameKey);
            if (!string.IsNullOrEmpty(name) && name != node.NameKey) line += $" [{name}]";

            if (!string.IsNullOrEmpty(node.Caption)) line += $" \"{node.Caption.Replace('"', '\'')}\"";
            if (!string.IsNullOrEmpty(node.Details)) line += $" ({node.Details.Replace('\n', ' ').Replace('\r', ' ')})";
            return line;
        }

        private static string Line(OperationNode node, string state, DateTime now, Func<OperationNode, bool> isAi,
            Func<string, string> nameOf)
        {
            var seconds = Math.Max(0, (int)(now - node.Time).TotalSeconds);
            return Describe(node, state, isAi, nameOf) + " " + seconds.ToString(CultureInfo.InvariantCulture) + "s";
        }
    }
}