using System;
using System.Collections.Generic;
using UnityEngine;

namespace SugarNode
{
    /// <summary>
    /// 端口基类。端口的稳定 ID 用于连线，值类型用于判断兼容性。
    /// <para>Base class for ports. Stable IDs identify connections, and value types determine compatibility.</para>
    /// </summary>
    [Serializable]
    public abstract class Port
    {
        [SerializeField, HideInInspector] internal string m_guid;
        [SerializeField, HideInInspector] internal string portName;
        [SerializeField, HideInInspector] internal int m_maxConnectionCount;
        [NonSerialized] internal Node owner;
        [NonSerialized] internal string slot;
        [field: NonSerialized] public string FieldPath { get; internal set; }

        /// <summary>
        /// 初始化端口名称、连接容量和可选的连接规则。
        /// <para>Initializes the port name, connection capacity, and optional connection rule.</para>
        /// </summary>
        protected Port(string name, int capacity, Func<List<Port>, List<Port>> condition)
        {
            portName = name;
            m_maxConnectionCount = capacity;
            WhoCanConnectMe = condition;
        }

        /// <summary>
        /// 获取保存和恢复连线时使用的稳定端口 ID。
        /// <para>Gets the stable port ID used to save and restore connections.</para>
        /// </summary>
        public string Guid => m_guid;
        public string guid => Guid;

        /// <summary>
        /// 获取端口的显示名称。
        /// <para>Gets the port's display name.</para>
        /// </summary>
        public string PortName => portName;

        /// <summary>
        /// 获取端口所属节点。端口被发现或注册前尚未绑定。
        /// <para>Gets the owning node. The port is bound during discovery or registration.</para>
        /// </summary>
        public Node Node => owner;

        /// <summary>
        /// 获取端口的值类型。流程端口使用 <c>void</c>。
        /// <para>Gets the port's value type. Flow ports use <c>void</c>.</para>
        /// </summary>
        public Type ValueType => GetValueType();
        public int maxConnectionCount => Capacity;

        /// <summary>
        /// 获取最大连接数。负值表示不限，旧数据中的零按单连接处理。
        /// <para>Gets the maximum connection count. A negative value is unlimited, and a legacy zero means one connection.</para>
        /// </summary>
        public int Capacity => m_maxConnectionCount == 0 ? 1 : m_maxConnectionCount;

        /// <summary>
        /// 获取节点内用于匹配端口的槽位。建立索引后可读取。
        /// <para>Gets the node-local slot used to match the port after indexing.</para>
        /// </summary>
        public string Slot => slot;

        /// <summary>
        /// 设置可选的连接筛选规则。保留候选端口即表示允许连接。
        /// <para>Sets an optional connection filter. Retaining a candidate in the result allows it to connect.</para>
        /// </summary>
        public Func<List<Port>, List<Port>> WhoCanConnectMe;
        public Func<object> getValue => GetValue;

        /// <summary>
        /// 覆写此方法以定义端口的数据类型。
        /// <para>Override to define the port's value type.</para>
        /// </summary>
        protected virtual Type GetValueType() => typeof(void);

        /// <summary>
        /// 获取经过端口传递的值。派生端口可覆写读取方式。
        /// <para>Gets the value carried by the port. Derived ports can override how it is read.</para>
        /// </summary>
        public virtual object GetValue() => null;
        internal abstract void ClearConnections();
        internal virtual string SaveDefault() => null;
        internal virtual void LoadDefault(string json) { }

        internal void EnsureId()
        {
            if (string.IsNullOrWhiteSpace(m_guid))
                m_guid = System.Guid.NewGuid().ToString("N");
        }

        internal bool Accepts(Port other)
        {
            return WhoCanConnectMe == null || (WhoCanConnectMe(new List<Port> { other })?.Contains(other) ?? false);
        }
    }

    /// <summary>
    /// 默认允许一条连接的输入端口。可从上游读取值。
    /// <para>Input port with one connection by default. Values are read from upstream.</para>
    /// </summary>
    [Serializable]
    public class InputPort : Port
    {
        [NonSerialized] private List<OutputPort> sources;
        private List<OutputPort> Sources => sources ??= new List<OutputPort>();

        /// <summary>
        /// 创建使用默认名称的单连接输入端口。
        /// <para>Creates a single-connection input with the default name.</para>
        /// </summary>
        public InputPort() : this("Input") { }

        /// <summary>
        /// 创建可指定名称、筛选规则及连接容量的输入端口。
        /// <para>Creates an input with a configurable name, filter, and connection capacity.</para>
        /// </summary>
        public InputPort(string portName, Func<List<Port>, List<Port>> connectionCondition = null,
            int capacity = 1) : base(portName, capacity, connectionCondition) { }

        /// <summary>
        /// 获取已连入此端口的所有输出端口。
        /// <para>Gets all output ports connected to this input.</para>
        /// </summary>
        public IReadOnlyList<OutputPort> Connections => Sources;

        /// <summary>
        /// 获取第一个上游输出端口。未连接时返回 <c>null</c>。
        /// <para>Gets the first upstream output, or <c>null</c> when disconnected.</para>
        /// </summary>
        public OutputPort Connection => Sources.Count == 0 ? null : Sources[0];

        /// <summary>
        /// 读取第一个上游输出的值。未连接时返回 <c>null</c>。
        /// <para>Reads the first upstream output, or returns <c>null</c> when disconnected.</para>
        /// </summary>
        public override object GetValue() => Connection?.GetValue();
        internal void Attach(OutputPort output) => Sources.Add(output);
        internal override void ClearConnections() => Sources.Clear();
    }

    /// <summary>
    /// 默认允许多条连接的输出端口。取值由所属节点计算。
    /// <para>Output port with multiple connections by default. Its owning node computes the value.</para>
    /// </summary>
    [Serializable]
    public class OutputPort : Port
    {
        // Read once when upgrading a graph saved before edges lived on Graph.
        [SerializeField, HideInInspector] internal List<string> m_connectionsGUID;
        [NonSerialized] private List<InputPort> targets;
        private List<InputPort> Targets => targets ??= new List<InputPort>();

        /// <summary>
        /// 创建使用默认名称的多连接输出端口。
        /// <para>Creates a multi-connection output with the default name.</para>
        /// </summary>
        public OutputPort() : this("Output") { }

        /// <summary>
        /// 创建可指定名称、筛选规则及连接容量的输出端口。
        /// <para>Creates an output with a configurable name, filter, and connection capacity.</para>
        /// </summary>
        public OutputPort(string portName, Func<List<Port>, List<Port>> connectionCondition = null,
            int capacity = -1) : base(portName, capacity, connectionCondition) { }

        /// <summary>
        /// 获取此输出连到的所有输入端口。
        /// <para>Gets all input ports connected to this output.</para>
        /// </summary>
        public IReadOnlyList<InputPort> Connections => Targets;

        /// <summary>
        /// 获取第一个下游输入端口。未连接时返回 <c>null</c>。
        /// <para>Gets the first downstream input, or <c>null</c> when disconnected.</para>
        /// </summary>
        public InputPort Connection => Targets.Count == 0 ? null : Targets[0];
        public IEnumerable<string> connectionsGUID
        {
            get { foreach (var target in Targets) yield return target.Guid; }
        }

        /// <summary>
        /// 从所属节点求取输出值。图会检测循环求值。
        /// <para>Evaluates the output through its owning node. The graph detects evaluation cycles.</para>
        /// </summary>
        public override object GetValue() => owner?.graph != null ? owner.graph.Evaluate(this) : owner?.GetValue(this);
        internal void Attach(InputPort input) => Targets.Add(input);
        internal override void ClearConnections() => Targets.Clear();
    }

    /// <summary>
    /// 类型化输入端口。未连接时使用配置的默认值。
    /// <para>Typed input port that uses its configured default value when disconnected.</para>
    /// </summary>
    [Serializable]
    public class InputPort<T> : InputPort
    {
        public T defaultValue;

        /// <summary>
        /// 创建使用默认名称和类型默认值的输入端口。
        /// <para>Creates an input with the default name and value for its type.</para>
        /// </summary>
        public InputPort() : this("Input") { }

        /// <summary>
        /// 创建可配置默认值的类型化输入端口。
        /// <para>Creates a typed input with a configurable default value.</para>
        /// </summary>
        public InputPort(string portName, T value = default, Func<List<Port>, List<Port>> connectionCondition = null,
            int capacity = 1) : base(portName, connectionCondition, capacity)
        {
            defaultValue = value;
        }

        protected override Type GetValueType() => typeof(T);

        /// <summary>
        /// 读取上游值，或在未连接时返回该输入的默认值。
        /// <para>Reads the upstream value or returns the input's default value when disconnected.</para>
        /// </summary>
        public override object GetValue() => Connection == null ? defaultValue : Connection.GetValue();

        /// <summary>
        /// 将端口值作为声明类型读取。值不可用或类型不匹配时返回该类型的默认值。
        /// <para>Reads the port value as its declared type, or returns that type's default when the value cannot be used.</para>
        /// </summary>
        public T Value => GetValue() is T value ? value : default;
        internal override string SaveDefault() => PortDefault<T>.Write(defaultValue);
        internal override void LoadDefault(string json) => defaultValue = PortDefault<T>.Read(json);
    }

    /// <summary>
    /// 类型化输出端口。节点返回空值时使用配置的默认值。
    /// <para>Typed output port that uses its configured default when the node returns null.</para>
    /// </summary>
    [Serializable]
    public class OutputPort<T> : OutputPort
    {
        public T defaultValue;

        /// <summary>
        /// 创建使用默认名称和类型默认值的输出端口。
        /// <para>Creates an output with the default name and value for its type.</para>
        /// </summary>
        public OutputPort() : this("Output") { }

        /// <summary>
        /// 创建可配置默认值的类型化输出端口。
        /// <para>Creates a typed output with a configurable default value.</para>
        /// </summary>
        public OutputPort(string portName, T value = default, Func<List<Port>, List<Port>> connectionCondition = null,
            int capacity = -1) : base(portName, connectionCondition, capacity)
        {
            defaultValue = value;
        }

        protected override Type GetValueType() => typeof(T);

        /// <summary>
        /// 返回所属节点计算的值，空值时返回配置的默认值。
        /// <para>Returns the value computed by the owning node, or the configured default when it is null.</para>
        /// </summary>
        public override object GetValue() => base.GetValue() ?? defaultValue;
        internal override string SaveDefault() => PortDefault<T>.Write(defaultValue);
        internal override void LoadDefault(string json) => defaultValue = PortDefault<T>.Read(json);
    }

    [Serializable]
    internal sealed class PortDefault<T>
    {
        public T value;

        internal static string Write(T value)
        {
            if (typeof(UnityEngine.Object).IsAssignableFrom(typeof(T)))
            {
                if (value is UnityEngine.Object asset && asset != null)
                    throw GraphDiagnostic.InvalidOperation("Portable port defaults must use a resource key for Unity objects.");
                return null;
            }
            return JsonUtility.ToJson(new PortDefault<T> { value = value });
        }

        internal static T Read(string json) => string.IsNullOrEmpty(json) ? default : JsonUtility.FromJson<PortDefault<T>>(json).value;
    }
}
