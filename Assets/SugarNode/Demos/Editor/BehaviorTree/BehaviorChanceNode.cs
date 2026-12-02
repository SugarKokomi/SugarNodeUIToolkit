using UnityEngine;

namespace SugarNode.Editor.Demos
{
    [GraphType("demo.behavior.chance")]
    [CreateMenu("Behavior/Probability selector")]
    public sealed class BehaviorChanceNode : BehaviorNode
    {
        [Range(0f, 1f)] public float successChance = 0.5f;
        public OutputPort success = new OutputPort("Below threshold", capacity: 1);
        public OutputPort failure = new OutputPort("Otherwise", capacity: 1);

        protected override string ShowTips() => $"Probability {successChance:P0}";

        internal BehaviorLogNode Select(float roll)
        {
            var output = successChance >= 1f || roll < successChance ? success : failure;
            return output.Connection?.Node as BehaviorLogNode;
        }
    }
}
