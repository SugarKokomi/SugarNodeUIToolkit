using System;
using System.Collections.Generic;

namespace SugarNode.Samples
{
    [GraphType("sample.dialogue.nested")]
    [CreateMenu("Dialogue / Nested choices")]
    [NodeDefaultName("Nested choices")]
    [NodeWidth(360)]
    [NodeColor(0.46f, 0.79f, 0.67f)]
    public sealed class NestedChoiceNode : SugarDemoNode
    {
        [Serializable]
        public sealed class Rule
        {
            public string condition = "Always";
            public OutputPort alternate = new OutputPort("Alternate");
        }

        [Serializable]
        public sealed class Choice
        {
            public string text = "New choice";
            public OutputPort next = new OutputPort("Next");
            public List<Rule> rules = new List<Rule>();
        }

        public InputPort previous = new InputPort("Previous");
        public List<Choice> choices = new List<Choice>();

        protected override string ShowTips() => $"{choices.Count} choices";
    }
}
