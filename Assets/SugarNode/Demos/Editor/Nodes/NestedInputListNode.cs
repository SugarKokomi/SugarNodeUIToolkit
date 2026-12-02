using System;
using System.Collections.Generic;
using InputPortList = SugarNode.ListPort<SugarNode.InputPort>;

namespace SugarNode.Samples
{
    [GraphType("sample.dialogue.nested-input-lists")]
    [CreateMenu("Dialogue / Nested input lists")]
    [NodeDefaultName("Nested input lists")]
    [NodeWidth(360)]
    [NodeColor(0.46f, 0.79f, 0.67f)]
    public sealed class NestedInputListNode : SugarDemoNode
    {
        [Serializable]
        public sealed class MyClass
        {
            public InputPortList inputs = new InputPortList();
            public OutputPort outputs = new OutputPort("Next");
        }

        public List<MyClass> entries = new List<MyClass>();
    }
}
