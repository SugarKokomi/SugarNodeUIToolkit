using System;
using System.Collections.Generic;

namespace SugarNode
{
    /// <summary>
    /// 表示运行时调试画布可显示的节点状态。
    /// <para>Defines the node states available to the runtime debug view.</para>
    /// </summary>
    public enum NodeDebugState
    {
        Idle,
        Running,
        Success,
        Failure
    }

    /// <summary>
    /// 跟踪一个图实例的运行状态。请在 Unity 主线程更新会话。
    /// <para>Tracks runtime state for one graph instance. Update the session on Unity's main thread.</para>
    /// </summary>
    public sealed class GraphDebugSession
    {
        private readonly Dictionary<Node, NodeDebugState> states = new Dictionary<Node, NodeDebugState>();

        /// <summary>
        /// 获取此会话绑定的图实例。
        /// <para>Gets the graph instance bound to the session.</para>
        /// </summary>
        public Graph Graph { get; }

        /// <summary>
        /// 节点状态改变时触发。清除已跟踪的状态时会报告空闲。
        /// <para>Raised when a node changes state. Clearing a tracked state reports it as idle.</para>
        /// </summary>
        public event Action<Node, NodeDebugState> StateChanged;

        /// <summary>
        /// 为指定图实例建立独立的调试会话。
        /// <para>Creates an independent debug session for the specified graph instance.</para>
        /// </summary>
        public GraphDebugSession(Graph graph)
        {
            Graph = graph != null ? graph : throw new ArgumentNullException(nameof(graph));
        }

        /// <summary>
        /// 获取节点状态。未跟踪的节点视为空闲。
        /// <para>Gets the node's state. Untracked nodes are treated as idle.</para>
        /// </summary>
        public NodeDebugState GetState(Node node) =>
            node != null && states.TryGetValue(node, out var state) ? state : NodeDebugState.Idle;

        /// <summary>
        /// 更新属于此图的节点状态。仅实际改变时通知观察者。
        /// <para>Updates a node that belongs to this graph and notifies observers only when the state changes.</para>
        /// </summary>
        public void SetState(Node node, NodeDebugState state)
        {
            if (node == null || node.graph != Graph || GetState(node) == state) return;
            if (state == NodeDebugState.Idle) states.Remove(node);
            else states[node] = state;
            StateChanged?.Invoke(node, state);
        }

        /// <summary>
        /// 将已跟踪的节点重置为空闲，并通知观察者。
        /// <para>Resets tracked nodes to idle and notifies observers.</para>
        /// </summary>
        public void Clear()
        {
            var previous = new List<Node>(states.Keys);
            states.Clear();
            foreach (var node in previous)
                if (node != null) StateChanged?.Invoke(node, NodeDebugState.Idle);
        }
    }
}
