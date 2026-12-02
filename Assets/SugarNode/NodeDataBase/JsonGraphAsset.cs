using System;
using UnityEngine;

namespace SugarNode
{
    /// <summary>
    /// 引用包含 SugarNode JSON 文档的 Unity 文本资产。
    /// <para>References a Unity text asset containing a SugarNode JSON document.</para>
    /// </summary>
    [CreateAssetMenu(menuName = "SugarNode/JSON Graph Reference", fileName = "JSON Graph")]
    public sealed class JsonGraphAsset : ScriptableObject
    {
        /// <summary>
        /// 获取提供图数据的 JSON 文本资产。
        /// <para>Gets the JSON text asset providing the graph data.</para>
        /// </summary>
        [SerializeField] private TextAsset source;
        public TextAsset Source => source;

        /// <summary>
        /// 从引用的文本创建独立图实例。可传入自建类型注册表。
        /// <para>Creates an independent graph from the referenced text, optionally with a caller-provided type registry.</para>
        /// </summary>
        public Graph CreateGraph(GraphTypeRegistry registry = null)
        {
            if (source == null) throw GraphDiagnostic.InvalidOperation("Assign a SugarNode JSON TextAsset.");
            registry ??= GraphTypeRegistry.Discover();
            var store = new JsonGraphStore(registry, () => source.text);
            return GraphDataConverter.Create(store.Load(), registry);
        }
    }
}
