namespace SugarNode.Editor.Demos
{
    [GraphType("demo.quest.start")]
    [CreateMenu("Quest/Start")]
    public sealed class QuestStartNode : QuestNode
    {
        public OutputPort next = new OutputPort("Next", capacity: 1);
    }
}
