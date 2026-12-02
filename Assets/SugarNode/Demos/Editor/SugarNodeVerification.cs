using System;
using System.Linq;
using SugarNode.Samples;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;

namespace SugarNode.Editor
{
    internal static class SugarNodeVerification
    {
        [MenuItem("Tools/SugarNode/Verify Demo Graphs")]
        public static void Verify()
        {
            DemoAssets.CreateMissingDemos();
            var registry = GraphTypeRegistry.Discover();
            var dialogue = AssetDatabase.LoadAssetAtPath<Graph>(DemoAssets.DialoguePath);
            var jsonAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(DemoAssets.JsonPath);
            var values = AssetDatabase.LoadAssetAtPath<Graph>(DemoAssets.ValuesPath);
            var stress = AssetDatabase.LoadAssetAtPath<Graph>(DemoAssets.StressPath);
            var listDemo = AssetDatabase.LoadAssetAtPath<Graph>(DemoAssets.ListPath);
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
            VerifyNestedPorts(registry);

            var json = GraphJson.Write(GraphDataConverter.Capture(dialogue, registry), registry);
            var document = GraphJson.Read(json, registry);
            Require(document.nodes[0].data is LineData line && line.speaker == "Keeper", "Nested JSON node fields");
            var legacy = GraphDataConverter.Create(GraphJson.Read(jsonAsset.text, registry), registry);
            Require(legacy.Edges.Count == 4 && legacy.Nodes.OfType<DialogueChoiceNode>().Single().choices[1]
                .Connection.Node.name == "Harbor steps", "Checked-in version 1 JSON restores fields, port IDs and edges");
            DestroyGraph(legacy);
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

        private static void VerifyNestedPorts(GraphTypeRegistry registry)
        {
            var asset = AssetDatabase.LoadAssetAtPath<Graph>(DemoAssets.NestedPath);
            var original = asset.Nodes.OfType<NestedChoiceNode>().Single();
            Require(asset.Edges.Count == 3 && asset.Issues.Count == 0 && original.Inputs.Count == 1 && original.Outputs.Count == 3,
                "Nested port discovery without Init in a Unity asset");
            var alternate = original.choices[0].rules[0].alternate;
            var id = alternate.Guid;
            Require(alternate.FieldPath == "choices.Array.data[0].rules.Array.data[0].alternate", "Deep port field path");

            var json = GraphJson.Write(GraphDataConverter.Capture(asset, registry), registry);
            Require(json.Contains("\"fields\"") && json.Contains("\"rules\""), "Nested node fields are JSON objects and arrays");
            var graph = GraphDataConverter.Create(GraphJson.Read(json, registry), registry);
            try
            {
                const string path = "choices";
                var node = graph.Nodes.OfType<NestedChoiceNode>().Single();
                Require(node.choices[0].rules[0].condition == "Gate is closed"
                    && graph.GetOutputPort(id).Connection.Node.name == "Closed gate", "Deep fields and edges survive JSON reload");
                VerifyInlineSockets(graph, node, id);

                GraphEditing.EditCollection(graph, node, path, CollectionChange.Move, 0, 1);
                Require(node.choices[1].rules[0].alternate.Guid == id && graph.GetOutputPort(id).Connection != null && graph.Edges.Count == 3,
                    "Reordering a parent preserves nested port IDs and edges");
                GraphEditing.EditCollection(graph, node, path, CollectionChange.Duplicate, 1);
                Require(node.choices[2].text == node.choices[1].text && node.choices[2].next.Guid != node.choices[1].next.Guid
                    && node.choices[2].rules[0].alternate.Guid != id && node.choices[2].rules[0].alternate.Connection == null && graph.Edges.Count == 3,
                    "Duplicating a parent copies fields and assigns fresh IDs to every new port");
                GraphEditing.EditCollection(graph, node, path, CollectionChange.Remove, 1);
                Require(graph.Edges.Count == 1 && graph.GetOutputPort(id) == null, "Removing a parent clears edges to descendant ports");
                Undo.PerformUndo();
                graph.TryClearAllRuntimeCache();
                Require(graph.Edges.Count == 3 && node.choices.Count == 3 && graph.GetOutputPort(id).Connection != null,
                    "Undo restores nested fields, port IDs and edges together");
                Undo.PerformRedo();
                graph.TryClearAllRuntimeCache();
                Require(graph.Edges.Count == 1 && node.choices.Count == 2 && graph.GetOutputPort(id) == null,
                    "Redo removes nested ports and edges again");
                GraphEditing.EditCollection(graph, node, "choices.Array.data[1].rules", CollectionChange.Add);
                Require(node.choices[1].rules.Count == 2 && !string.IsNullOrWhiteSpace(node.choices[1].rules[1].alternate.Guid),
                    "Adding an item to a nested list discovers its declared port");
            }
            finally { DestroyGraph(graph); }
        }

        private static void VerifyInlineSockets(Graph graph, NestedChoiceNode node, string id)
        {
            using var serialized = new SerializedObject(node);
            using var choice = serialized.FindProperty("choices.Array.data[0]");
            using var rule = choice.FindPropertyRelative("rules.Array.data[0]");
            choice.isExpanded = true;
            rule.isExpanded = true;

            var canvas = new NodeGridElement();
            canvas.Load(graph);
            try
            {
                var view = canvas.nodes.OfType<NodeElement>().Single(item => item.Model == node);
                var port = view.Ports[id];
                var edge = canvas.edges.Single(item => item.output == port);
                view.AddInlineFields(true, () => new NodeFieldEditor(graph, node, true, _ => { }), _ => { });
                var fields = view.Q<NodeFieldEditor>();
                Require(fields.Query<UnityEditor.UIElements.PropertyField>().ToList().Count == 0
                    && fields.Query<IMGUIContainer>().ToList().Count == 0 && fields.Query<TextField>().ToList().Count > 4,
                    "Inline field editor uses native controls for nested fields");
                Require(port.parent == fields.GetVisiblePortRow(id) && port.node == view && edge.output == port
                    && view.Query<SugarPortView>().ToList().Count(item => item.Model.Guid == id) == 1,
                    "Existing edge uses the same socket beside its nested field, with no header duplicate");
                Require(canvas.GetCompatiblePorts(port, null).Any(), "Field sockets participate in native edge dragging");

                view.expanded = false;
                Require(port.parent == view.outputContainer && edge.output == port && graph.Edges.Count == 3,
                    "Collapsing a node brings sockets back to the header without changing connections");
                view.expanded = true;
                Require(port.parent == view.Q<NodeFieldEditor>().GetVisiblePortRow(id) && edge.output == port,
                    "Reopening a node restores the same socket to its field row");
            }
            finally { canvas.Load(null); }
        }

        private static void DestroyGraph(Graph graph)
        {
            foreach (var node in graph.Nodes)
            {
                Undo.ClearUndo(node);
                UnityEngine.Object.DestroyImmediate(node);
            }
            Undo.ClearUndo(graph);
            UnityEngine.Object.DestroyImmediate(graph);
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
