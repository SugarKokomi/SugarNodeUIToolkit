using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;
using PortView = UnityEditor.Experimental.GraphView.Port;
using static SugarNode.Editor.EditorText;

namespace SugarNode.Editor
{
    /// <summary>
    /// 显示 SugarNode 图内容的 UI Toolkit 画布，也可独立嵌入调试窗口。
    /// <para>UI Toolkit canvas for SugarNode graphs that can also be embedded in a debugger window.</para>
    /// </summary>
    public sealed class NodeGridElement : GraphView
    {
        internal Graph Model { get; private set; }
        internal event Action Changed;
        internal event Action SelectionUpdated;
        internal event Action<Node, bool> FieldsEdited;
        internal event Action<Vector2, Vector2> SearchRequested;
        internal event Action<string> Message;
        private readonly Dictionary<string, SugarPortView> portViews = new Dictionary<string, SugarPortView>();
        private readonly Dictionary<string, NodeElement> nodeViews = new Dictionary<string, NodeElement>();
        private readonly HashSet<string> openFieldPanels = new HashSet<string>();
        private bool rebuilding;
        private bool selectionQueued;
        private GraphDebugSession debugSession;
        private const string ClipboardPrefix = "SugarNode.Selection/v1\n";

        internal Node SelectedNode => selection.OfType<NodeElement>().FirstOrDefault()?.Model;
        internal NodeFieldPlacement FieldPlacement { get; set; }
        internal Vector2 Center
        {
            get
            {
                var center = contentViewContainer.WorldToLocal(worldBound.center);
                return float.IsNaN(center.x) || float.IsNaN(center.y) ? new Vector2(80, 90) : center;
            }
        }

        /// <summary>
        /// 创建支持平移、缩放和节点选择的画布。
        /// <para>Creates a canvas with panning, zooming, and node selection.</para>
        /// </summary>
        public NodeGridElement()
        {
            AddToClassList("sugar-canvas");
            var grid = new GridBackground();
            grid.AddToClassList("sugar-grid");
            Insert(0, grid);
            SetupZoom(0.25f, 2f);
            this.AddManipulator(new ContentDragger());
            this.AddManipulator(new SelectionDragger());
            this.AddManipulator(new RectangleSelector());
            graphViewChanged = ApplyViewChange;
            serializeGraphElements = Copy;
            canPasteSerializedData = data => debugSession == null && Model != null && data != null && data.StartsWith(ClipboardPrefix, StringComparison.Ordinal);
            unserializeAndPaste = (_, data) => Paste(data);
            RegisterCallback<MouseDownEvent>(evt => { if (evt.button == 0) QueueSelectionUpdate(); });
            RegisterCallback<AttachToPanelEvent>(evt => { if (evt.target == this) SubscribeToDebugSession(); });
            RegisterCallback<DetachFromPanelEvent>(evt => { if (evt.target == this) UnsubscribeFromDebugSession(); });
        }

        /// <summary>
        /// 以只读方式显示会话中的图和节点状态。传入 <c>null</c> 解除绑定。
        /// <para>Shows a session's graph and node states in a read-only view. Pass <c>null</c> to detach it.</para>
        /// </summary>
        public void Observe(GraphDebugSession session)
        {
            UnsubscribeFromDebugSession();
            debugSession = session;
            Load(session?.Graph);
            if (panel != null) SubscribeToDebugSession();
        }

        private void SubscribeToDebugSession()
        {
            if (debugSession == null) return;
            debugSession.StateChanged += UpdateDebugState;
            foreach (var view in nodeViews.Values) view.SetDebugState(debugSession.GetState(view.Model));
        }

        private void UnsubscribeFromDebugSession()
        {
            if (debugSession != null) debugSession.StateChanged -= UpdateDebugState;
        }

        private void UpdateDebugState(Node node, NodeDebugState state)
        {
            if (nodeViews.TryGetValue(node.guid, out var view)) view.SetDebugState(state);
        }

        internal void Load(Graph graph)
        {
            if (Model != graph) openFieldPanels.Clear();
            Model = graph;
            Rebuild();
            if (graph != null && graph.Nodes.Count > 0) schedule.Execute(() => FrameAll()).ExecuteLater(60);
            else UpdateViewTransform(Vector3.zero, Vector3.one);
        }

        internal void Rebuild(string selectId = null)
        {
            var picked = new HashSet<string>(selection.OfType<NodeElement>().Select(node => node.Model.guid));
            if (selectId != null)
            {
                picked.Clear();
                picked.Add(selectId);
            }

            rebuilding = true;
            try
            {
                ClearSelection();
                DeleteElements(graphElements.ToList());
                nodeViews.Clear();
                portViews.Clear();
                if (Model == null) return;

                Model.TryBuildAllRuntimeCache();
                foreach (var node in Model.Nodes)
                {
                    if (node == null || nodeViews.ContainsKey(node.guid)) continue;
                    var view = new NodeElement(node, this, QueueSelectionUpdate);
                    if (debugSession != null)
                    {
                        view.capabilities &= ~(Capabilities.Movable | Capabilities.Deletable | Capabilities.Copiable);
                        view.SetDebugState(debugSession.GetState(node));
                    }
                    nodeViews.Add(node.guid, view);
                    AddElement(view);
                    foreach (var pair in view.Ports)
                        portViews.TryAdd(pair.Key, pair.Value);
                    if (picked.Contains(node.guid)) AddToSelection(view);
                }

                foreach (var edge in Model.Edges)
                {
                    if (edge == null || string.IsNullOrEmpty(edge.output) || string.IsNullOrEmpty(edge.input)) continue;
                    if (portViews.TryGetValue(edge.output, out var output) && portViews.TryGetValue(edge.input, out var input)
                        && output.Model is OutputPort modelOutput && modelOutput.Connections.Contains(input.Model))
                    {
                        var view = output.ConnectTo(input);
                        if (debugSession != null) view.capabilities &= ~Capabilities.Deletable;
                        view.AddToClassList("sugar-edge");
                        AddElement(view);
                    }
                }
            }
            finally
            {
                rebuilding = false;
                QueueSelectionUpdate();
            }
        }

        internal void Inspect(Node node, bool frame)
        {
            if (node == null || !nodeViews.TryGetValue(node.guid, out var view)) return;
            ClearSelection();
            AddToSelection(view);
            if (frame) FrameSelection();
            QueueSelectionUpdate();
        }

        internal void RefreshNode(Node node)
        {
            if (node != null && nodeViews.TryGetValue(node.guid, out var view)) view.RefreshContent();
        }

        internal void AddInlineFields(NodeElement view)
        {
            if (debugSession != null || FieldPlacement != NodeFieldPlacement.Inline) return;
            var node = view.Model;
            view.AddInlineFields(openFieldPanels.Contains(node.guid),
                () => new NodeFieldEditor(Model, node, true, rebuild => FieldsEdited?.Invoke(node, rebuild)),
                open =>
                {
                    if (open) openFieldPanels.Add(node.guid);
                    else openFieldPanels.Remove(node.guid);
                });
        }

        internal Node Create(Type type, Vector2 position)
        {
            var node = GraphEditing.CreateNode(Model, type, position);
            Rebuild(node.guid);
            Changed?.Invoke();
            return node;
        }

        internal void CommitConnection(Edge edge)
        {
            if (debugSession != null || Model == null || edge.output?.userData is not OutputPort output || edge.input?.userData is not InputPort input
                || !Model.CanConnect(output, input, true))
                return;

            GraphEditing.Edit(Model, Tr("Connect ports"), () => Model.ConnectPort(output, input, true));
            schedule.Execute(() => Rebuild());
            Changed?.Invoke();
        }

        public override List<PortView> GetCompatiblePorts(PortView startPort, NodeAdapter nodeAdapter)
        {
            if (Model == null || debugSession != null) return new List<PortView>();
            return ports.Where(port => startPort.userData is OutputPort output && port.userData is InputPort input
                ? Model.CanConnect(output, input, true)
                : port.userData is OutputPort source && startPort.userData is InputPort target
                    && Model.CanConnect(source, target, true)).ToList();
        }

        public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
        {
            if (Model == null) return;
            var panelPosition = evt.mousePosition;
            var graphPosition = contentViewContainer.WorldToLocal(panelPosition);
            if (debugSession == null) evt.menu.AppendAction(Tr("Add node…"), _ => SearchRequested?.Invoke(panelPosition, graphPosition));
            evt.menu.AppendAction(Tr("Frame all"), _ => FrameAll(), _ => Model.Nodes.Count > 0 ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
            if (debugSession != null) return;
            evt.menu.AppendSeparator();
            base.BuildContextualMenu(evt);
        }

        private GraphViewChange ApplyViewChange(GraphViewChange change)
        {
            if (rebuilding || Model == null) return change;
            if (debugSession != null)
            {
                change.elementsToRemove?.Clear();
                change.edgesToCreate?.Clear();
                return change;
            }
            if (change.movedElements != null)
            {
                var positions = change.movedElements.OfType<NodeElement>()
                    .Where(view => view.Model.gridPos != view.GetPosition().position)
                    .ToDictionary(view => view.Model, view => view.GetPosition().position);
                if (positions.Count > 0)
                {
                    GraphEditing.MoveNodes(Model, positions);
                    Changed?.Invoke();
                }
            }

            if (change.elementsToRemove != null && change.elementsToRemove.Count > 0)
            {
                var removed = change.elementsToRemove.OfType<NodeElement>().Select(view => view.Model).ToArray();
                if (!GraphEditing.CanDelete(Model, removed))
                {
                    Message?.Invoke(Tr("This graph requires the selected node type."));
                    change.elementsToRemove.Clear();
                    return change;
                }

                var disconnected = change.elementsToRemove.OfType<Edge>()
                    .Where(edge => edge.output?.userData is OutputPort && edge.input?.userData is InputPort)
                    .Select(edge => new GraphEdge(((Port)edge.output.userData).Guid, ((Port)edge.input.userData).Guid)).ToArray();
                if (removed.Length > 0 || disconnected.Length > 0)
                {
                    GraphEditing.Delete(Model, removed, disconnected);
                    schedule.Execute(() => Rebuild());
                    Changed?.Invoke();
                }
            }
            return change;
        }

        private void QueueSelectionUpdate()
        {
            if (rebuilding || selectionQueued) return;
            selectionQueued = true;
            schedule.Execute(() =>
            {
                selectionQueued = false;
                SelectionUpdated?.Invoke();
            });
        }

        [Serializable]
        private sealed class ClipboardNode
        {
            public string type;
            public string title;
            public string json;
            public Vector2 position;
        }

        [Serializable]
        private sealed class ClipboardGraph
        {
            public List<ClipboardNode> nodes = new List<ClipboardNode>();
            public List<GraphEdge> edges = new List<GraphEdge>();
        }

        private string Copy(IEnumerable<GraphElement> elements)
        {
            if (Model == null) return string.Empty;
            var copied = new ClipboardGraph();
            var ids = new HashSet<string>();
            foreach (var view in elements.OfType<NodeElement>())
            {
                var node = view.Model;
                copied.nodes.Add(new ClipboardNode
                {
                    type = node.GetType().AssemblyQualifiedName,
                    title = node.name,
                    json = EditorJsonUtility.ToJson(node),
                    position = node.gridPos
                });
                foreach (var port in node.AllPorts) ids.Add(port.Guid);
            }

            if (copied.nodes.Count == 0) return string.Empty;
            copied.edges.AddRange(Model.Edges.Where(edge => edge != null && ids.Contains(edge.output) && ids.Contains(edge.input)));
            return ClipboardPrefix + JsonUtility.ToJson(copied);
        }

        private void Paste(string data)
        {
            if (Model == null || debugSession != null || data == null || !data.StartsWith(ClipboardPrefix, StringComparison.Ordinal)) return;
            var pasted = new List<Node>();
            try
            {
                var clipboard = JsonUtility.FromJson<ClipboardGraph>(data.Substring(ClipboardPrefix.Length));
                if (clipboard?.nodes == null || clipboard.nodes.Count == 0) return;
                var types = NodeAttributeHandler.Instance.GetAllowedNodeTypes(Model)
                    .ToDictionary(type => type.AssemblyQualifiedName);
                var topLeft = new Vector2(clipboard.nodes.Min(node => node.position.x), clipboard.nodes.Min(node => node.position.y));
                var idMap = new Dictionary<string, string>();
                foreach (var item in clipboard.nodes)
                {
                    if (item.type == null || !types.TryGetValue(item.type, out var type))
                        throw GraphDiagnostic.InvalidOperation("The destination graph does not allow one of the copied nodes.");

                    var node = (Node)ScriptableObject.CreateInstance(type);
                    pasted.Add(node);
                    EditorJsonUtility.FromJsonOverwrite(item.json, node);
                    node.name = item.title;
                    node.m_graph = null;
                    node.guid = Guid.NewGuid().ToString("N");
                    node.gridPos = Center + item.position - topLeft + new Vector2(22, 22);
                    node.RebuildPorts();
                    foreach (var port in node.AllPorts)
                    {
                        var old = port.Guid;
                        port.m_guid = Guid.NewGuid().ToString("N");
                        if (port is OutputPort output) output.m_connectionsGUID?.Clear();
                        idMap.Add(old, port.Guid);
                    }
                }

                GraphEditing.AddNodes(Model, pasted, Tr("Paste nodes"), () =>
                {
                    foreach (var edge in clipboard.edges)
                    {
                        if (idMap.TryGetValue(edge.output, out var output) && idMap.TryGetValue(edge.input, out var input))
                            Model.ConnectPort(output, input);
                    }
                });
                Rebuild(pasted[0].guid);
                foreach (var node in pasted.Skip(1)) AddToSelection(nodeViews[node.guid]);
                Changed?.Invoke();
            }
            catch (Exception error)
            {
                foreach (var node in pasted)
                {
                    if (node != null && node.graph == null) UnityEngine.Object.DestroyImmediate(node);
                }
                Message?.Invoke(EditorText.ReportError(error));
            }
        }
    }
}
