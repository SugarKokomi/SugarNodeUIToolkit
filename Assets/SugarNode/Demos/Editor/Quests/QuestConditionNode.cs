using System;
using System.Collections.Generic;

namespace SugarNode.Editor.Demos
{
    [GraphType("demo.quest.condition")]
    [CreateMenu("Quest/Badge rules")]
    [NodeColor(0.75f, 0.56f, 0.26f)]
    [NodeWidth(250)]
    public sealed class QuestConditionNode : QuestNode
    {
        [Serializable]
        public sealed class Rule
        {
            public string description;
            public int minimumBadges;
            public OutputPort next = new OutputPort("Passed", capacity: 1);
        }

        public InputPort previous = new InputPort("Previous");
        public List<Rule> rules = new List<Rule>();
        public OutputPort fallback = new OutputPort("Otherwise", capacity: 1);

        protected override string ShowTips() => $"{rules.Count} badge rules";
    }
}
