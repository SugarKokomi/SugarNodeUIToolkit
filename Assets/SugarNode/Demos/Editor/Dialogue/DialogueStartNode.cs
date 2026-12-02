namespace SugarNode.Editor.Demos
{
    [GraphType("demo.dialogue.start")]
    [CreateMenu("Dialogue/Start")]
    public sealed class DialogueStartNode : DialogueNode
    {
        public OutputPort next = new OutputPort("Next", capacity: 1);
    }
}
