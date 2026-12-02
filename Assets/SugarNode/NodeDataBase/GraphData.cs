using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace SugarNode
{
    /// <summary>
    /// 为图或节点声明持久化时使用的稳定类型 ID。节点可同时绑定自定义数据类型。
    /// <para>Declares a stable persisted type ID for a graph or node. Nodes may also declare a custom payload type.</para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class GraphTypeAttribute : Attribute
    {
        public string Id { get; }
        public Type DataType { get; }

        /// <summary>
        /// 声明类型 ID 和可选的节点数据类型。
        /// <para>Declares a type ID and an optional node payload type.</para>
        /// </summary>
        public GraphTypeAttribute(string id, Type dataType = null)
        {
            Id = id;
            DataType = dataType;
        }
    }

    /// <summary>
    /// 节点附加业务数据的基类。使用可序列化的派生类型。
    /// <para>Base class for additional node payloads. Use a serializable derived type.</para>
    /// </summary>
    [Serializable]
    public abstract class NodeData { }

    /// <summary>
    /// 保存图类型、版本、节点和边的存储模型，可供不同后端共用。
    /// <para>Storage model shared by graph backends, containing the graph type, version, nodes, and edges.</para>
    /// </summary>
    [Serializable]
    public sealed class GraphData
    {
        public const int CurrentVersion = 2;
        internal static bool SupportsVersion(int version) => version == 1 || version == CurrentVersion;
        public int version = CurrentVersion;
        public string graphType;
        public string title;
        public bool includesLayout = true;
        public List<NodeRecord> nodes = new List<NodeRecord>();
        public List<GraphEdge> edges = new List<GraphEdge>();
    }

    /// <summary>
    /// 保存一个节点的类型、身份、字段数据和端口记录。
    /// <para>Stores the type, identity, field data, and port records for one node.</para>
    /// </summary>
    [Serializable]
    public sealed class NodeRecord
    {
        public string id;
        public string type;
        public string title;
        public Vector2 position;
        public string fieldsJson;
        public List<PortRecord> ports = new List<PortRecord>();
        public List<PortListRecord> lists = new List<PortListRecord>();
        [SerializeReference] public NodeData data;
    }

    /// <summary>
    /// 保存一个手动注册端口的 ID、槽位和默认值。
    /// <para>Stores the ID, slot, and default value of a manually registered port.</para>
    /// </summary>
    [Serializable]
    public sealed class PortRecord
    {
        public string id;
        public string slot;
        public string label;
        public int capacity;
        public string defaultJson;

        internal static PortRecord Capture(Port port) => new PortRecord
        {
            id = port.Guid,
            slot = port.Slot,
            label = port.PortName,
            capacity = port.Capacity,
            defaultJson = port.SaveDefault()
        };

        internal void Apply(Port port)
        {
            port.m_guid = id;
            port.portName = label;
            port.m_maxConnectionCount = capacity;
            port.LoadDefault(defaultJson);
        }
    }

    /// <summary>
    /// 保存一个手动注册端口列表的稳定键和条目。
    /// <para>Stores the stable key and entries of a manually registered port list.</para>
    /// </summary>
    [Serializable]
    public sealed class PortListRecord
    {
        public string key;
        public List<PortRecord> ports = new List<PortRecord>();
    }

    /// <summary>
    /// 为一份图文档定义存取接口。实现此接口即可接入自己的存储方式。
    /// <para>Defines storage for one graph document. Implement it to provide a custom storage backend.</para>
    /// </summary>
    public interface IGraphStore
    {
        /// <summary>
        /// 读取存储中的图文档。
        /// <para>Loads the graph document from storage.</para>
        /// </summary>
        GraphData Load();

        /// <summary>
        /// 保存图文档。
        /// <para>Saves the graph document to storage.</para>
        /// </summary>
        void Save(GraphData data);
    }

    /// <summary>
    /// 在图文档的稳定类型 ID 和 CLR 类型之间转换。
    /// <para>Maps between the stable type IDs in graph documents and their CLR types.</para>
    /// </summary>
    public sealed class GraphTypeRegistry
    {
        private readonly Dictionary<string, (Type Type, Type Data)> entries = new Dictionary<string, (Type, Type)>(StringComparer.Ordinal);
        private readonly Dictionary<Type, string> ids = new Dictionary<Type, string>();

        /// <summary>
        /// 显式注册图或节点类型及其稳定 ID。可同时绑定节点的业务数据类型。
        /// <para>Explicitly registers a graph or node type and its stable ID, with an optional node payload type.</para>
        /// </summary>
        public void Register(Type type, string id, Type dataType = null)
        {
            if (type == null || type.IsAbstract || type.ContainsGenericParameters || string.IsNullOrWhiteSpace(id)
                || (!typeof(Graph).IsAssignableFrom(type) && !typeof(Node).IsAssignableFrom(type)))
                throw GraphDiagnostic.InvalidArgument("Register a concrete graph or node type with a stable ID.");
            if (dataType != null && (!typeof(Node).IsAssignableFrom(type) || dataType.IsAbstract
                || dataType.ContainsGenericParameters || !dataType.IsSerializable || !typeof(NodeData).IsAssignableFrom(dataType)))
                throw GraphDiagnostic.InvalidArgument("Register a concrete, serializable NodeData type for a node.");
            if (entries.TryGetValue(id, out var existing) && existing != (type, dataType))
                throw GraphDiagnostic.InvalidOperation("Duplicate SugarNode type ID: {0}.", id);
            if (ids.TryGetValue(type, out var oldId) && oldId != id)
                throw GraphDiagnostic.InvalidOperation("{0} is already registered as {1}.", type.Name, oldId);

            entries[id] = (type, dataType);
            ids[type] = id;
        }

        /// <summary>
        /// 从 <c>GraphType</c> 特性读取此类型的注册信息。
        /// <para>Registers the type using its <c>GraphType</c> attribute.</para>
        /// </summary>
        public void Register(Type type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            var attribute = type.GetCustomAttribute<GraphTypeAttribute>();
            if (attribute == null) throw GraphDiagnostic.InvalidArgument("{0} requires a GraphType attribute or explicit registration.", null, type.Name);
            Register(type, attribute.Id, attribute.DataType);
        }

        /// <summary>
        /// 查找已注册类型的稳定 ID。
        /// <para>Gets the stable ID of a registered type.</para>
        /// </summary>
        public string IdOf(Type type) => ids.TryGetValue(type, out var id)
            ? id : throw GraphDiagnostic.InvalidArgument("Register {0} before exporting this graph.", null, type.Name);

        /// <summary>
        /// 根据稳定 ID 获取注册的类型及其可选业务数据类型。
        /// <para>Resolves a stable ID to its registered type and optional node payload type.</para>
        /// </summary>
        public (Type Type, Type Data) Resolve(string id)
        {
            if (id != null && entries.TryGetValue(id, out var entry)) return entry;
            throw GraphDiagnostic.InvalidFormat("Unknown SugarNode type: {0}.", id);
        }

        /// <summary>
        /// 扫描已加载程序集中的 <c>GraphType</c> 特性并建立注册表。
        /// <para>Builds a registry from <c>GraphType</c> attributes in loaded assemblies.</para>
        /// </summary>
        public static GraphTypeRegistry Discover()
        {
            var registry = new GraphTypeRegistry();
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic) continue;
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException error) { types = error.Types; }

                foreach (var type in types)
                {
                    if (type != null && !type.IsAbstract && !type.ContainsGenericParameters && type.IsDefined(typeof(GraphTypeAttribute), false))
                        registry.Register(type);
                }
            }
            return registry;
        }
    }

    /// <summary>
    /// 在实时图实例与独立于存储格式的图文档之间转换。
    /// <para>Converts between live graph instances and storage-independent graph documents.</para>
    /// </summary>
    public static class GraphDataConverter
    {
        /// <summary>
        /// 将图转为存储文档。用于运行时导出时可省略画布坐标。
        /// <para>Captures a graph as a storage document, with optional canvas positions for runtime exports.</para>
        /// </summary>
        public static GraphData Capture(Graph graph, GraphTypeRegistry registry, bool includeLayout = true)
        {
            graph.TryBuildAllRuntimeCache();
            if (graph.Issues.Count != 0) throw graph.Diagnostics[0].AsInvalidOperation();
            var result = new GraphData
            {
                graphType = registry.IdOf(graph.GetType()),
                title = graph.name,
                includesLayout = includeLayout
            };
            foreach (var node in graph.Nodes)
            {
                var record = new NodeRecord
                {
                    id = node.guid,
                    type = registry.IdOf(node.GetType()),
                    title = node.name,
                    position = includeLayout ? node.gridPos : Vector2.zero,
                    data = node.CaptureData(),
                    fieldsJson = GraphJson.CaptureFields(node)
                };

                var expectedData = registry.Resolve(record.type).Data;
                if (record.data != null && record.data.GetType() != expectedData)
                    throw GraphDiagnostic.InvalidOperation("{0} returned unregistered node data.", node.name);

                HashSet<Port> dynamicPorts = null;
                foreach (var list in node.PortLists)
                {
                    if (list.FieldPath != null) continue;
                    dynamicPorts ??= new HashSet<Port>();
                    var listRecord = new PortListRecord { key = list.Key };
                    for (var i = 0; i < list.Count; i++)
                    {
                        var port = list.Get(i);
                        dynamicPorts.Add(port);
                        listRecord.ports.Add(PortRecord.Capture(port));
                    }
                    record.lists.Add(listRecord);
                }

                foreach (var port in node.AllPorts)
                {
                    if (port.FieldPath == null && dynamicPorts?.Contains(port) != true)
                        record.ports.Add(PortRecord.Capture(port));
                }
                result.nodes.Add(record);
            }
            result.edges.AddRange(graph.Edges.Select(edge => new GraphEdge(edge.output, edge.input)));
            return result;
        }

        /// <summary>
        /// 从图文档创建独立的图实例，还原节点字段、端口和连线。
        /// <para>Creates an independent graph instance and restores its node fields, ports, and connections.</para>
        /// </summary>
        public static Graph Create(GraphData data, GraphTypeRegistry registry)
        {
            if (data == null || !GraphData.SupportsVersion(data.version) || data.nodes == null || data.edges == null)
                throw GraphDiagnostic.InvalidFormat("Unsupported or incomplete SugarNode graph.");

            var graphType = registry.Resolve(data.graphType).Type;
            if (!typeof(Graph).IsAssignableFrom(graphType)) throw GraphDiagnostic.InvalidFormat("The document does not name a graph type.");
            var graph = (Graph)ScriptableObject.CreateInstance(graphType);
            graph.name = data.title;
            var created = new List<Node>();

            try
            {
                foreach (var record in data.nodes)
                {
                    if (record == null || string.IsNullOrWhiteSpace(record.id) || record.ports == null || record.lists == null)
                        throw GraphDiagnostic.InvalidFormat("Incomplete node record.");

                    var entry = registry.Resolve(record.type);
                    if (!graph.Allows(entry.Type)) throw GraphDiagnostic.InvalidFormat("Node type {0} is not allowed in this graph.", record.type);
                    if (record.data != null && record.data.GetType() != entry.Data)
                        throw GraphDiagnostic.InvalidFormat("Unexpected node data for {0}.", record.type);

                    var node = (Node)ScriptableObject.CreateInstance(entry.Type);
                    created.Add(node);
                    if (!string.IsNullOrEmpty(record.fieldsJson))
                        GraphJson.RestoreFields(node, record.fieldsJson);
                    node.guid = record.id;
                    node.name = record.title;
                    node.gridPos = record.position;
                    if (record.data != null) node.RestoreData(record.data);
                    graph.AddNode(node);
                    RestoreRegisteredPorts(node, record);
                }

                if (data.edges.Any(edge => edge == null)) throw GraphDiagnostic.InvalidFormat("The document contains an empty edge.");
                graph.SetImportedEdges(data.edges);
                graph.TryBuildAllRuntimeCache();
                if (graph.Issues.Count != 0) throw graph.Diagnostics[0].AsInvalidFormat();
                return graph;
            }
            catch
            {
                foreach (var node in created) DestroyTransient(node);
                DestroyTransient(graph);
                throw;
            }
        }

        private static void RestoreRegisteredPorts(Node node, NodeRecord record)
        {
            // Field-declared ports already carry their data. The graph builds their index once all nodes have loaded.
            if (record.lists.Count == 0 && record.ports.Count == 0) return;
            node.RebuildPorts();
            var listKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var savedList in record.lists)
            {
                if (savedList == null || savedList.ports == null || !listKeys.Add(savedList.key))
                    throw GraphDiagnostic.InvalidFormat("Invalid port list in {0}.", record.title);

                var list = node.PortLists.FirstOrDefault(candidate => candidate.Key == savedList.key)
                    ?? throw GraphDiagnostic.InvalidFormat("Unknown port list: {0}.", savedList.key);
                list.Clear();
                foreach (var savedPort in savedList.ports)
                {
                    ValidatePort(savedPort);
                    savedPort.Apply(list.Append(savedPort.label));
                }
            }

            if (record.ports.Count == 0) return;
            if (record.lists.Count > 0) node.RebuildPorts();
            var bySlot = node.AllPorts.ToDictionary(port => port.Slot);
            var restored = new HashSet<string>(StringComparer.Ordinal);
            foreach (var savedPort in record.ports)
            {
                ValidatePort(savedPort);
                if (savedPort.slot == null || !restored.Add(savedPort.slot) || !bySlot.TryGetValue(savedPort.slot, out var port))
                    throw GraphDiagnostic.InvalidFormat("Invalid port slot: {0}.", savedPort.slot);
                savedPort.Apply(port);
            }
        }

        private static void ValidatePort(PortRecord port)
        {
            if (port == null || string.IsNullOrWhiteSpace(port.id))
                throw GraphDiagnostic.InvalidFormat("A saved port must have an ID.");
        }

        private static void DestroyTransient(UnityEngine.Object obj)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
