namespace SugarNode.Editor.Demos
{
    [GraphType("demo.theme")]
    [OnlyAllowNode(typeof(ThemeNode))]
    public sealed class ThemeGraph : Graph { }

    public abstract class ThemeNode : Node { }
}
