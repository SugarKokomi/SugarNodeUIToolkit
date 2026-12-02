namespace SugarNode.Editor.Demos
{
    [GraphType("demo.quest.end")]
    [CreateMenu("Quest/Result")]
    public sealed class QuestEndNode : QuestNode
    {
        public InputPort previous = new InputPort("Previous", capacity: -1);
        public bool success;
        public string result;

        protected override string ShowTips() => result;
    }
}
