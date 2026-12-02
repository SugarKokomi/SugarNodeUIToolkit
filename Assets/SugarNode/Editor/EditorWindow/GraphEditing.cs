using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using static SugarNode.Editor.EditorText;

namespace SugarNode.Editor
{
    internal enum CollectionChange { Add, Duplicate, Remove, Move }

    internal static class GraphEditing
    {
        internal const HideFlags WorkingObjectFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;

        internal static void EditCollection(Graph graph, Node node, string path, CollectionChange change, int index = -1, int target = -1)
        {
            graph.TryBuildAllRuntimeCache();
            var previousIds = node.AllPorts.Select(port => port.Guid).ToArray();
            var label = change switch
            {
                CollectionChange.Add => Tr("Add list item"),
                CollectionChange.Duplicate => Tr("Duplicate list item"),
                CollectionChange.Remove => Tr("Remove list item"),
                CollectionChange.Move => Tr("Reorder list item"),
                _ => throw new ArgumentOutOfRangeException(nameof(change))
            };
            Edit(graph, label, () =>
            {
                var items = (IList)NodeFields.GetValue(node, path);
                var initialize = items == null;
                if (initialize) items = (IList)NodeFields.NewValue(NodeFields.GetDeclaredType(node, path));
                var elementType = items is Array array ? array.GetType().GetElementType() : items.GetType().GetGenericArguments()[0];
                var edited = items.IsFixedSize ? new ArrayList(items) : items;
                switch (change)
                {
                    case CollectionChange.Add:
                        edited.Add(NodeFields.NewValue(elementType));
                        break;
                    case CollectionChange.Duplicate:
                        var copy = Object.Instantiate(node);
                        try
                        {
                            var value = ((IList)NodeFields.GetValue(copy, path))[index];
                            NodeFields.ResetPortIds(value);
                            edited.Insert(index + 1, value);
                        }
                        finally { Object.DestroyImmediate(copy); }
                        break;
                    case CollectionChange.Remove:
                        edited.RemoveAt(index);
                        break;
                    case CollectionChange.Move:
                        var moved = edited[index];
                        edited.RemoveAt(index);
                        edited.Insert(target, moved);
                        break;
                }

                if (edited is ArrayList resized) NodeFields.SetValue(node, path, resized.ToArray(elementType));
                else if (initialize) NodeFields.SetValue(node, path, items);
                graph.RefreshEditedPorts(previousIds);
            }, node);
        }

        internal static Node CreateNode(Graph graph, Type type, Vector2 position)
        {
            if (!graph.Allows(type)) throw GraphDiagnostic.InvalidArgument("The graph does not allow this node type.", nameof(type));
            if (!graph.CanAdd(type)) throw GraphDiagnostic.InvalidOperation("This graph has reached the limit for node type {0}.", type.Name);
            var node = InstantiateNode(type, position);
            AddNodes(graph, new[] { node }, Tr("Create node"));
            return node;
        }

        internal static void AddNodes(Graph graph, IReadOnlyList<Node> nodes, string label, Action connect = null)
        {
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(label);
            try
            {
                // Redo must recreate objects before restoring the graph's references to them.
                var persistent = EditorUtility.IsPersistent(graph);
                foreach (var node in nodes)
                {
                    if (persistent) AssetDatabase.AddObjectToAsset(node, graph);
                    else node.hideFlags = WorkingObjectFlags;
                    Undo.RegisterCreatedObjectUndo(node, label);
                }
                Undo.RegisterCompleteObjectUndo(graph, label);
                foreach (var node in nodes)
                {
                    graph.AddNode(node);
                    EditorUtility.SetDirty(node);
                }
                connect?.Invoke();
                EditorUtility.SetDirty(graph);
                Undo.CollapseUndoOperations(group);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                graph.TryClearAllRuntimeCache();
                throw;
            }
        }

        internal static void Delete(Graph graph, IEnumerable<Node> nodes, IEnumerable<GraphEdge> edges)
        {
            var selected = nodes.ToArray();
            if (!CanDelete(graph, selected)) return;
            Edit(graph, Tr("Delete graph selection"), () =>
            {
                foreach (var edge in edges) graph.DisConnectPort(edge.output, edge.input);
                foreach (var node in selected)
                {
                    if (graph.DeleteNode(node)) Undo.DestroyObjectImmediate(node);
                }
            });
        }

        internal static void Edit(Graph graph, string label, Action apply, params Node[] nodes)
        {
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(label);
            Undo.RegisterCompleteObjectUndo(new Object[] { graph }.Concat(nodes).ToArray(), label);
            try { apply(); }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                graph.TryClearAllRuntimeCache();
                throw;
            }
            EditorUtility.SetDirty(graph);
            foreach (var node in nodes) EditorUtility.SetDirty(node);
            Undo.CollapseUndoOperations(group);
        }

        internal static void MoveNodes(Graph graph, IReadOnlyDictionary<Node, Vector2> positions)
        {
            Edit(graph, Tr("Move nodes"), () =>
            {
                foreach (var pair in positions) pair.Key.gridPos = pair.Value;
            }, positions.Keys.ToArray());
        }

        internal static void SaveAsset(Graph graph)
        {
            foreach (var node in graph.Nodes)
            {
                if (node != null) EditorUtility.SetDirty(node);
            }
            EditorUtility.SetDirty(graph);
            AssetDatabase.SaveAssetIfDirty(graph);
        }

        internal static Graph CreateAsset(Type graphType, string path)
        {
            var graph = (Graph)ScriptableObject.CreateInstance(graphType);
            try { EnsureRequiredNodes(graph); }
            catch
            {
                Object.DestroyImmediate(graph);
                throw;
            }
            SaveNewAsset(graph, path);
            return graph;
        }

        internal static void SaveNewAsset(Graph graph, string path)
        {
            AssetDatabase.CreateAsset(graph, path);
            foreach (var node in graph.Nodes) AssetDatabase.AddObjectToAsset(node, graph);
            SaveAsset(graph);
        }

        internal static bool EnsureRequiredNodes(Graph graph)
        {
            var attributes = NodeAttributeHandler.Instance;
            var existing = graph.Nodes.Where(node => node != null).Select(node => node.GetType()).ToList();
            var additions = new List<Type>();
            foreach (var rule in attributes.GetRequiredNodes(graph.GetType()).Where(rule => rule.minNum > 0))
            {
                if (rule.nodeType == null || rule.minNum > int.MaxValue || rule.minNum > rule.maxNum)
                    throw GraphDiagnostic.InvalidOperation("RequiredNode must specify a valid node type and count.");

                var count = existing.Count(rule.nodeType.IsAssignableFrom);
                if (count >= (int)rule.minNum) continue;
                var concrete = graph.Allows(rule.nodeType) ? rule.nodeType : attributes.GetAllowedNodeTypes(graph)
                    .Where(rule.nodeType.IsAssignableFrom).OrderBy(type => type.FullName, StringComparer.Ordinal).FirstOrDefault();
                if (concrete == null)
                    throw GraphDiagnostic.InvalidOperation("No allowed node type satisfies RequiredNode({0}).", rule.nodeType.Name);

                for (; count < (int)rule.minNum; count++)
                {
                    additions.Add(concrete);
                    existing.Add(concrete);
                }
            }

            if (additions.Count == 0) return false;
            var next = new Vector2(graph.Nodes.Where(node => node != null)
                .Select(node => node.gridPos.x + Mathf.Max(224, attributes.GetNodeWidth(node.GetType())) + 48)
                .DefaultIfEmpty(80).Max(), 90);
            foreach (var type in additions)
            {
                var node = InstantiateNode(type, next);
                graph.AddNode(node);
                if (EditorUtility.IsPersistent(graph)) AssetDatabase.AddObjectToAsset(node, graph);
                next.x += Mathf.Max(224, attributes.GetNodeWidth(type)) + 48;
            }
            EditorUtility.SetDirty(graph);
            return true;
        }

        internal static bool CanDelete(Graph graph, IReadOnlyCollection<Node> remove)
        {
            return NodeAttributeHandler.Instance.GetRequiredNodes(graph.GetType()).All(rule =>
                rule.nodeType == null || !remove.Any(rule.nodeType.IsInstanceOfType)
                || graph.Nodes.Count(node => node != null && rule.nodeType.IsInstanceOfType(node) && !remove.Contains(node)) >= rule.minNum);
        }

        private static Node InstantiateNode(Type type, Vector2 position)
        {
            var node = (Node)ScriptableObject.CreateInstance(type);
            node.name = NodeAttributeHandler.Instance.GetNodeDefaultName(type);
            node.gridPos = position;
            return node;
        }
    }
}
