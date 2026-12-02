using UnityEngine;

namespace SugarNode.Editor.Demos
{
    [GraphType("demo.dialogue.line")]
    [CreateMenu("Dialogue/Line")]
    public sealed class DialogueLineNode : DialogueNode
    {
        public InputPort previous = new InputPort("Previous", capacity: -1);
        public OutputPort next = new OutputPort("Continue", capacity: 1);
        public string speaker;
        [TextArea] public string line;

        protected override string ShowTips() => $"{speaker}: {line}";
    }
}
