using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SugarNode
{
    /// <summary>
    /// 保存一条从输出端口 ID 指向输入端口 ID 的连接。
    /// <para>Stores a connection from an output port ID to an input port ID.</para>
    /// </summary>
    [Serializable]
    public sealed class GraphEdge
    {
        public string output;
        public string input;

        /// <summary>
        /// 用两个端口的稳定 ID 创建连接记录。
        /// <para>Creates a connection record from two stable port IDs.</para>
        /// </summary>
        public GraphEdge(string output, string input)
        {
            this.output = output;
            this.input = input;
        }
    }

    /// <summary>
    /// 节点和连接的容器。声明派生类型可以定义自己的图及节点约束。
    /// <para>Holds nodes and connections. Derive from it to define a graph type with its own node constraints.</para>
    /// </summary>
    public abstract class Graph : ScriptableObject
    {
        [SerializeField, HideInInspector] private List<Node> nodes = new List<Node>();
        [SerializeField, HideInInspector] private List<GraphEdge> edges = new List<GraphEdge>();
        [SerializeField, HideInInspector] private int edgeVersion;

        [NonSerialized] private Dictionary<string, Port> ports;
        [NonSerialized] private readonly HashSet<OutputPort> evaluating = new HashSet<OutputPort>();
        [NonSerialized] private readonly List<string> issues = new List<string>();
        [NonSerialized] private readonly List<GraphDiagnostic> diagnostics = new List<GraphDiagnostic>();

        /// <summary>
        /// 获取图中的节点。通过 <c>AddNode</c> 和 <c>DeleteNode</c> 修改集合。
        /// <para>Gets the graph nodes. Use <c>AddNode</c> and <c>DeleteNode</c> to modify the collection.</para>
        /// </summary>
        public IReadOnlyList<Node> Nodes => nodes;

        /// <summary>
        /// 获取持久化的边记录。首次访问时会建立端口索引。
        /// <para>Gets the persisted edge records. The first access builds the port index.</para>
        /// </summary>
        public IReadOnlyList<GraphEdge> Edges { get { TryBuildAllRuntimeCache(); return edges; } }

        /// <summary>
        /// 获取建立连接时发现的问题，如缺失端点和重复 ID。
        /// <para>Gets connection validation issues, such as missing endpoints and duplicate IDs.</para>
        /// </summary>
        public IReadOnlyList<string> Issues { get { TryBuildAllRuntimeCache(); return issues; } }
        internal IReadOnlyList<GraphDiagnostic> Diagnostics { get { TryBuildAllRuntimeCache(); return diagnostics; } }

        /// <summary>
        /// 判断该图的类型规则是否允许指定节点类型。
        /// <para>Checks whether the graph's type rules allow the specified node type.</para>
        /// </summary>
        public bool Allows(Type type)
        {
            if (type == null || type.IsAbstract || type.ContainsGenericParameters || !typeof(Node).IsAssignableFrom(type)) return false;
            var rules = (OnlyAllowNodeAttribute[])Attribute.GetCustomAttributes(GetType(), typeof(OnlyAllowNodeAttribute), true);
            return rules.Length == 0 || rules.Any(rule => rule.nodeType?.IsAssignableFrom(type) == true);
        }

        /// <summary>
        /// 判断当前能否新增指定类型的节点，包括检查数量上限。
        /// <para>Checks whether another node of the specified type can be added within the graph's limits.</para>
        /// </summary>
        public bool CanAdd(Type type) => Allows(type) && !ReachedNodeLimit(type);

        private bool ReachedNodeLimit(Type type)
        {
            var rules = (RequiredNodeAttribute[])Attribute.GetCustomAttributes(GetType(), typeof(RequiredNodeAttribute), true);
            return rules.Any(rule => rule.maxNum != uint.MaxValue && rule.nodeType?.IsAssignableFrom(type) == true
                && nodes.Count(node => node != null && rule.nodeType.IsInstanceOfType(node)) >= rule.maxNum);
        }

        /// <summary>
        /// 按稳定 ID 查找端口，未找到时返回 <c>null</c>。
        /// <para>Finds a port by stable ID, or returns <c>null</c> if it is missing.</para>
        /// </summary>
        public Port FindPort(string id)
        {
            TryBuildAllRuntimeCache();
            return id != null && ports.TryGetValue(id, out var port) ? port : null;
        }

        /// <summary>
        /// 按稳定 ID 查找输入端口。
        /// <para>Finds an input port by stable ID.</para>
        /// </summary>
        public InputPort GetInputPort(string id) => FindPort(id) as InputPort;

        /// <summary>
        /// 按稳定 ID 查找输出端口。
        /// <para>Finds an output port by stable ID.</para>
        /// </summary>
        public OutputPort GetOutputPort(string id) => FindPort(id) as OutputPort;

        /// <summary>
        /// 必要时发现节点端口、建立索引，并从边记录恢复连接。
        /// <para>Discovers ports, builds the index, and restores connections from edge records when needed.</para>
        /// </summary>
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
                foreach (var port in node.AllPorts)
                {
                    if (!index.TryAdd(port.Guid, port)) ReportIssue("Duplicate port ID on {0}: {1}.", node.name, port.PortName);
                }
            }

            if (edgeVersion == 0) MigrateLegacyEdges(index.Values);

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

        private void MigrateLegacyEdges(IEnumerable<Port> indexedPorts)
        {
            var connections = new HashSet<(string, string)>(
                edges.Where(edge => edge != null).Select(edge => (edge.output, edge.input)));
            foreach (var output in indexedPorts.OfType<OutputPort>())
            {
                if (output.m_connectionsGUID == null) continue;
                foreach (var inputId in output.m_connectionsGUID)
                    if (connections.Add((output.Guid, inputId))) edges.Add(new GraphEdge(output.Guid, inputId));
            }
            edgeVersion = 1;
        }

        private void ReportIssue(string template, params object[] arguments)
        {
            var diagnostic = new GraphDiagnostic(template, arguments);
            diagnostics.Add(diagnostic);
            issues.Add(diagnostic.GetText());
        }

        /// <summary>
        /// 使端口索引失效。直接修改节点中的端口或集合后，调用此方法并重建索引。
        /// <para>Invalidates the port index. Call this and rebuild after directly changing a node's ports or collections.</para>
        /// </summary>
        public void TryClearAllRuntimeCache() => ports = null;

        private void RebuildRuntimeCache()
        {
            TryClearAllRuntimeCache();
            TryBuildAllRuntimeCache();
        }

        internal void RefreshEditedPorts(IEnumerable<string> previousIds)
        {
            var removed = new HashSet<string>(previousIds, StringComparer.Ordinal);
            RebuildRuntimeCache();
            removed.ExceptWith(ports.Keys);
            if (edges.RemoveAll(edge => edge != null && (removed.Contains(edge.input) || removed.Contains(edge.output))) == 0)
                return;
            RebuildRuntimeCache();
        }

        /// <summary>
        /// 将节点加入图并使端口索引失效。
        /// <para>Adds a node to the graph and invalidates its port index.</para>
        /// </summary>
        public void AddNode(Node node)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));
            if (!Allows(node.GetType()) || (node.graph != null && node.graph != this))
                throw GraphDiagnostic.InvalidArgument("This graph cannot own the supplied node.", nameof(node));
            if (nodes.Contains(node)) return;
            if (ReachedNodeLimit(node.GetType()))
                throw GraphDiagnostic.InvalidOperation("This graph has reached the limit for node type {0}.", node.GetType().Name);
            if (string.IsNullOrEmpty(node.guid)) node.guid = Guid.NewGuid().ToString("N");
            if (nodes.Any(other => other != null && other.guid == node.guid))
                throw GraphDiagnostic.InvalidArgument("A node with this ID is already in the graph.", nameof(node));
            node.m_graph = this;
            nodes.Add(node);
            TryClearAllRuntimeCache();
        }

        /// <summary>
        /// 从图中移除节点及其连接。调用方负责处理节点对象的生命周期。
        /// <para>Removes a node and its connections. The caller remains responsible for the node object's lifetime.</para>
        /// </summary>
        public bool DeleteNode(Node node)
        {
            TryBuildAllRuntimeCache();
            if (!nodes.Remove(node)) return false;
            if (node != null)
            {
                var ids = new HashSet<string>(node.AllPorts.Select(port => port.Guid));
                edges.RemoveAll(edge => edge != null && (ids.Contains(edge.output) || ids.Contains(edge.input)));
                node.m_graph = null;
            }

            TryClearAllRuntimeCache();
            return true;
        }

        /// <summary>
        /// 检查端口方向、数据类型、归属、容量和自定义连接规则。
        /// <para>Checks port direction, value types, ownership, capacity, and custom connection rules.</para>
        /// </summary>
        public bool CanConnect(OutputPort output, InputPort input, bool replaceInput = false)
        {
            TryBuildAllRuntimeCache();
            if (!AreCompatible(output, input) || FindPort(output.Guid) != output || FindPort(input.Guid) != input)
                return false;
            if (edges.Exists(edge => edge != null && edge.output == output.Guid && edge.input == input.Guid)) return false;
            return !AtCapacity(output.Capacity, output.Connections.Count)
                && (!AtCapacity(input.Capacity, input.Connections.Count) || (replaceInput && input.Capacity == 1));
        }

        /// <summary>
        /// 按端口 ID 连接。可选择替换单连接输入端口的旧连接。
        /// <para>Connects by port ID and can replace the existing connection of a single-capacity input.</para>
        /// </summary>
        public bool ConnectPort(string output, string input, bool replaceInput = false)
            => ConnectPort(GetOutputPort(output), GetInputPort(input), replaceInput);

        /// <summary>
        /// 连接输出端口和输入端口。规则校验失败时返回 <c>false</c>。
        /// <para>Connects an output to an input, or returns <c>false</c> if validation fails.</para>
        /// </summary>
        public bool ConnectPort(OutputPort output, InputPort input, bool replaceInput = false)
        {
            if (!CanConnect(output, input, replaceInput)) return false;
            if (replaceInput && input.Capacity == 1) edges.RemoveAll(edge => edge != null && edge.input == input.Guid);
            edges.Add(new GraphEdge(output.Guid, input.Guid));
            RebuildRuntimeCache();
            return true;
        }

        /// <summary>
        /// 按端口 ID 移除连接。只有找到并移除连接时才返回 <c>true</c>。
        /// <para>Removes a connection by port ID and returns <c>true</c> only if a connection was removed.</para>
        /// </summary>
        public bool DisConnectPort(string output, string input)
        {
            TryBuildAllRuntimeCache();
            if (edges.RemoveAll(edge => edge != null && edge.output == output && edge.input == input) == 0) return false;
            RebuildRuntimeCache();
            return true;
        }

        /// <summary>
        /// 移除两个指定端口之间的连接。
        /// <para>Removes the connection between the specified ports.</para>
        /// </summary>
        public bool DisConnectPort(OutputPort output, InputPort input) => DisConnectPort(output.Guid, input.Guid);

        /// <summary>
        /// 向节点的端口列表追加端口并更新索引。
        /// <para>Appends a port to the node's port list and updates the index.</para>
        /// </summary>
        public Port AddListPort(Node node, PortList list, string label)
        {
            RequireList(node, list);
            var port = list.Append(label);
            RebuildRuntimeCache();
            return port;
        }

        /// <summary>
        /// 修改端口的显示名称，保留其 ID 和连线。
        /// <para>Changes the port's display name while retaining its ID and connections.</para>
        /// </summary>
        public void RenameListPort(Node node, PortList list, int index, string label)
        {
            RequireList(node, list);
            var port = list.Get(index);
            if (!string.IsNullOrWhiteSpace(label)) port.portName = label.Trim();
        }

        /// <summary>
        /// 调整端口在列表中的顺序，保留其 ID 和连线。
        /// <para>Reorders a list port while retaining its ID and connections.</para>
        /// </summary>
        public void MoveListPort(Node node, PortList list, int from, int to)
        {
            RequireList(node, list);
            if ((uint)from >= (uint)list.Count || (uint)to >= (uint)list.Count) throw new ArgumentOutOfRangeException();
            list.Move(from, to);
            RebuildRuntimeCache();
        }

        /// <summary>
        /// 移除列表中的端口及其连接。
        /// <para>Removes a port from the list along with its connections.</para>
        /// </summary>
        public void RemoveListPort(Node node, PortList list, int index)
        {
            RequireList(node, list);
            var id = list.Get(index).Guid;
            list.RemoveAt(index);
            edges.RemoveAll(edge => edge != null && (edge.input == id || edge.output == id));
            RebuildRuntimeCache();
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
            if (output == null || input == null || output.Node == null || input.Node == null || output.Node == input.Node)
                return false;

            var inputType = input.ValueType;
            var outputType = output.ValueType;
            var typesMatch = inputType == typeof(void) || outputType == typeof(void)
                ? inputType == outputType
                : inputType.IsAssignableFrom(outputType);
            return typesMatch && output.Accepts(input) && input.Accepts(output);
        }
    }
}
