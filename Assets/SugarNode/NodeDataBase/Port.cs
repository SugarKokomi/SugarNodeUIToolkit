using System;
using System.Collections.Generic;
using UnityEngine;

namespace SugarNode
{
    [Serializable]
    public abstract class Port
    {
        [SerializeField, HideInInspector] internal string m_guid;
        [SerializeField, HideInInspector] internal string portName;
        [SerializeField, HideInInspector] internal int m_maxConnectionCount;
        [NonSerialized] internal Node owner;
        [NonSerialized] internal string slot;
        [field: NonSerialized] public string FieldPath { get; internal set; }

        protected Port(string name, int capacity, Func<List<Port>, List<Port>> condition)
        {
            portName = name;
            m_maxConnectionCount = capacity;
            WhoCanConnectMe = condition;
        }

        public string Guid => m_guid;
        public string guid => Guid;
        public string PortName => portName;
        public Node Node => owner;
        public Type ValueType => GetValueType();
        public int maxConnectionCount => Capacity;
        public int Capacity => m_maxConnectionCount == 0 ? 1 : m_maxConnectionCount;
        public string Slot => slot;
        public Func<List<Port>, List<Port>> WhoCanConnectMe;
        public Func<object> getValue => GetValue;

        protected virtual Type GetValueType() => typeof(void);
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

    [Serializable]
    public class InputPort : Port
    {
        [NonSerialized] private List<OutputPort> sources;
        private List<OutputPort> Sources => sources ??= new List<OutputPort>();

        public InputPort() : this("Input") { }
        public InputPort(string portName, Func<List<Port>, List<Port>> connectionCondition = null,
            int capacity = 1) : base(portName, capacity, connectionCondition) { }

        public IReadOnlyList<OutputPort> Connections => Sources;
        public OutputPort Connection => Sources.Count == 0 ? null : Sources[0];
        public override object GetValue() => Connection?.GetValue();
        internal void Attach(OutputPort output) => Sources.Add(output);
        internal override void ClearConnections() => Sources.Clear();
    }

    [Serializable]
    public class OutputPort : Port
    {
        // Read once when upgrading a graph saved before edges lived on Graph.
        [SerializeField, HideInInspector] internal List<string> m_connectionsGUID;
        [NonSerialized] private List<InputPort> targets;
        private List<InputPort> Targets => targets ??= new List<InputPort>();

        public OutputPort() : this("Output") { }
        public OutputPort(string portName, Func<List<Port>, List<Port>> connectionCondition = null,
            int capacity = -1) : base(portName, capacity, connectionCondition) { }

        public IReadOnlyList<InputPort> Connections => Targets;
        public InputPort Connection => Targets.Count == 0 ? null : Targets[0];
        public IEnumerable<string> connectionsGUID
        {
            get { foreach (var target in Targets) yield return target.Guid; }
        }

        public override object GetValue() => owner?.graph != null ? owner.graph.Evaluate(this) : owner?.GetValue(this);
        internal void Attach(InputPort input) => Targets.Add(input);
        internal override void ClearConnections() => Targets.Clear();
    }

    [Serializable]
    public class InputPort<T> : InputPort
    {
        public T defaultValue;

        public InputPort() : this("Input") { }
        public InputPort(string portName, T value = default, Func<List<Port>, List<Port>> connectionCondition = null,
            int capacity = 1) : base(portName, connectionCondition, capacity)
        {
            defaultValue = value;
        }

        protected override Type GetValueType() => typeof(T);
        public override object GetValue() => Connection == null ? defaultValue : Connection.GetValue();
        public T Value => GetValue() is T value ? value : default;
        internal override string SaveDefault() => PortDefault<T>.Write(defaultValue);
        internal override void LoadDefault(string json) => defaultValue = PortDefault<T>.Read(json);
    }

    [Serializable]
    public class OutputPort<T> : OutputPort
    {
        public T defaultValue;

        public OutputPort() : this("Output") { }
        public OutputPort(string portName, T value = default, Func<List<Port>, List<Port>> connectionCondition = null,
            int capacity = -1) : base(portName, connectionCondition, capacity)
        {
            defaultValue = value;
        }

        protected override Type GetValueType() => typeof(T);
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
