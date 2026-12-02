using System;
using System.Linq;
using SugarNode.Samples;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;

namespace SugarNode.Editor
{
    internal static class SugarNodeVerification
    {
        [MenuItem("Tools/SugarNode/Verify Demo Graphs")]
        public static void Verify()
        {
            DemoWorkspace.CreateMissingDemos();
            var registry = GraphTypeRegistry.Discover();
            var dialogue = AssetDatabase.LoadAssetAtPath<Graph>(DemoWorkspace.DialoguePath);
            var jsonAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(DemoWorkspace.JsonPath);
            var values = AssetDatabase.LoadAssetAtPath<Graph>(DemoWorkspace.ValuesPath);
            var stress = AssetDatabase.LoadAssetAtPath<Graph>(DemoWorkspace.StressPath);
            var listDemo = AssetDatabase.LoadAssetAtPath<Graph>(DemoWorkspace.ListPath);
            Require(dialogue.Nodes.Count == 5 && dialogue.Edges.Count == 4, "Dialogue topology");
            Require(stress.Nodes.Count == 60 && stress.Edges.Count == 74 && stress.Issues.Count == 0, "Stress graph topology");
            var canvas = new NodeGridElement();
            canvas.Load(dialogue);
            Require(canvas.nodes.ToList().Count == 5 && canvas.edges.ToList().Count == 4, "Flow ports render on canvas");
            VerifyNodeAttributes(dialogue, canvas, registry);
            canvas.Load(stress);
            Require(canvas.nodes.ToList().Count == 60 && canvas.edges.ToList().Count == 74, "Large graph renders on canvas");
            values.TryBuildAllRuntimeCache();
            var result = values.Nodes.OfType<NumberNode>().Single(node => node.name == "Result");
            Require(Equals(result.result.GetValue(), 70f), "Typed value evaluation");
            listDemo.TryBuildAllRuntimeCache();
            var listSum = listDemo.Nodes.OfType<SumListNode>().Single();
            Require(Equals(listSum.result.GetValue(), 15f), "Typed list inputs include their unconnected default");

            var json = GraphJson.Write(GraphDataConverter.Capture(dialogue, registry), registry);
            var document = GraphJson.Read(json, registry);
            Require(document.nodes[0].data is LineData line && line.speaker == "Keeper", "Nested JSON node fields");
            Require(GraphJson.Read(jsonAsset.text, registry).edges.Count == 4, "Checked-in JSON demo");
            var copy = GraphDataConverter.Create(document, registry);
            try
            {
                var choice = copy.Nodes.OfType<DialogueChoiceNode>().Single();
                var list = choice.PortLists.Single();
                var port = choice.choices[1];
                var id = port.Guid;
                Require(port.Connection.Node.name == "Harbor steps", "Round-trip connection endpoint");
                copy.MoveListPort(choice, list, 1, 0);
                Require(choice.choices[0].Guid == id && choice.choices[0].Connection.Node.name == "Harbor steps", "Reorder preserves connection");
                var added = copy.AddListPort(choice, list, "New branch");
                Require(choice.choices.Select(option => option.Guid).Distinct().Count() == 4
                    && added.Guid != id, "New port ID");

                GraphEditing.Edit(copy, "Verify remove port", () => copy.RemoveListPort(choice, list, 0), choice);
                Require(copy.Edges.Count == 3 && copy.GetOutputPort(id) == null, "Remove clears linked edge");
                Undo.PerformUndo();
                copy.TryClearAllRuntimeCache();
                copy.TryBuildAllRuntimeCache();
                Require(copy.Edges.Count == 4 && copy.GetOutputPort(id)?.Connection != null, "Undo restores port and edge");
                Undo.PerformRedo();
                copy.TryClearAllRuntimeCache();
                copy.TryBuildAllRuntimeCache();
                Require(copy.Edges.Count == 3 && copy.GetOutputPort(id) == null, "Redo removes port and edge");

                var node = GraphEditing.CreateNode(copy, typeof(DialogueLineNode), new Vector2(75, 80));
                Require(copy.Nodes.Contains(node) && node.name == "Dialogue line", "Create graph node with NodeDefaultName");
                Undo.PerformUndo();
                copy.TryClearAllRuntimeCache();
                Require(copy.Nodes.Count == 5, "Undo node creation");
                Undo.PerformRedo();
                copy.TryClearAllRuntimeCache();
                Require(copy.Nodes.Count == 6 && copy.Nodes.Last() != null && copy.Issues.Count == 0, "Redo node creation restores the reference");

                var originalIds = copy.Nodes.Select(existing => existing.guid).ToArray();
                var originalCount = copy.Edges.Count;
                canvas.Load(copy);
                var selection = canvas.nodes.ToList();
                var clipboard = canvas.serializeGraphElements(selection);
                Require(canvas.canPasteSerializedData(clipboard), "Graph selection can be copied");
                var pasteError = string.Empty;
                canvas.Message += message => pasteError = message;
                canvas.unserializeAndPaste("Paste", clipboard);
                Require(copy.Nodes.Count == 12 && copy.Edges.Count == originalCount * 2
                    && copy.Nodes.Select(existing => existing.guid).Distinct().Count() == 12,
                    $"Paste duplicates only internal edges and assigns new IDs ({copy.Nodes.Count} nodes, {copy.Edges.Count} edges, expected {originalCount * 2}; {pasteError})");
                Undo.PerformUndo();
                copy.TryClearAllRuntimeCache();
                Require(copy.Nodes.Select(existing => existing.guid).SequenceEqual(originalIds)
                    && copy.Edges.Count == originalCount, "Undo removes only pasted nodes and edges");

                var previousPosition = choice.gridPos;
                var newPosition = previousPosition + new Vector2(30, 45);
                GraphEditing.MoveNodes(copy, new System.Collections.Generic.Dictionary<Node, Vector2>
                {
                    { choice, newPosition }
                });
                Require(choice.gridPos == newPosition, "Move transaction persists model position");
                Undo.PerformUndo();
                Require(choice.gridPos == previousPosition, "Undo restores dragged position");
            }
            finally
            {
                foreach (var node in copy.Nodes)
                {
                    if (node == null) continue;
                    Undo.ClearUndo(node);
                    UnityEngine.Object.DestroyImmediate(node);
                }
                Undo.ClearUndo(copy);
                UnityEngine.Object.DestroyImmediate(copy);
            }

            var runtime = GraphDataConverter.Capture(dialogue, registry, false);
            var runtimeJson = GraphJson.Write(runtime, registry);
            Require(!runtimeJson.Contains("\"position\"") && !GraphJson.Read(runtimeJson, registry).includesLayout,
                "Runtime export omits editor coordinates");
            Require(System.Text.Encoding.UTF8.GetByteCount(runtimeJson) < System.Text.Encoding.UTF8.GetByteCount(json),
                "Runtime export is smaller than editable JSON");
            Debug.Log($"SugarNode JSON payloads, bytes: editable {System.Text.Encoding.UTF8.GetByteCount(json)}, runtime {System.Text.Encoding.UTF8.GetByteCount(runtimeJson)}.");
            var path = AssetDatabase.GenerateUniqueAssetPath("Assets/SugarNodeVerification.asset");
            var native = ScriptableObject.CreateInstance<GraphDataAsset>();
            try
            {
                native.Save(document);
                AssetDatabase.CreateAsset(native, path);
                EditorUtility.SetDirty(native);
                AssetDatabase.SaveAssetIfDirty(native);
                Resources.UnloadAsset(native);
                var loaded = AssetDatabase.LoadAssetAtPath<GraphDataAsset>(path).Load();
                Require(loaded.nodes[0].data is LineData nativeLine && nativeLine.line == ((LineData)document.nodes[0].data).line
                    && loaded.edges.Count == 4, "Unity structured graph data survives reload");
            }
            finally
            {
                if (AssetDatabase.LoadMainAssetAtPath(path) != null) AssetDatabase.DeleteAsset(path);
            }

            VerifyNativeUndo();
            if (Application.isBatchMode) VerifyCustomStore(document);
            Debug.Log("SugarNode verification passed: native and JSON storage, typed and dynamic inputs, 60-node canvas, port IDs, reorder, removal, clipboard, node movement and Undo/Redo.");
        }

        private static void VerifyNodeAttributes(Graph graph, NodeGridElement canvas, GraphTypeRegistry registry)
        {
            var attributes = NodeAttributeHandler.Instance;
            var allowed = attributes.GetAllowedNodeTypes(graph).ToArray();
            var entries = attributes.BuildNodeSearchTree(allowed);
            Require(!allowed.Contains(typeof(SugarDemoNode)) && allowed.Contains(typeof(DialogueChoiceNode)), "OnlyAllowNode");
            Require(entries.OfType<SearchTreeGroupEntry>().Any(entry => entry.level == 1 && entry.content.text == "Dialogue")
                && entries.Any(entry => entry.level == 2 && entry.content.text == "Choices" && Equals(entry.userData, typeof(DialogueChoiceNode))),
                "CreateMenu uses a nested search group");
            Require(attributes.GetGraphCreateMenu(graph.GetType()).menuName == "SugarNode/Demo Graph", "CreateAssetMenu");
            var choice = canvas.nodes.OfType<NodeElement>().Single(node => node.Model is DialogueChoiceNode);
            var color = choice.titleContainer.style.borderLeftColor.value;
            Require(choice.style.width.value.value == 260 && Mathf.Approximately(color.r, 202f / 255)
                && Mathf.Approximately(color.g, 163f / 255) && Mathf.Approximately(color.b, 250f / 255), "NodeWidth and byte NodeColor affect the canvas");
            Require(registry.IdOf(typeof(DialogueChoiceNode)) == "sample.dialogue.choice"
                && registry.Resolve("sample.dialogue.choice").Data == typeof(ChoiceData), "GraphType registers the node and its data");
        }

        private static void VerifyNativeUndo()
        {
            var path = AssetDatabase.GenerateUniqueAssetPath("Assets/SugarNodeNativeUndoCheck.asset");
            var graph = GraphEditing.CreateAsset(typeof(SugarDemoGraph), path);
            try
            {
                var source = (NumberNode)GraphEditing.CreateNode(graph, typeof(NumberNode), Vector2.zero);
                var target = (NumberNode)GraphEditing.CreateNode(graph, typeof(NumberNode), Vector2.right * 300);
                GraphEditing.Edit(graph, "Verify connect", () => Require(graph.ConnectPort(source.result, target.a), "Native edge creation"));
                GraphEditing.SaveAsset(graph);
                GraphEditing.Delete(graph, new[] { target }, Array.Empty<GraphEdge>());
                Require(graph.Nodes.Count == 1 && graph.Edges.Count == 0, "Deleting a native node clears its edges");
                Undo.PerformUndo();
                graph.TryClearAllRuntimeCache();
                Require(graph.Nodes.Count == 2 && graph.Nodes[1] != null && graph.Edges.Count == 1,
                    "Undo restores a native subasset and its edge");
                Undo.PerformRedo();
                graph.TryClearAllRuntimeCache();
                Require(graph.Nodes.Count == 1 && graph.Edges.Count == 0, "Redo deletes the native node and edge");
            }
            finally
            {
                foreach (var node in graph.Nodes) if (node != null) Undo.ClearUndo(node);
                Undo.ClearUndo(graph);
                AssetDatabase.DeleteAsset(path);
            }
        }

        private static void VerifyCustomStore(GraphData document)
        {
            var store = new MemoryGraphStore { Document = document };
            NodeEditorWindow.OpenStore(store);
            var window = EditorWindow.GetWindow<NodeEditorWindow>();
            try
            {
                window.SaveChanges();
                Require(store.Saved && store.Document.edges.Count == 4 && store.Document.nodes.Count == 5,
                    "Custom storage can open and save through the editor");
            }
            finally { window.Close(); }
        }

        private sealed class MemoryGraphStore : IGraphStore
        {
            public GraphData Document { get; set; }
            public bool Saved { get; private set; }
            public GraphData Load() => Document;
            public void Save(GraphData data)
            {
                Document = data;
                Saved = true;
            }
        }

        private static void Require(bool condition, string assertion)
        {
            if (!condition) throw new InvalidOperationException($"SugarNode verification failed: {assertion}.");
        }
    }
}
