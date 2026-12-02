using System;
using UnityEngine;

namespace SugarNode
{
    [CreateAssetMenu(menuName = "SugarNode/JSON Graph Reference", fileName = "JSON Graph")]
    public sealed class JsonGraphAsset : ScriptableObject
    {
        [SerializeField] private TextAsset source;
        public TextAsset Source => source;

        public Graph CreateGraph(GraphTypeRegistry registry = null)
        {
            if (source == null) throw GraphDiagnostic.InvalidOperation("Assign a SugarNode JSON TextAsset.");
            registry ??= GraphTypeRegistry.Discover();
            var store = new JsonGraphStore(registry, () => source.text);
            return GraphDataConverter.Create(store.Load(), registry);
        }
    }
}
