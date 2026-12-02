using UnityEngine;
using UnityEngine.Scripting;

namespace SugarNode.Samples
{
    [Preserve]
    [GraphType("sample.graph")]
    [OnlyAllowNode(typeof(SugarDemoNode))]
    [CreateAssetMenu(menuName = "SugarNode/Demo Graph", fileName = "Demo Graph")]
    public sealed class SugarDemoGraph : Graph { }
}
