using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SugarNode.Editor.Demos
{
    [GraphType("demo.quest")]
    [OnlyAllowNode(typeof(QuestNode))]
    [RequiredNode(typeof(QuestStartNode), maxNum = 1)]
    [CreateAssetMenu(menuName = "SugarNode Examples/Quest", fileName = "Quest")]
    public sealed class QuestGraph : Graph
    {
        /// <summary>
        /// 根据已有徽章数执行任务图，并记录经过的规则和引用。
        /// <para>Evaluates the quest graph for the badge count and records the rules and references visited.</para>
        /// </summary>
        public bool Evaluate(int badges, ICollection<string> trace)
        {
            return Evaluate(badges, trace, new HashSet<QuestGraph>());
        }

        private bool Evaluate(int badges, ICollection<string> trace, HashSet<QuestGraph> active)
        {
            if (!active.Add(this))
            {
                trace.Add($"Circular quest reference: {name}");
                return false;
            }

            try
            {
                TryBuildAllRuntimeCache();
                var visited = new HashSet<Node>();
                Node node = Nodes.OfType<QuestStartNode>().Single();
                trace.Add($"Quest: {name}");
                while (node != null && visited.Add(node))
                {
                    switch (node)
                    {
                        case QuestStartNode start:
                            node = Follow(start.next);
                            break;
                        case QuestConditionNode condition:
                            var rule = condition.rules.FirstOrDefault(candidate => badges >= candidate.minimumBadges);
                            trace.Add(rule == null ? $"No badge rule passed ({badges})." : $"{rule.description} ({badges} ≥ {rule.minimumBadges}).");
                            node = Follow(rule?.next ?? condition.fallback);
                            break;
                        case QuestReferenceNode reference:
                            var passed = reference.quest != null && reference.quest.Evaluate(badges, trace, active);
                            if (reference.quest == null) trace.Add("Assign a referenced quest.");
                            node = Follow(passed ? reference.completed : reference.blocked);
                            break;
                        case QuestEndNode end:
                            trace.Add(end.result);
                            return end.success;
                        default:
                            throw new InvalidOperationException($"Unsupported quest node {node.name}.");
                    }
                }

                trace.Add(node == null ? "A quest path is unconnected." : "A quest path loops.");
                return false;
            }
            finally { active.Remove(this); }
        }

        private static Node Follow(OutputPort output) => output.Connection?.Node;
    }

    public abstract class QuestNode : Node { }
}
