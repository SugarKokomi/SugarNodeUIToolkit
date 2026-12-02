using System;
using UnityEngine.Scripting;

namespace SugarNode.Samples
{
    public enum NumberOperation { Constant, Add, Multiply }

    [Preserve]
    [Serializable]
    public sealed class NumberData : NodeData
    {
        public NumberOperation operation;
        public float constant;
    }

    [Preserve]
    [GraphType("sample.number", typeof(NumberData))]
    [CreateMenu("Values / Number")]
    [NodeDefaultName("Number")]
    [NodeColor(0.42f, 0.82f, 0.69f)]
    public sealed class NumberNode : SugarDemoNode
    {
        public NumberOperation operation;
        public float constant = 1;
        public InputPort<float> a = new InputPort<float>("A", 1);
        public InputPort<float> b = new InputPort<float>("B", 1);
        public OutputPort<float> result = new OutputPort<float>("Result");

        protected override void Init()
        {
            InitPort("a", a);
            InitPort("b", b);
            InitPort("result", result);
        }

        protected override string ShowTips() => operation == NumberOperation.Constant ? $"Constant  {constant:G}" : operation.ToString();
        public override object GetValue(OutputPort port)
        {
            switch (operation)
            {
                case NumberOperation.Add: return a.Value + b.Value;
                case NumberOperation.Multiply: return a.Value * b.Value;
                default: return constant;
            }
        }

        public override NodeData CaptureData() => new NumberData { operation = operation, constant = constant };

        public override void RestoreData(NodeData data)
        {
            var state = (NumberData)data;
            operation = state.operation;
            constant = state.constant;
        }
    }
}
