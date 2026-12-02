using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SugarNode.Editor
{
    internal static class GraphEditing
    {
        internal static Node CreateNode(Graph graph, Type type, Vector2 position)
        {
            if (!graph.Allows(type)) throw new ArgumentException("The graph does not allow this node type.", nameof(type));
            var node = InstantiateNode(type, position);
            AddNodes(graph, new[] { node }, "Create node");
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
                foreach (var node in nodes)
                {
                    if (EditorUtility.IsPersistent(graph)) AssetDatabase.AddObjectToAsset(node, graph);
                    else node.hideFlags = HideFlags.HideAndDontSave;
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
            Edit(graph, "Delete graph selection", () =>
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
            Edit(graph, "Move nodes", () =>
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
            AssetDatabase.CreateAsset(graph, path);
            foreach (var node in graph.Nodes) AssetDatabase.AddObjectToAsset(node, graph);
            SaveAsset(graph);
            return graph;
        }

        internal static bool EnsureRequiredNodes(Graph graph)
        {
            var attributes = NodeAttributeHandler.Instance;
            var existing = graph.Nodes.Where(node => node != null).Select(node => node.GetType()).ToList();
            var additions = new List<Type>();
            foreach (var rule in attributes.GetRequiredNodes(graph.GetType()).Where(rule => rule.minNum > 0))
            {
                if (rule.nodeType == null || rule.minNum > int.MaxValue)
                    throw new InvalidOperationException("RequiredNode must specify a valid node type and count.");

                var count = existing.Count(rule.nodeType.IsAssignableFrom);
                if (count >= (int)rule.minNum) continue;
                var concrete = graph.Allows(rule.nodeType) ? rule.nodeType : attributes.GetAllowedNodeTypes(graph)
                    .Where(rule.nodeType.IsAssignableFrom).OrderBy(type => type.FullName, StringComparer.Ordinal).FirstOrDefault();
                if (concrete == null)
                    throw new InvalidOperationException($"No allowed node type satisfies RequiredNode({rule.nodeType.Name}).");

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
