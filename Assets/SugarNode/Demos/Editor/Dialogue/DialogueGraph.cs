using UnityEngine;

namespace SugarNode.Editor.Demos
{
    [GraphType("demo.dialogue")]
    [OnlyAllowNode(typeof(DialogueNode))]
    [RequiredNode(typeof(DialogueStartNode), maxNum = 1)]
    [CreateAssetMenu(menuName = "SugarNode Examples/Dialogue", fileName = "Dialogue")]
    public sealed class DialogueGraph : Graph { }

    public abstract class DialogueNode : Node { }
}
