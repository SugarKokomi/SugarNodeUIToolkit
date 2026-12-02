using System;
using UnityEngine;

namespace SugarNode.Editor.Demos
{
    [GraphType("demo.dialogue.choice")]
    [CreateMenu("Dialogue/Choice")]
    public sealed class DialogueChoiceNode : DialogueNode
    {
        public InputPort previous = new InputPort("Previous", capacity: -1);
        [TextArea] public string question;
        public ListPort<DialogueOptionPort> options = new ListPort<DialogueOptionPort>();

        protected override string ShowTips() => question;
    }

    [Serializable]
    public sealed class DialogueOptionPort : OutputPort
    {
        public DialogueOptionPort() : this("Choice") { }
        public DialogueOptionPort(string label) : base(label, capacity: 1) { }
    }
}
