namespace SugarNode.Editor.Demos
{
    [GraphType("demo.theme.mixer")]
    [CreateMenu("Lighting/Mixer")]
    [NodeColor(0.87f, 0.61f, 0.28f)]
    [NodeWidth(265)]
    public sealed class ThemeMixerNode : ThemeNode
    {
        public InputPort<float> dock = new InputPort<float>("Dock");
        public InputPort<float> beacon = new InputPort<float>("Beacon");
        public OutputPort<float> intensity = new OutputPort<float>("Intensity");

        public override object GetValue(OutputPort port) => (dock.Value + beacon.Value) / 2f;
        protected override string ShowTips() => "Average the dock and beacon signals";
    }
}
