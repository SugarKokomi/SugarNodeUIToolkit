using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace SugarNode.Samples
{
    [Preserve]
    [Serializable]
    public sealed class ChoiceData : NodeData
    {
        public string prompt;
    }

    [Preserve]
    [GraphType("sample.dialogue.choice", typeof(ChoiceData))]
    [CreateMenu("Dialogue / Choices")]
    [NodeDefaultName("Dialogue choices")]
    [NodeColor(202u, 163u, 250u)]
    [NodeWidth(260)]
    public sealed class DialogueChoiceNode : SugarDemoNode
    {
        [TextArea(2, 4)] public string prompt = "Where should we go?";
        public InputPort previous = new InputPort("Previous");
        public ListPort<OutputPort> choices = new ListPort<OutputPort>();

        protected override void Init()
        {
            InitPort("previous", previous);
            InitPortList("choices", "Choices", choices);
        }

        protected override string ShowTips() => prompt;
        public override NodeData CaptureData() => new ChoiceData { prompt = prompt };
        public override void RestoreData(NodeData data) => prompt = ((ChoiceData)data).prompt;
    }
}
