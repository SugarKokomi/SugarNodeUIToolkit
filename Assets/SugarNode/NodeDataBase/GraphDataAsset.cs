using UnityEngine;

namespace SugarNode
{
    /// <summary>
    /// 用 Unity 资产保存结构化的图文档。
    /// <para>Stores a structured graph document in a Unity asset.</para>
    /// </summary>
    [CreateAssetMenu(menuName = "SugarNode/Graph Data", fileName = "Graph Data")]
    public sealed class GraphDataAsset : ScriptableObject, IGraphStore
    {
        /// <summary>
        /// 获取该资产中保存的图文档。
        /// <para>Gets the graph document stored in this asset.</para>
        /// </summary>
        [SerializeField] private GraphData document = new GraphData();
        public GraphData Load() => document;

        /// <summary>
        /// 用新的图文档替换该资产的数据。调用方负责写入 Unity 资产文件。
        /// <para>Replaces the document in this asset. The caller is responsible for persisting the Unity asset file.</para>
        /// </summary>
        public void Save(GraphData data) => document = data;
    }
}
