namespace SugarNode.Editor.Demos
{
    [GraphType("demo.dialogue.end")]
    [CreateMenu("Dialogue/End")]
    public sealed class DialogueEndNode : DialogueNode
    {
        public InputPort previous = new InputPort("Previous", capacity: -1);
    }
}
