namespace SugarNode.Editor.Demos
{
    [GraphType("demo.quest.reference")]
    [CreateMenu("Quest/Referenced quest")]
    [NodeColor(0.57f, 0.46f, 0.81f)]
    public sealed class QuestReferenceNode : QuestNode
    {
        public InputPort previous = new InputPort("Previous");
        public QuestGraph quest;
        public OutputPort completed = new OutputPort("Completed", capacity: 1);
        public OutputPort blocked = new OutputPort("Blocked", capacity: 1);

        protected override string ShowTips() => quest != null ? quest.name : "Assign a quest asset";
    }
}
