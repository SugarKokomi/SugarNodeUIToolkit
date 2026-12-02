using UnityEngine;

namespace SugarNode.Editor.Demos
{
    [GraphType("demo.behavior")]
    [OnlyAllowNode(typeof(BehaviorNode))]
    [RequiredNode(typeof(BehaviorChanceNode), maxNum = 1)]
    [CreateAssetMenu(menuName = "SugarNode Examples/Behavior Tree", fileName = "Behavior Tree")]
    public sealed class BehaviorGraph : Graph { }

    public abstract class BehaviorNode : Node { }
}
