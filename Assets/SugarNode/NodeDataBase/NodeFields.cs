using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace SugarNode
{
    /// <summary>Walks owned Unity-serializable fields. Ports and Unity asset references are terminal values.</summary>
    internal static class NodeFields
    {
        private static readonly Dictionary<(Type, bool), FieldInfo[]> cache = new Dictionary<(Type, bool), FieldInfo[]>();

        internal static FieldInfo[] SerializedFields(Type type, bool nodeRoot)
        {
            var key = (type, nodeRoot);
            lock (cache)
            {
                if (cache.TryGetValue(key, out var result)) return result;
                var hierarchy = new Stack<Type>();
                for (var current = type; current != null && current != typeof(object)
                    && (!nodeRoot || current != typeof(Node)); current = current.BaseType)
                    hierarchy.Push(current);
                return cache[key] = hierarchy.SelectMany(current => current
                    .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                    .Where(field => !field.IsInitOnly && !field.IsNotSerialized
                        && (field.IsPublic || field.IsDefined(typeof(SerializeField), false) || IsManagedReference(field))
                        && (IsManagedReference(field) || CanSerialize(field.FieldType))))
                    .ToArray();
            }
        }

        private static bool CanSerialize(Type type)
        {
            if (type == typeof(string) || type.IsEnum || (type.IsPrimitive && type != typeof(IntPtr) && type != typeof(UIntPtr))
                || typeof(UnityEngine.Object).IsAssignableFrom(type)) return true;
            if (type.IsArray || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)))
            {
                var element = type.IsArray ? type.GetElementType() : type.GetGenericArguments()[0];
                return (!type.IsArray || type.GetArrayRank() == 1) && !typeof(IList).IsAssignableFrom(element)
                    && CanSerialize(element);
            }
            return type.IsSerializable && !type.IsAbstract && !typeof(Delegate).IsAssignableFrom(type) && !typeof(IDictionary).IsAssignableFrom(type);
        }

        private static bool IsManagedReference(FieldInfo field) => field.IsDefined(typeof(SerializeReference), false);

        internal static void Discover(Node node, Action<Port, string> visitPort, Action<PortList, string> visitList)
        {
            new Walker(visitPort, visitList, true).Visit(node, string.Empty, true);
        }

        internal static void ResetPortIds(object value)
        {
            new Walker((port, _) => port.m_guid = Guid.NewGuid().ToString("N"), null, false)
                .Visit(value, string.Empty);
        }

        internal static object NewValue(Type type)
        {
            if (type == typeof(string)) return string.Empty;
            if (type.IsAbstract || type.IsInterface || typeof(UnityEngine.Object).IsAssignableFrom(type)) return null;
            if (type.IsArray) return Array.CreateInstance(type.GetElementType(), 0);
            return type.IsValueType ? Activator.CreateInstance(type)
                : type.GetConstructor(Type.EmptyTypes) != null ? Activator.CreateInstance(type) : null;
        }

        internal static object GetValue(Node node, string propertyPath) => Access(node, Parse(propertyPath), 0, false, null);
        internal static void SetValue(Node node, string propertyPath, object value) => Access(node, Parse(propertyPath), 0, true, value);
        internal static Type GetDeclaredType(Node node, string propertyPath) =>
            (Type)Access(node, Parse(propertyPath), 0, false, null, true, node.GetType());

        private static string[] Parse(string path) => path.Replace(".Array.data[", ".[").Split('.');

        private static object Access(object owner, string[] parts, int depth, bool write, object replacement,
            bool readType = false, Type declaredType = null)
        {
            if (depth == parts.Length) return readType ? declaredType : write ? replacement : owner;
            if (owner == null) throw GraphDiagnostic.InvalidOperation("The serialized field no longer exists: {0}.", string.Join(".", parts));
            var part = parts[depth];
            if (part[0] == '[')
            {
                var index = int.Parse(part.Substring(1, part.Length - 2));
                var collection = (IList)owner;
                var elementType = readType ? (declaredType.IsArray ? declaredType.GetElementType() : declaredType.GetGenericArguments()[0]) : null;
                var value = Access(collection[index], parts, depth + 1, write, replacement, readType, elementType);
                if (write) collection[index] = value;
                return write ? owner : value;
            }

            var field = SerializedFields(owner.GetType(), depth == 0).FirstOrDefault(candidate => candidate.Name == part)
                ?? throw GraphDiagnostic.InvalidOperation("Unknown serialized field: {0}.", part);
            var child = Access(field.GetValue(owner), parts, depth + 1, write, replacement, readType, field.FieldType);
            if (write) field.SetValue(owner, child);
            return write ? owner : child;
        }

        private sealed class Walker
        {
            private readonly Action<Port, string> visitPort;
            private readonly Action<PortList, string> visitList;
            private readonly bool createPorts;
            private readonly HashSet<object> visited = new HashSet<object>(ReferenceComparer.Instance);

            internal Walker(Action<Port, string> visitPort, Action<PortList, string> visitList, bool createPorts)
            {
                this.visitPort = visitPort;
                this.visitList = visitList;
                this.createPorts = createPorts;
            }

            internal void Visit(object value, string path, bool nodeRoot = false)
            {
                if (value == null || value is string || (!nodeRoot && value is UnityEngine.Object)) return;
                var type = value.GetType();
                if (type.IsPrimitive || type.IsEnum || (!type.IsValueType && !visited.Add(value))) return;
                if (value is Port port)
                {
                    visitPort(port, path);
                    return;
                }
                if (value is PortList ports)
                {
                    visitList?.Invoke(ports, path);
                    for (var i = 0; i < ports.Count; i++) Visit(ports.Get(i), Item(path + ".items", i));
                    return;
                }
                if (value is IList list)
                {
                    for (var i = 0; i < list.Count; i++)
                    {
                        var element = list[i];
                        Visit(element, Item(path, i));
                        if (createPorts && element != null && element.GetType().IsValueType) list[i] = element;
                    }
                    return;
                }

                foreach (var field in SerializedFields(type, nodeRoot))
                {
                    var child = field.GetValue(value);
                    if (child == null && createPorts && typeof(Port).IsAssignableFrom(field.FieldType) && !IsManagedReference(field))
                    {
                        child = NewValue(field.FieldType);
                        if (child != null) field.SetValue(value, child);
                    }
                    Visit(child, path.Length == 0 ? field.Name : path + "." + field.Name);
                    if (createPorts && child != null && field.FieldType.IsValueType) field.SetValue(value, child);
                }
            }

            private static string Item(string path, int index) => $"{path}.Array.data[{index}]";
        }

        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            internal static readonly ReferenceComparer Instance = new ReferenceComparer();
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object value) => RuntimeHelpers.GetHashCode(value);
        }
    }
}
