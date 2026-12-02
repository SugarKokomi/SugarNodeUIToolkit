using UnityEngine;

namespace SugarNode
{
    [CreateAssetMenu(menuName = "SugarNode/Graph Data", fileName = "Graph Data")]
    public sealed class GraphDataAsset : ScriptableObject, IGraphStore
    {
        [SerializeField] private GraphData document = new GraphData();
        public GraphData Load() => document;
        public void Save(GraphData data) => document = data;
    }
}
