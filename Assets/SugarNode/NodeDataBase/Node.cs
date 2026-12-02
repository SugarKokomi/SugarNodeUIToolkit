using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SugarNode
{
    /// <summary>
    /// 图中业务节点的基类。声明 Unity 可序列化的端口字段即可自动发现端口。
    /// <para>Base class for graph nodes. Declare Unity-serializable port fields for automatic discovery.</para>
    /// </summary>
    public abstract class Node : ScriptableObject
    {
        [SerializeField, HideInInspector] internal Graph m_graph;
        [HideInInspector] public string guid;
        [HideInInspector] public Vector2 gridPos;

        [NonSerialized] private List<InputPort> inputs;
        [NonSerialized] private List<OutputPort> outputs;
        [NonSerialized] private List<PortList> lists;
        [NonSerialized] private HashSet<string> slots;

        /// <summary>
        /// 获取节点所属的图。尚未加入图时为空。
        /// <para>Gets the owning graph, or <c>null</c> before the node is added.</para>
        /// </summary>
        public Graph graph => m_graph;

        /// <summary>
        /// 获取上次建立索引时发现的输入端口。
        /// <para>Gets the input ports discovered during the latest index rebuild.</para>
        /// </summary>
        public IReadOnlyList<InputPort> Inputs => inputs ?? (IReadOnlyList<InputPort>)Array.Empty<InputPort>();

        /// <summary>
        /// 获取上次建立索引时发现的输出端口。
        /// <para>Gets the output ports discovered during the latest index rebuild.</para>
        /// </summary>
        public IReadOnlyList<OutputPort> Outputs => outputs ?? (IReadOnlyList<OutputPort>)Array.Empty<OutputPort>();

        /// <summary>
        /// 获取上次建立索引时发现的动态端口列表。
        /// <para>Gets the dynamic port lists discovered during the latest index rebuild.</para>
        /// </summary>
        public IReadOnlyList<PortList> PortLists => lists ?? (IReadOnlyList<PortList>)Array.Empty<PortList>();

        /// <summary>
        /// 获取第一个输入端口。该节点没有输入时返回 <c>null</c>。
        /// <para>Gets the first input port, or <c>null</c> if the node has none.</para>
        /// </summary>
        public InputPort DefaultInput => Inputs.Count == 0 ? null : Inputs[0];

        /// <summary>
        /// 获取第一个输出端口。该节点没有输出时返回 <c>null</c>。
        /// <para>Gets the first output port, or <c>null</c> if the node has none.</para>
        /// </summary>
        public OutputPort DefaultOutput => Outputs.Count == 0 ? null : Outputs[0];
        internal IEnumerable<Port> AllPorts => Inputs.Concat<Port>(Outputs);

        internal void RebuildPorts()
        {
            foreach (var port in AllPorts) ResetBinding(port);
            foreach (var list in PortLists) list.FieldPath = null;
            inputs ??= new List<InputPort>();
            outputs ??= new List<OutputPort>();
            lists ??= new List<PortList>();
            slots ??= new HashSet<string>(StringComparer.Ordinal);
            inputs.Clear();
            outputs.Clear();
            lists.Clear();
            slots.Clear();
            Init();
            NodeFields.Discover(this, RegisterFieldPort, RegisterFieldList);
        }

        private static void ResetBinding(Port port)
        {
            port.FieldPath = null;
            port.ClearConnections();
        }

        private void RegisterFieldPort(Port port, string path)
        {
            port.FieldPath = path;
            if ((port is InputPort input && inputs.Contains(input)) || (port is OutputPort output && outputs.Contains(output))) return;
            InitPort(path, port);
        }

        private void RegisterFieldList(PortList list, string path)
        {
            list.FieldPath = path;
            if (lists.Contains(list)) return;
            if (lists.Exists(candidate => candidate.Key == path))
                throw GraphDiagnostic.InvalidOperation("Node {0} has a duplicate port list: {1}.", name, path);
            list.Key = path;
            list.Label = path.Substring(path.LastIndexOf('.') + 1);
            lists.Add(list);
        }

        /// <summary>
        /// 在 <c>Init</c> 中注册由代码管理的端口，按注册顺序分配端口槽位。
        /// <para>Registers a code-managed port from <c>Init</c>, assigning its slot by registration order.</para>
        /// </summary>
        protected void InitPort(Port port)
        {
            if (port != null)
                InitPort(port is InputPort ? $"input-{inputs.Count}" : $"output-{outputs.Count}", port);
        }

        /// <summary>
        /// 在 <c>Init</c> 中用稳定键注册由代码管理的端口，以便读回已保存的端口数据。
        /// <para>Registers a code-managed port from <c>Init</c> with a stable key so saved port data can be restored.</para>
        /// </summary>
        protected void InitPort(string key, Port port)
        {
            if (port == null) throw new ArgumentNullException(nameof(port));
            if (string.IsNullOrWhiteSpace(key) || !slots.Add(key))
                throw GraphDiagnostic.InvalidOperation("Node {0} has a missing or duplicate port slot: {1}.", name, key);

            port.EnsureId();
            port.owner = this;
            port.slot = key;
            if (port is InputPort input)
                inputs.Add(input);
            else if (port is OutputPort output)
                outputs.Add(output);
            else
                throw GraphDiagnostic.InvalidArgument("A port must be an input or output.", nameof(port));
        }

        /// <summary>
        /// 在 <c>Init</c> 中注册由代码管理的动态端口列表。
        /// <para>Registers a code-managed dynamic port list from <c>Init</c>.</para>
        /// </summary>
        protected void InitPortList<T>(string key, string label, ListPort<T> ports) where T : Port, new()
        {
            if (ports == null) throw new ArgumentNullException(nameof(ports));
            if (string.IsNullOrWhiteSpace(key) || lists.Exists(list => list.Key == key))
                throw GraphDiagnostic.InvalidOperation("Node {0} has a missing or duplicate port list: {1}.", name, key);

            ports.Key = key;
            ports.Label = label;
            lists.Add(ports);
            foreach (var port in ports)
            {
                port.EnsureId();
                InitPort($"{key}/{port.Guid}", port);
            }
        }

        /// <summary>
        /// 覆写此方法可注册未声明为序列化字段的端口。每次重建端口索引时都可能调用。
        /// <para>Override to register ports outside Unity-serialized fields. This may run whenever the port index is rebuilt.</para>
        /// </summary>
        protected virtual void Init() { }

        /// <summary>
        /// 覆写此方法以计算指定输出端口的值。可从输入端口读取上游数据。
        /// <para>Override to compute the value of the requested output port. Input ports can read upstream values.</para>
        /// </summary>
        public virtual object GetValue(OutputPort port) => null;

        /// <summary>
        /// 覆写此方法以提供节点在编辑器中显示的摘要。
        /// <para>Override to provide the summary displayed on the node in the editor.</para>
        /// </summary>
        protected virtual string ShowTips() => string.Empty;

        /// <summary>
        /// 获取节点在编辑器中显示的摘要。
        /// <para>Gets the summary displayed on the node in the editor.</para>
        /// </summary>
        public string GetTips() => ShowTips();

        /// <summary>
        /// 覆写此方法以保存额外的业务数据。数据类型需在图类型注册表中绑定。
        /// <para>Override to save additional node data. Bind the payload type in the graph type registry.</para>
        /// </summary>
        public virtual NodeData CaptureData() => null;

        /// <summary>
        /// 覆写此方法以恢复保存的业务数据。调用时节点字段已读取，连线仍待恢复。
        /// <para>Override to restore saved node data after its fields have loaded and before edges are restored.</para>
        /// </summary>
        public virtual void RestoreData(NodeData data) { }
    }
}
