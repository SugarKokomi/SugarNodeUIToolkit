using System;
using System.Collections.Generic;
using UnityEngine;

namespace SugarNode
{
    public abstract class Node : ScriptableObject
    {
        [SerializeField, HideInInspector] internal Graph m_graph;
        [HideInInspector] public string guid;
        [HideInInspector] public Vector2 gridPos;

        [NonSerialized] private List<InputPort> inputs;
        [NonSerialized] private List<OutputPort> outputs;
        [NonSerialized] private List<PortList> lists;
        [NonSerialized] private HashSet<string> slots;

        public Graph graph => m_graph;
        public IReadOnlyList<InputPort> Inputs => inputs ?? (IReadOnlyList<InputPort>)Array.Empty<InputPort>();
        public IReadOnlyList<OutputPort> Outputs => outputs ?? (IReadOnlyList<OutputPort>)Array.Empty<OutputPort>();
        public IReadOnlyList<PortList> PortLists => lists ?? (IReadOnlyList<PortList>)Array.Empty<PortList>();
        public InputPort DefaultInput => Inputs.Count == 0 ? null : Inputs[0];
        public OutputPort DefaultOutput => Outputs.Count == 0 ? null : Outputs[0];

        internal void RebuildPorts()
        {
            foreach (var port in Inputs) port.ClearConnections();
            foreach (var port in Outputs) port.ClearConnections();
            inputs ??= new List<InputPort>();
            outputs ??= new List<OutputPort>();
            lists ??= new List<PortList>();
            slots ??= new HashSet<string>(StringComparer.Ordinal);
            inputs.Clear();
            outputs.Clear();
            lists.Clear();
            slots.Clear();
            Init();
        }

        protected void InitPort(Port port)
        {
            if (port != null)
                InitPort(port is InputPort ? $"input-{inputs.Count}" : $"output-{outputs.Count}", port);
        }

        protected void InitPort(string key, Port port)
        {
            if (port == null) throw new ArgumentNullException(nameof(port));
            if (string.IsNullOrWhiteSpace(key) || !slots.Add(key))
                throw new InvalidOperationException($"Node {name} has a missing or duplicate port slot: {key}.");

            port.EnsureId();
            port.owner = this;
            port.slot = key;
            if (port is InputPort input)
                inputs.Add(input);
            else if (port is OutputPort output)
                outputs.Add(output);
            else
                throw new ArgumentException("A port must be an input or output.", nameof(port));
        }

        protected void InitPortList<T>(string key, string label, ListPort<T> ports) where T : Port, new()
        {
            if (ports == null) throw new ArgumentNullException(nameof(ports));
            if (string.IsNullOrWhiteSpace(key) || lists.Exists(list => list.Key == key))
                throw new InvalidOperationException($"Node {name} has a missing or duplicate port list: {key}.");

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
        /// 初始化节点，子类必须实现该方法来注册端口
        /// </summary>
        protected abstract void Init();
        /// <summary>
        /// 定义节点如何计算输出值
        /// </summary>
        /// <param name="port"></param>
        /// <returns></returns>
        public virtual object GetValue(OutputPort port) => null;
        /// <summary>
        /// 节点的备注/提示说明
        /// </summary>
        protected virtual string ShowTips() => string.Empty;
        /// <summary>
        /// 供编辑器绘制时调用，显示提示
        /// </summary>
        public string GetTips() => ShowTips();

        /// <summary>
        /// 定义节点如何序列化
        /// </summary>
        public virtual NodeData CaptureData() => null;
        /// <summary>
        /// 定义节点如何反序列化
        /// </summary>
        public virtual void RestoreData(NodeData data) { }
    }
}