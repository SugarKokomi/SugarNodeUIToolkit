using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SugarNode
{
    [Serializable]
    public sealed class GraphEdge
    {
        public string output;
        public string input;

        public GraphEdge(string output, string input)
        {
            this.output = output;
            this.input = input;
        }
    }

    public abstract class Graph : ScriptableObject
    {
        [SerializeField, HideInInspector] private List<Node> nodes = new List<Node>();
        [SerializeField, HideInInspector] private List<GraphEdge> edges = new List<GraphEdge>();
        [SerializeField, HideInInspector] private int edgeVersion;

        [NonSerialized] private Dictionary<string, Port> ports;
        [NonSerialized] private readonly HashSet<OutputPort> evaluating = new HashSet<OutputPort>();
        [NonSerialized] private readonly List<string> issues = new List<string>();
        [NonSerialized] private readonly List<GraphDiagnostic> diagnostics = new List<GraphDiagnostic>();

        public IReadOnlyList<Node> Nodes => nodes;
        public IReadOnlyList<GraphEdge> Edges { get { TryBuildAllRuntimeCache(); return edges; } }
        public IReadOnlyList<string> Issues { get { TryBuildAllRuntimeCache(); return issues; } }
        internal IReadOnlyList<GraphDiagnostic> Diagnostics { get { TryBuildAllRuntimeCache(); return diagnostics; } }

        public bool Allows(Type type)
        {
            if (type == null || type.IsAbstract || type.ContainsGenericParameters || !typeof(Node).IsAssignableFrom(type)) return false;
            var rules = (OnlyAllowNodeAttribute[])Attribute.GetCustomAttributes(GetType(), typeof(OnlyAllowNodeAttribute), true);
            return rules.Length == 0 || rules.Any(rule => rule.nodeType?.IsAssignableFrom(type) == true);
        }

        public Port FindPort(string id)
        {
            TryBuildAllRuntimeCache();
            return id != null && ports.TryGetValue(id, out var port) ? port : null;
        }

        public InputPort GetInputPort(string id) => FindPort(id) as InputPort;
        public OutputPort GetOutputPort(string id) => FindPort(id) as OutputPort;

        public void TryBuildAllRuntimeCache()
        {
            if (ports != null) return;

            var index = new Dictionary<string, Port>(StringComparer.Ordinal);
            var nodeIds = new HashSet<string>(StringComparer.Ordinal);
            issues.Clear();
            diagnostics.Clear();
            foreach (var node in nodes)
            {
                if (node == null)
                {
                    ReportIssue("The graph contains a missing node asset.");
                    continue;
                }

                node.m_graph = this;
                if (string.IsNullOrEmpty(node.guid)) node.guid = Guid.NewGuid().ToString("N");
                if (!nodeIds.Add(node.guid)) ReportIssue("Duplicate node ID on {0}.", node.name);
                node.RebuildPorts();
                foreach (var port in node.Inputs.Cast<Port>().Concat(node.Outputs))
                {
                    if (!index.TryAdd(port.Guid, port)) ReportIssue("Duplicate port ID on {0}: {1}.", node.name, port.PortName);
                }
            }

            if (edgeVersion == 0)
            {
                foreach (var output in index.Values.OfType<OutputPort>())
                {
                    if (output.m_connectionsGUID == null) continue;
                    foreach (var inputId in output.m_connectionsGUID)
                    {
                        if (!edges.Exists(edge => edge != null && edge.output == output.Guid && edge.input == inputId))
                            edges.Add(new GraphEdge(output.Guid, inputId));
                    }
                }
                edgeVersion = 1;
            }

            var seen = new HashSet<(string, string)>();
            foreach (var edge in edges)
            {
                if (edge == null || string.IsNullOrEmpty(edge.output) || string.IsNullOrEmpty(edge.input)
                    || !index.TryGetValue(edge.output, out var source) || source is not OutputPort output
                    || !index.TryGetValue(edge.input, out var target) || target is not InputPort input)
                {
                    ReportIssue("A connection has a missing endpoint.");
                    continue;
                }

                if (!seen.Add((edge.output, edge.input)) || !AreCompatible(output, input)
                    || AtCapacity(output.Capacity, output.Connections.Count)
                    || AtCapacity(input.Capacity, input.Connections.Count))
                {
                    ReportIssue("Invalid connection: {0} → {1}.", output.Node.name, input.Node.name);
                    continue;
                }

                output.Attach(input);
                input.Attach(output);
            }
            ports = index;
        }

        private void ReportIssue(string template, params object[] arguments)
        {
            var diagnostic = new GraphDiagnostic(template, arguments);
            diagnostics.Add(diagnostic);
            issues.Add(diagnostic.GetText());
        }

        public void TryClearAllRuntimeCache() => ports = null;

        internal void RefreshEditedPorts(IEnumerable<string> previousIds)
        {
            var removed = new HashSet<string>(previousIds, StringComparer.Ordinal);
            TryClearAllRuntimeCache();
            TryBuildAllRuntimeCache();
            removed.ExceptWith(ports.Keys);
            if (edges.RemoveAll(edge => edge != null && (removed.Contains(edge.input) || removed.Contains(edge.output))) == 0)
                return;
            TryClearAllRuntimeCache();
            TryBuildAllRuntimeCache();
        }

        public void AddNode(Node node)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));
            if (!Allows(node.GetType()) || (node.graph != null && node.graph != this))
                throw GraphDiagnostic.InvalidArgument("This graph cannot own the supplied node.", nameof(node));
            if (nodes.Contains(node)) return;
            if (string.IsNullOrEmpty(node.guid)) node.guid = Guid.NewGuid().ToString("N");
            if (nodes.Any(other => other != null && other.guid == node.guid))
                throw GraphDiagnostic.InvalidArgument("A node with this ID is already in the graph.", nameof(node));
            node.m_graph = this;
            nodes.Add(node);
            TryClearAllRuntimeCache();
        }

        public bool DeleteNode(Node node)
        {
            TryBuildAllRuntimeCache();
            if (!nodes.Remove(node)) return false;
            if (node != null)
            {
                var ids = new HashSet<string>(node.Inputs.Cast<Port>().Concat(node.Outputs).Select(port => port.Guid));
                edges.RemoveAll(edge => edge != null && (ids.Contains(edge.output) || ids.Contains(edge.input)));
                node.m_graph = null;
            }

            TryClearAllRuntimeCache();
            return true;
        }

        public bool CanConnect(OutputPort output, InputPort input, bool replaceInput = false)
        {
            TryBuildAllRuntimeCache();
            if (!AreCompatible(output, input) || FindPort(output.Guid) != output || FindPort(input.Guid) != input)
                return false;
            if (edges.Exists(edge => edge != null && edge.output == output.Guid && edge.input == input.Guid)) return false;
            return !AtCapacity(output.Capacity, output.Connections.Count)
                && (!AtCapacity(input.Capacity, input.Connections.Count) || (replaceInput && input.Capacity == 1));
        }

        public bool ConnectPort(string output, string input, bool replaceInput = false)
            => ConnectPort(GetOutputPort(output), GetInputPort(input), replaceInput);

        public bool ConnectPort(OutputPort output, InputPort input, bool replaceInput = false)
        {
            if (!CanConnect(output, input, replaceInput)) return false;
            if (replaceInput && input.Capacity == 1) edges.RemoveAll(edge => edge != null && edge.input == input.Guid);
            edges.Add(new GraphEdge(output.Guid, input.Guid));
            TryClearAllRuntimeCache();
            TryBuildAllRuntimeCache();
            return true;
        }

        public bool DisConnectPort(string output, string input)
        {
            TryBuildAllRuntimeCache();
            if (edges.RemoveAll(edge => edge != null && edge.output == output && edge.input == input) == 0) return false;
            TryClearAllRuntimeCache();
            TryBuildAllRuntimeCache();
            return true;
        }

        public bool DisConnectPort(OutputPort output, InputPort input) => DisConnectPort(output.Guid, input.Guid);

        public Port AddListPort(Node node, PortList list, string label)
        {
            RequireList(node, list);
            var port = list.Append(label);
            TryClearAllRuntimeCache();
            TryBuildAllRuntimeCache();
            return port;
        }

        public void RenameListPort(Node node, PortList list, int index, string label)
        {
            RequireList(node, list);
            var port = list.Get(index);
            if (!string.IsNullOrWhiteSpace(label)) port.portName = label.Trim();
        }

        public void MoveListPort(Node node, PortList list, int from, int to)
        {
            RequireList(node, list);
            if ((uint)from >= (uint)list.Count || (uint)to >= (uint)list.Count) throw new ArgumentOutOfRangeException();
            list.Move(from, to);
            TryClearAllRuntimeCache();
            TryBuildAllRuntimeCache();
        }

        public void RemoveListPort(Node node, PortList list, int index)
        {
            RequireList(node, list);
            var id = list.Get(index).Guid;
            list.RemoveAt(index);
            edges.RemoveAll(edge => edge != null && (edge.input == id || edge.output == id));
            TryClearAllRuntimeCache();
            TryBuildAllRuntimeCache();
        }

        internal object Evaluate(OutputPort output)
        {
            if (!evaluating.Add(output))
                throw GraphDiagnostic.InvalidOperation("Cyclic value evaluation at {0}/{1}.", output.Node.name, output.PortName);
            try { return output.Node.GetValue(output); }
            finally { evaluating.Remove(output); }
        }

        internal void SetImportedEdges(IEnumerable<GraphEdge> connections)
        {
            edges = connections.Select(edge => new GraphEdge(edge.output, edge.input)).ToList();
            edgeVersion = 1;
            TryClearAllRuntimeCache();
        }

        private void RequireList(Node node, PortList list)
        {
            TryBuildAllRuntimeCache();
            if (node == null || node.graph != this || list == null || !node.PortLists.Contains(list))
                throw GraphDiagnostic.InvalidArgument("The port list does not belong to this graph.");
        }

        private static bool AtCapacity(int capacity, int count) => capacity > 0 && count >= capacity;

        private static bool AreCompatible(OutputPort output, InputPort input)
        {
            return output != null && input != null && output.Node != null && input.Node != null
                && output.Node != input.Node
                && (input.ValueType == typeof(void) ? output.ValueType == typeof(void)
                    : output.ValueType != typeof(void) && input.ValueType.IsAssignableFrom(output.ValueType))
                && output.Accepts(input) && input.Accepts(output);
        }
    }
}
