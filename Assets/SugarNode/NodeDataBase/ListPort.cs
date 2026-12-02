using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace SugarNode
{
    /// <summary>
    /// 动态端口列表的非泛型接口。可通过此类型访问不同种类的端口列表。
    /// <para>Non-generic base for dynamic port lists, allowing lists of different port types to be accessed consistently.</para>
    /// </summary>
    public abstract class PortList
    {
        public string Key { get; internal set; }
        public string Label { get; internal set; }
        public string FieldPath { get; internal set; }
        public abstract int Count { get; }

        /// <summary>
        /// 按列表位置获取端口。
        /// <para>Gets a port by its position in the list.</para>
        /// </summary>
        public abstract Port Get(int index);
        internal abstract Port Append(string label);
        internal abstract void RemoveAt(int index);
        internal abstract void Move(int source, int destination);
        internal abstract void Clear();
    }

    /// <summary>
    /// Unity 可序列化的类型化端口列表。每个条目拥有独立的稳定端口 ID。
    /// <para>Unity-serializable typed list in which each entry has a stable port ID.</para>
    /// </summary>
    [Serializable]
    public sealed class ListPort<T> : PortList, IReadOnlyList<T> where T : Port, new()
    {
        [SerializeField, FormerlySerializedAs("_serializedList")]
        private List<T> items = new List<T>();

        public override int Count => items.Count;
        public T this[int index] => items[index];

        /// <summary>
        /// 按列表位置获取端口。
        /// <para>Gets a port by its position in the list.</para>
        /// </summary>
        public override Port Get(int index) => items[index];

        /// <summary>
        /// 追加已有的端口对象。运行时直接追加后，已建立的图索引需要重建。
        /// <para>Appends an existing port. If the graph has already been indexed, rebuild its index after adding directly.</para>
        /// </summary>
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

        /// <summary>
        /// 按保存的顺序遍历端口。
        /// <para>Enumerates ports in their stored order.</para>
        /// </summary>
        public IEnumerator<T> GetEnumerator() => items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
