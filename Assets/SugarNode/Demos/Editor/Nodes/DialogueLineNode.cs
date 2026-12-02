using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace SugarNode.Samples
{
    [Preserve]
    [Serializable]
    public sealed class LineData : NodeData
    {
        public string speaker;
        public string line;
    }

    [Preserve]
    [GraphType("sample.dialogue.line", typeof(LineData))]
    [CreateMenu("Dialogue / Line")]
    [NodeDefaultName("Dialogue line")]
    [NodeColor(0.53f, 0.78f, 0.96f)]
    public sealed class DialogueLineNode : SugarDemoNode
    {
        public string speaker = "Keeper";
        [TextArea(2, 5)] public string line = "What brings you here?";
        public InputPort previous = new InputPort("Previous");
        public OutputPort next = new OutputPort("Next");

        protected override void Init()
        {
            InitPort("previous", previous);
            InitPort("next", next);
        }

        protected override string ShowTips() => $"{speaker}: {line}";
        public override NodeData CaptureData() => new LineData { speaker = speaker, line = line };

        public override void RestoreData(NodeData data)
        {
            var state = (LineData)data;
            speaker = state.speaker;
            line = state.line;
        }
    }
}
