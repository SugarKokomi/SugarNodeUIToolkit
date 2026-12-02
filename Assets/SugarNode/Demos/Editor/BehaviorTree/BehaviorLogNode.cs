namespace SugarNode.Editor.Demos
{
    [GraphType("demo.behavior.print")]
    [CreateMenu("Behavior/Print number")]
    public sealed class BehaviorLogNode : BehaviorNode
    {
        public InputPort previous = new InputPort("Parent");
        public int number;
        public bool succeeds;

        protected override string ShowTips() => $"Print {number}, then {(succeeds ? "succeed" : "fail")}";
    }
}
