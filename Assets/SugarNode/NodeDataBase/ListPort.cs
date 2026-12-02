using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace SugarNode
{
    public abstract class PortList
    {
        public string Key { get; internal set; }
        public string Label { get; internal set; }
        public string FieldPath { get; internal set; }
        public abstract int Count { get; }
        public abstract Port Get(int index);
        internal abstract Port Append(string label);
        internal abstract void RemoveAt(int index);
        internal abstract void Move(int source, int destination);
        internal abstract void Clear();
    }

    [Serializable]
    public sealed class ListPort<T> : PortList, IReadOnlyList<T> where T : Port, new()
    {
        [SerializeField, FormerlySerializedAs("_serializedList")]
        private List<T> items = new List<T>();

        public override int Count => items.Count;
        public T this[int index] => items[index];
        public override Port Get(int index) => items[index];

        public void Add(T port)
        {
            if (port == null) throw new ArgumentNullException(nameof(port));
            if (items.Contains(port)) throw GraphDiagnostic.InvalidArgument("This port is already in the list.", nameof(port));
            port.EnsureId();
            items.Add(port);
        }

        internal override Port Append(string label)
        {
            var port = new T { portName = label };
            Add(port);
            return port;
        }

        internal override void RemoveAt(int index) => items.RemoveAt(index);

        internal override void Move(int source, int destination)
        {
            var port = items[source];
            items.RemoveAt(source);
            items.Insert(destination, port);
        }

        internal override void Clear() => items.Clear();
        public IEnumerator<T> GetEnumerator() => items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
