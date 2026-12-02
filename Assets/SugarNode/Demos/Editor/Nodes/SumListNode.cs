using System;
using UnityEngine.Scripting;

namespace SugarNode.Samples
{
    [Preserve]
    [GraphType("sample.number.sum")]
    [CreateMenu("Values / Sum list")]
    [NodeDefaultName("Sum list")]
    [NodeColor(0.45f, 0.87f, 0.70f)]
    public sealed class SumListNode : SugarDemoNode
    {
        public ListPort<InputPort<float>> values = new ListPort<InputPort<float>>();
        public OutputPort<float> result = new OutputPort<float>("Total");

        protected override void Init()
        {
            InitPortList("values", "Terms", values);
            InitPort("result", result);
        }

        public override object GetValue(OutputPort port)
        {
            var value = 0f;
            foreach (var input in values) value += input.Value;
            return value;
        }

        protected override string ShowTips() => $"Sum of {values.Count} terms";
    }
}
