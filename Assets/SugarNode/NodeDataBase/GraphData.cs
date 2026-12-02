using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace SugarNode
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class GraphTypeAttribute : Attribute
    {
        public string Id { get; }
        public Type DataType { get; }
        public GraphTypeAttribute(string id, Type dataType = null)
        {
            Id = id;
            DataType = dataType;
        }
    }

    [Serializable]
    public abstract class NodeData { }

    [Serializable]
    public sealed class GraphData
    {
        public const int CurrentVersion = 1;
        public int version = CurrentVersion;
        public string graphType;
        public string title;
        public bool includesLayout = true;
        public List<NodeRecord> nodes = new List<NodeRecord>();
        public List<GraphEdge> edges = new List<GraphEdge>();
    }

    [Serializable]
    public sealed class NodeRecord
    {
        public string id;
        public string type;
        public string title;
        public Vector2 position;
        public List<PortRecord> ports = new List<PortRecord>();
        public List<PortListRecord> lists = new List<PortListRecord>();
        [SerializeReference] public NodeData data;
    }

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

    [Serializable]
    public sealed class PortListRecord
    {
        public string key;
        public List<PortRecord> ports = new List<PortRecord>();
    }

    /// <summary>A source bound to one graph document. Format-specific implementations live outside the model.</summary>
    public interface IGraphStore
    {
        GraphData Load();
        void Save(GraphData data);
    }

    public sealed class GraphTypeRegistry
    {
        private readonly Dictionary<string, (Type Type, Type Data)> entries = new Dictionary<string, (Type, Type)>(StringComparer.Ordinal);
        private readonly Dictionary<Type, string> ids = new Dictionary<Type, string>();

        public void Register(Type type, string id, Type dataType = null)
        {
            if (type == null || type.IsAbstract || type.ContainsGenericParameters || string.IsNullOrWhiteSpace(id)
                || (!typeof(Graph).IsAssignableFrom(type) && !typeof(Node).IsAssignableFrom(type)))
                throw new ArgumentException("Register a concrete graph or node type with a stable ID.");
            if (dataType != null && (!typeof(Node).IsAssignableFrom(type) || dataType.IsAbstract
                || dataType.ContainsGenericParameters || !dataType.IsSerializable || !typeof(NodeData).IsAssignableFrom(dataType)))
                throw new ArgumentException("Register a concrete, serializable NodeData type for a node.");
            if (entries.TryGetValue(id, out var existing) && existing != (type, dataType))
                throw new InvalidOperationException($"Duplicate SugarNode type ID: {id}.");
            if (ids.TryGetValue(type, out var oldId) && oldId != id)
                throw new InvalidOperationException($"{type.Name} is already registered as {oldId}.");

            entries[id] = (type, dataType);
            ids[type] = id;
        }

        public void Register(Type type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            var attribute = type.GetCustomAttribute<GraphTypeAttribute>();
            if (attribute == null) throw new ArgumentException($"{type.Name} requires a GraphType attribute or explicit registration.");
            Register(type, attribute.Id, attribute.DataType);
        }

        public string IdOf(Type type) => ids.TryGetValue(type, out var id)
            ? id : throw new ArgumentException($"Register {type.Name} before exporting this graph.");

        public (Type Type, Type Data) Resolve(string id)
        {
            if (id != null && entries.TryGetValue(id, out var entry)) return entry;
            throw new FormatException($"Unknown SugarNode type: {id}.");
        }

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

    public static class GraphDataConverter
    {
        public static GraphData Capture(Graph graph, GraphTypeRegistry registry, bool includeLayout = true)
        {
            graph.TryBuildAllRuntimeCache();
            if (graph.Issues.Count != 0) throw new InvalidOperationException(graph.Issues[0]);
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
                    data = node.CaptureData()
                };

                var expectedData = registry.Resolve(record.type).Data;
                if (record.data != null && record.data.GetType() != expectedData)
                    throw new InvalidOperationException($"{node.name} returned unregistered node data.");

                var dynamicPorts = new HashSet<Port>();
                foreach (var list in node.PortLists)
                {
                    var listRecord = new PortListRecord { key = list.Key };
                    for (var i = 0; i < list.Count; i++)
                    {
                        var port = list.Get(i);
                        dynamicPorts.Add(port);
                        listRecord.ports.Add(PortRecord.Capture(port));
                    }
                    record.lists.Add(listRecord);
                }

                foreach (var port in node.Inputs.Cast<Port>().Concat(node.Outputs))
                {
                    if (!dynamicPorts.Contains(port)) record.ports.Add(PortRecord.Capture(port));
                }
                result.nodes.Add(record);
            }
            result.edges.AddRange(graph.Edges.Select(edge => new GraphEdge(edge.output, edge.input)));
            return result;
        }

        public static Graph Create(GraphData data, GraphTypeRegistry registry)
        {
            if (data == null || data.version != GraphData.CurrentVersion || data.nodes == null || data.edges == null)
                throw new FormatException("Unsupported or incomplete SugarNode graph.");

            var graphType = registry.Resolve(data.graphType).Type;
            if (!typeof(Graph).IsAssignableFrom(graphType)) throw new FormatException("The document does not name a graph type.");
            var graph = (Graph)ScriptableObject.CreateInstance(graphType);
            graph.name = data.title;
            var created = new List<Node>();

            try
            {
                foreach (var record in data.nodes)
                {
                    if (record == null || string.IsNullOrWhiteSpace(record.id) || record.ports == null || record.lists == null)
                        throw new FormatException("Incomplete node record.");

                    var entry = registry.Resolve(record.type);
                    if (!graph.Allows(entry.Type)) throw new FormatException($"Node type {record.type} is not allowed in this graph.");
                    if (record.data != null && record.data.GetType() != entry.Data)
                        throw new FormatException($"Unexpected node data for {record.type}.");

                    var node = (Node)ScriptableObject.CreateInstance(entry.Type);
                    created.Add(node);
                    node.guid = record.id;
                    node.name = record.title;
                    node.gridPos = record.position;
                    if (record.data != null) node.RestoreData(record.data);
                    graph.AddNode(node);
                    RestorePorts(node, record);
                }

                if (data.edges.Any(edge => edge == null)) throw new FormatException("The document contains an empty edge.");
                graph.SetImportedEdges(data.edges);
                graph.TryBuildAllRuntimeCache();
                if (graph.Issues.Count != 0) throw new FormatException(graph.Issues[0]);
                return graph;
            }
            catch
            {
                foreach (var node in created) DestroyTransient(node);
                DestroyTransient(graph);
                throw;
            }
        }

        private static void RestorePorts(Node node, NodeRecord record)
        {
            node.RebuildPorts();
            var listKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var savedList in record.lists)
            {
                if (savedList == null || savedList.ports == null || !listKeys.Add(savedList.key))
                    throw new FormatException($"Invalid port list in {record.title}.");

                var list = node.PortLists.FirstOrDefault(candidate => candidate.Key == savedList.key)
                    ?? throw new FormatException($"Unknown port list: {savedList.key}.");
                list.Clear();
                foreach (var savedPort in savedList.ports)
                {
                    ValidatePort(savedPort);
                    savedPort.Apply(list.Append(savedPort.label));
                }
            }

            node.RebuildPorts();
            var bySlot = node.Inputs.Cast<Port>().Concat(node.Outputs).ToDictionary(port => port.Slot);
            var restored = new HashSet<string>(StringComparer.Ordinal);
            foreach (var savedPort in record.ports)
            {
                ValidatePort(savedPort);
                if (savedPort.slot == null || !restored.Add(savedPort.slot) || !bySlot.TryGetValue(savedPort.slot, out var port))
                    throw new FormatException($"Invalid port slot: {savedPort.slot}.");
                savedPort.Apply(port);
            }
        }

        private static void ValidatePort(PortRecord port)
        {
            if (port == null || string.IsNullOrWhiteSpace(port.id))
                throw new FormatException("A saved port must have an ID.");
        }

        private static void DestroyTransient(UnityEngine.Object obj)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
