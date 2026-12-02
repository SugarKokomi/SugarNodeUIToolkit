using UnityEngine;

namespace SugarNode.Editor.Demos
{
    [GraphType("demo.theme.signal")]
    [CreateMenu("Lighting/Signal")]
    [NodeColor(0.59f, 0.41f, 0.83f)]
    public sealed class ThemeSignalNode : ThemeNode
    {
        [Range(0, 1)] public float level;
        public OutputPort<float> levelOut = new OutputPort<float>("Level");

        public override object GetValue(OutputPort port) => level;
        protected override string ShowTips() => $"Signal {level:P0}";
    }
}
