using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.Experimental.GraphView;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using static SugarNode.Editor.EditorText;

namespace SugarNode.Editor
{
    /// <summary>
    /// SugarNode 的图编辑窗口，可打开 Unity 图资产、JSON 和自定义存储文档。
    /// <para>SugarNode graph editor for Unity graph assets, JSON documents, and custom stores.</para>
    /// </summary>
    [EditorWindowTitle(title = "SugarNode")]
    public sealed class NodeEditorWindow : EditorWindow
    {
        [SerializeField] private Graph graph;
        [SerializeField] private string jsonPath;
        [SerializeField] private JsonGraphAsset jsonReference;
        [SerializeField] private ScriptableObject storeReference;
        [SerializeField] private string storeLabel;
        [SerializeField] private StyleSheet customStyle;
        private NodeGridElement canvas;
        private NodeInspectorElement inspector;
        private VisualElement navigator;
        private VisualElement inspectorPane;
        private VisualElement emptyState;
        private ScrollView nodeList;
        private ToolbarSearchField nodeFilter;
        private Label documentTitle;
        private Label status;
        private Label counters;
        private Label zoom;
        private Button saveButton;
        private Button addButton;
        private NodeSearchProvider search;
        private GraphTypeRegistry registry;
        private Node inspected;
        private bool ownsGraph;
        private string diskVersion;
        private IGraphStore activeStore;
        private const string FieldPlacementKey = "SugarNode.FieldPlacement";
        private NodeFieldPlacement fieldPlacement;

        private GraphTypeRegistry Types => registry ??= GraphTypeRegistry.Discover();
        private static NodeEditorWindow Instance => GetWindow<NodeEditorWindow>("SugarNode");

        /// <summary>
        /// 打开主图编辑窗口。没有图时可使用当前选中的图资产。
        /// <para>Opens the main editor window and can use the selected graph asset if no graph is open.</para>
        /// </summary>
        [MenuItem("Window/SugarNodeEditor")]
        public static void OpenWindow()
        {
            var window = Instance;
            window.Show();
            if (window.graph == null && Selection.activeObject is Graph selected)
                window.Run(() => window.OpenAssetGraph(selected));
        }

        /// <summary>
        /// 在编辑器中打开图资产。用户取消切换时返回 <c>null</c>。
        /// <para>Opens a graph asset in the editor. Returns <c>null</c> if the user cancels switching documents.</para>
        /// </summary>
        public static NodeEditorWindow OpenGraph(Graph target)
        {
            var window = Instance;
            window.Show();
            if (!window.ConfirmSwitch()) return null;
            window.Run(() => window.OpenAssetGraph(target));
            return window;
        }

        /// <summary>
        /// 打开指定路径的可编辑 JSON 图文档。
        /// <para>Opens an editable JSON graph document at the given path.</para>
        /// </summary>
        public static void OpenJson(string path)
        {
            var window = Instance;
            window.Show();
            if (window.ConfirmSwitch()) window.Run(() => window.OpenJsonFile(path));
        }

        /// <summary>
        /// 在默认主题上叠加一份 USS。传入 <c>null</c> 恢复默认主题。
        /// <para>Applies a USS overlay to the default theme. Pass <c>null</c> to restore the default theme.</para>
        /// </summary>
        public void SetCustomStyle(StyleSheet style)
        {
            var root = rootVisualElement;
            GraphEditorStyle.ApplyDefaults(root);
            var styles = root.styleSheets;
            if (customStyle != null) styles.Remove(customStyle);
            customStyle = style != null && !styles.Contains(style) ? style : null;
            if (customStyle != null) styles.Add(customStyle);
        }

        /// <summary>
        /// 通过自定义存储接口打开一份图文档。保存将写回该存储。
        /// <para>Opens a graph document through a custom store and writes back to that store when saved.</para>
        /// </summary>
        public static void OpenStore(IGraphStore store, string label = null)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            var window = Instance;
            window.Show();
            if (window.ConfirmSwitch()) window.Run(() => window.OpenStoredGraph(store, label));
        }

        private void OnEnable()
        {
            minSize = new Vector2(940, 480);
            saveChangesMessage = Tr("Save changes to the current SugarNode document?");
            Undo.undoRedoPerformed += OnUndo;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndo;
            inspector?.Show(null, null, null);
            if (search != null) DestroyImmediate(search);
        }

        private void OnDestroy() => DisposeWorkingGraph();

        public void CreateGUI()
        {
            var placement = EditorPrefs.GetInt(FieldPlacementKey);
            fieldPlacement = Enum.IsDefined(typeof(NodeFieldPlacement), placement)
                ? (NodeFieldPlacement)placement : NodeFieldPlacement.Sidebar;
            var root = rootVisualElement;
            root.Clear();
            GraphEditorStyle.ApplyDefaults(root);
            if (customStyle != null && !root.styleSheets.Contains(customStyle)) root.styleSheets.Add(customStyle);

            var body = new VisualElement();
            body.AddToClassList("sugar-body");
            body.Add(BuildNavigator());
            body.Add(BuildCanvas());
            body.Add(BuildInspector());
            root.Add(body);
            root.Add(BuildFooter());
            inspectorPane.style.display = fieldPlacement == NodeFieldPlacement.Sidebar ? DisplayStyle.Flex : DisplayStyle.None;
            root.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);

            if (graph == null && !string.IsNullOrEmpty(jsonPath) && File.Exists(jsonPath))
                Run(() => OpenJsonFile(jsonPath, jsonReference));
            else if (graph == null && storeReference is IGraphStore savedStore)
                Run(() => OpenStoredGraph(savedStore, storeLabel));
            else
            {
                if (storeReference is IGraphStore savedReference) activeStore = savedReference;
                ownsGraph = graph != null && !EditorUtility.IsPersistent(graph);
                if (graph != null) Run(() =>
                {
                    var addedRequiredNodes = GraphEditing.EnsureRequiredNodes(graph);
                    if (ownsGraph)
                    {
                        ApplyWorkingGraphFlags(graph);
                        if (addedRequiredNodes) hasUnsavedChanges = true;
                    }
                    else if (addedRequiredNodes) GraphEditing.SaveAsset(graph);
                });
                canvas.Load(graph);
                Refresh();
            }
        }

        private ToolbarMenu BuildFileMenu()
        {
            var file = new ToolbarMenu { text = Tr("File") };
            file.AddToClassList("sugar-menu");
            var create = Tr("New");
            foreach (var entry in NodeAttributeHandler.Instance.GetGraphCreateMenus())
            {
                file.menu.AppendAction($"{create}/{entry.MenuName}", _ => Run(() => CreateGraph(entry.Type, entry.FileName)));
            }
            file.menu.AppendAction(Tr("Open JSON…"), _ => Run(PickJsonFile));
            file.menu.AppendAction(Tr("Save"), _ => SaveChanges(), _ => HasGraph());
            file.menu.AppendSeparator();
            var export = Tr("Export");
            file.menu.AppendAction($"{export}/{Tr("Editable JSON…")}", _ => Run(() => ExportJson(true)), _ => HasGraph());
            file.menu.AppendAction($"{export}/{Tr("Runtime JSON…")}", _ => Run(() => ExportJson(false)), _ => HasGraph());
            file.menu.AppendAction($"{export}/{Tr("Unity graph asset…")}", _ => Run(ConvertToAsset), _ => HasGraph());
            file.menu.AppendAction($"{export}/{Tr("Unity graph data…")}", _ => Run(ExportDataAsset), _ => HasGraph());
            return file;
        }

        private ToolbarMenu BuildViewMenu()
        {
            var view = new ToolbarMenu { text = Tr("View") };
            view.AddToClassList("sugar-menu");
            view.menu.AppendAction(Tr("Graph explorer"), _ => Toggle(navigator), _ => Visibility(navigator));
            var fields = Tr("Node fields");
            view.menu.AppendAction($"{fields}/{Tr("Side panel")}", _ => SetFieldPlacement(NodeFieldPlacement.Sidebar), _ => FieldPlacementStatus(NodeFieldPlacement.Sidebar));
            view.menu.AppendAction($"{fields}/{Tr("On node")}", _ => SetFieldPlacement(NodeFieldPlacement.Inline), _ => FieldPlacementStatus(NodeFieldPlacement.Inline));
            view.menu.AppendAction($"{fields}/{Tr("Hidden")}", _ => SetFieldPlacement(NodeFieldPlacement.Hidden), _ => FieldPlacementStatus(NodeFieldPlacement.Hidden));
            var theme = Tr("Theme");
            view.menu.AppendAction($"{theme}/{Tr("Load USS…")}", _ => Run(PickStyleSheet));
            view.menu.AppendAction($"{theme}/{Tr("Restore default")}", _ => SetCustomStyle(null),
                _ => customStyle != null ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
            return view;
        }

        private void PickStyleSheet()
        {
            var path = EditorUtility.OpenFilePanel(Tr("Load graph style sheet"), Application.dataPath, "uss");
            if (string.IsNullOrEmpty(path)) return;
            var style = AssetDatabase.LoadAssetAtPath<StyleSheet>(FileUtil.GetProjectRelativePath(path));
            if (style == null) throw GraphDiagnostic.InvalidOperation("Choose a USS asset imported into this project.");
            SetCustomStyle(style);
        }

        private VisualElement BuildNavigator()
        {
            navigator = new VisualElement();
            navigator.AddToClassList("sugar-navigator");
            navigator.Add(Text(Tr("GRAPH EXPLORER"), "sugar-overline"));
            var picker = new ObjectField { objectType = typeof(Graph), allowSceneObjects = false, tooltip = Tr("Open a graph asset") };
            picker.name = "graph-picker";
            picker.RegisterValueChangedCallback(evt =>
            {
                if (ConfirmSwitch()) Run(() => OpenAssetGraph(evt.newValue as Graph));
                picker.SetValueWithoutNotify(graph != null && EditorUtility.IsPersistent(graph) ? graph : null);
            });
            navigator.Add(picker);
            nodeFilter = new ToolbarSearchField();
            nodeFilter.AddToClassList("sugar-filter");
            nodeFilter.tooltip = Tr("Filter nodes by name or type");
            nodeFilter.RegisterValueChangedCallback(_ => RefreshNodeList());
            navigator.Add(nodeFilter);
            nodeList = new ScrollView(ScrollViewMode.Vertical);
            nodeList.AddToClassList("sugar-node-list");
            navigator.Add(nodeList);
            return navigator;
        }

        private VisualElement BuildCanvas()
        {
            var work = new VisualElement();
            work.AddToClassList("sugar-work");
            canvas = new NodeGridElement { focusable = true };
            work.Add(canvas);
            canvas.Changed += MarkEdited;
            canvas.SelectionUpdated += RefreshSelection;
            canvas.FieldsEdited += OnFieldsEdited;
            canvas.FieldPlacement = fieldPlacement;
            canvas.Message += ShowMessage;
            canvas.SearchRequested += (panelPosition, graphPosition) => OpenSearch(position.position + panelPosition, graphPosition);
            canvas.viewTransformChanged += view => { if (zoom != null) zoom.text = $"{view.viewTransform.scale.x:P0}"; };

            var tools = new VisualElement();
            tools.AddToClassList("sugar-canvas-tools");
            addButton = Button(Tr("+ Node"), Tr("Search the node catalog"), () =>
                OpenSearch(position.position + addButton.worldBound.center, canvas.Center));
            addButton.AddToClassList("sugar-primary");
            tools.Add(addButton);
            tools.Add(Button(Tr("Frame all"), Tr("Fit all nodes in the canvas"), () => { if (graph != null && graph.Nodes.Count > 0) canvas.FrameAll(); }));
            tools.Add(Button("−", Tr("Zoom out"), () => ZoomBy(0.8f)));
            zoom = Text(1f.ToString("P0"), "sugar-zoom");
            tools.Add(zoom);
            tools.Add(Button("+", Tr("Zoom in"), () => ZoomBy(1.25f)));
            work.Add(tools);

            emptyState = new VisualElement();
            emptyState.AddToClassList("sugar-empty");
            emptyState.Add(Text("◆", "sugar-empty-icon"));
            emptyState.Add(Text(Tr("Open a graph to begin"), "sugar-empty-title"));
            emptyState.Add(Text(Tr("Choose a graph asset or open a JSON file."), "sugar-empty-copy"));
            work.Add(emptyState);
            return work;
        }

        private VisualElement BuildInspector()
        {
            inspectorPane = new VisualElement();
            inspectorPane.AddToClassList("sugar-inspector");
            inspectorPane.Add(Text(Tr("NODE INSPECTOR"), "sugar-overline"));
            inspector = new NodeInspectorElement();
            inspectorPane.Add(inspector);
            return inspectorPane;
        }

        private VisualElement BuildFooter()
        {
            var footer = new VisualElement();
            footer.AddToClassList("sugar-footer");
            documentTitle = Text(string.Empty, "sugar-footer-document");
            status = Text(Tr("Ready"), "sugar-footer-status");
            counters = Text(string.Empty, "sugar-count");
            footer.Add(documentTitle);
            footer.Add(status);
            footer.Add(counters);
            footer.Add(BuildFileMenu());
            footer.Add(BuildViewMenu());
            saveButton = Button(Tr("Save"), Tr("Save document (Ctrl/Cmd+S)"), SaveChanges);
            saveButton.AddToClassList("sugar-save");
            footer.Add(saveButton);
            return footer;
        }

        private void CreateGraph(Type type, string fileName)
        {
            if (!ConfirmSwitch()) return;
            var path = EditorUtility.SaveFilePanelInProject(Tr("Create graph"), string.IsNullOrWhiteSpace(fileName) ? type.Name : fileName, "asset", Tr("Choose a project folder."));
            if (!string.IsNullOrEmpty(path))
                OpenAssetGraph(GraphEditing.CreateAsset(type, AssetDatabase.GenerateUniqueAssetPath(path)));
        }

        private void OpenAssetGraph(Graph target)
        {
            if (graph == target && string.IsNullOrEmpty(jsonPath)) return;
            if (target != null && GraphEditing.EnsureRequiredNodes(target)) GraphEditing.SaveAsset(target);
            DisposeWorkingGraph();
            graph = target;
            jsonPath = null;
            jsonReference = null;
            storeReference = null;
            activeStore = null;
            storeLabel = null;
            diskVersion = null;
            ownsGraph = false;
            hasUnsavedChanges = false;
            canvas?.Load(graph);
            Refresh();
        }

        private void PickJsonFile()
        {
            if (!ConfirmSwitch()) return;
            var path = EditorUtility.OpenFilePanel(Tr("Open SugarNode JSON"), Application.dataPath, "json");
            if (!string.IsNullOrEmpty(path)) OpenJsonFile(path);
        }

        private void OpenJsonFile(string path, JsonGraphAsset reference = null)
        {
            var content = File.ReadAllText(path);
            var store = new JsonGraphStore(Types, () => content);
            var needsSaving = SetWorkingGraph(GraphDataConverter.Create(store.Load(), Types));
            diskVersion = content;
            jsonPath = path;
            jsonReference = reference;
            storeReference = null;
            activeStore = null;
            storeLabel = null;
            RefreshWorkingGraph(needsSaving);
        }

        private void OpenStoredGraph(IGraphStore source, string label)
        {
            var needsSaving = SetWorkingGraph(GraphDataConverter.Create(source.Load(), Types));
            diskVersion = null;
            jsonPath = null;
            jsonReference = null;
            activeStore = source;
            storeReference = source as ScriptableObject;
            storeLabel = label;
            RefreshWorkingGraph(needsSaving);
        }

        private bool SetWorkingGraph(Graph next)
        {
            bool needsSaving;
            try { needsSaving = GraphEditing.EnsureRequiredNodes(next); }
            catch
            {
                DestroyWorkingGraph(next);
                throw;
            }
            DisposeWorkingGraph();
            graph = next;
            ApplyWorkingGraphFlags(graph);
            ownsGraph = true;
            return needsSaving;
        }

        private static void ApplyWorkingGraphFlags(Graph target)
        {
            target.hideFlags = GraphEditing.WorkingObjectFlags;
            foreach (var node in target.Nodes)
                if (node != null) node.hideFlags = GraphEditing.WorkingObjectFlags;
        }

        private void RefreshWorkingGraph(bool needsSaving)
        {
            hasUnsavedChanges = needsSaving;
            canvas?.Load(graph);
            Refresh();
        }

        private void ExportJson(bool includeLayout)
        {
            var path = EditorUtility.SaveFilePanel(Tr("Export SugarNode JSON"), Application.dataPath,
                graph.name + (includeLayout ? string.Empty : ".runtime"), "json");
            if (string.IsNullOrEmpty(path)) return;
            if (!string.IsNullOrEmpty(jsonPath) && Path.GetFullPath(path) == Path.GetFullPath(jsonPath))
            {
                if (!includeLayout) throw GraphDiagnostic.InvalidOperation("Choose a separate destination for the runtime export.");
                SaveChanges();
                return;
            }

            var store = new JsonGraphStore(Types, () => File.ReadAllText(path), json => WriteJson(path, json));
            store.Save(GraphDataConverter.Capture(graph, Types, includeLayout));
            ShowMessage(string.Format(Tr("Exported {0}"), Path.GetFileName(path)));
        }

        private void ConvertToAsset()
        {
            var path = EditorUtility.SaveFilePanelInProject(Tr("Export Unity graph"), graph.name, "asset", Tr("Choose a project folder."));
            if (string.IsNullOrEmpty(path)) return;
            var copy = GraphDataConverter.Create(GraphDataConverter.Capture(graph, Types), Types);
            path = AssetDatabase.GenerateUniqueAssetPath(path);
            GraphEditing.SaveNewAsset(copy, path);
            EditorGUIUtility.PingObject(copy);
            ShowMessage(string.Format(Tr("Created {0}"), Path.GetFileName(path)));
        }

        private void ExportDataAsset()
        {
            var path = EditorUtility.SaveFilePanelInProject(Tr("Export structured graph data"),
                string.Format(Tr("{0} Data"), graph.name), "asset", Tr("Choose a project folder."));
            if (string.IsNullOrEmpty(path)) return;
            var data = GraphDataConverter.Capture(graph, Types);
            var asset = CreateInstance<GraphDataAsset>();
            asset.Save(data);
            path = AssetDatabase.GenerateUniqueAssetPath(path);
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssetIfDirty(asset);
            EditorGUIUtility.PingObject(asset);
            ShowMessage(string.Format(Tr("Created {0}"), Path.GetFileName(path)));
        }

        /// <summary>
        /// 将当前图保存到原来的资产、JSON 文件或自定义存储。
        /// <para>Saves the current graph back to its asset, JSON file, or custom store.</para>
        /// </summary>
        public override void SaveChanges()
        {
            if (graph == null) { base.SaveChanges(); return; }
            Run(() =>
            {
                if (activeStore != null)
                {
                    activeStore.Save(GraphDataConverter.Capture(graph, Types));
                    if (storeReference != null && EditorUtility.IsPersistent(storeReference))
                    {
                        EditorUtility.SetDirty(storeReference);
                        AssetDatabase.SaveAssetIfDirty(storeReference);
                    }
                }
                else if (string.IsNullOrEmpty(jsonPath)) GraphEditing.SaveAsset(graph);
                else
                {
                    if (File.Exists(jsonPath) && diskVersion != null && File.ReadAllText(jsonPath) != diskVersion
                        && !EditorUtility.DisplayDialog(Tr("File changed on disk"), Tr("Overwrite this file with the open graph?"), Tr("Overwrite"), Tr("Cancel")))
                        return;
                    var store = new JsonGraphStore(Types, () => File.ReadAllText(jsonPath), json =>
                    {
                        WriteJson(jsonPath, json);
                        diskVersion = json;
                    });
                    store.Save(GraphDataConverter.Capture(graph, Types));
                }
                base.SaveChanges();
                hasUnsavedChanges = false;
                RefreshFooter();
                ShowMessage(Tr("Saved"));
            });
        }

        /// <summary>
        /// 重新加载当前工作副本的来源并放弃未保存的修改。
        /// <para>Reloads the source of the current working copy and discards unsaved changes.</para>
        /// </summary>
        public override void DiscardChanges()
        {
            if (ownsGraph && !string.IsNullOrEmpty(jsonPath) && File.Exists(jsonPath))
                Run(() => OpenJsonFile(jsonPath, jsonReference));
            else if (ownsGraph && activeStore != null)
                Run(() => OpenStoredGraph(activeStore, storeLabel));
            base.DiscardChanges();
        }

        private static void WriteJson(string path, string content)
        {
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, content, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }

            var assetPath = FileUtil.GetProjectRelativePath(path);
            if (assetPath.StartsWith("Assets/", StringComparison.Ordinal)) AssetDatabase.ImportAsset(assetPath);
        }

        private bool ConfirmSwitch()
        {
            if (!hasUnsavedChanges) return true;
            var answer = EditorUtility.DisplayDialogComplex(Tr("Unsaved graph"), saveChangesMessage, Tr("Save"), Tr("Cancel"), Tr("Discard"));
            if (answer == 0) { SaveChanges(); return !hasUnsavedChanges; }
            return answer == 2;
        }

        private void DisposeWorkingGraph()
        {
            if (!ownsGraph || graph == null) return;
            DestroyWorkingGraph(graph);
            ownsGraph = false;
        }

        private static void DestroyWorkingGraph(Graph target)
        {
            foreach (var node in target.Nodes)
            {
                if (node != null) DestroyImmediate(node);
            }
            DestroyImmediate(target);
        }

        private void OpenSearch(Vector2 screen, Vector2 graphPosition)
        {
            if (graph == null) return;
            search ??= CreateInstance<NodeSearchProvider>();
            search.hideFlags = HideFlags.HideAndDontSave;
            search.Types = NodeAttributeHandler.Instance.GetAllowedNodeTypes(graph, forCreation: true).ToArray();
            search.Picked = type => Run(() => canvas.Create(type, graphPosition));
            SearchWindow.Open(new SearchWindowContext(screen), search);
        }

        private void MarkEdited()
        {
            if (ownsGraph) hasUnsavedChanges = true;
            RefreshFooter();
            RefreshNodeList();
        }

        private void OnUndo()
        {
            if (graph == null || canvas == null) return;
            graph.TryClearAllRuntimeCache();
            canvas.Rebuild();
            inspected = null;
            MarkEdited();
            RefreshSelection();
        }

        private void Refresh()
        {
            if (canvas == null) return;
            inspected = null;
            var objectField = rootVisualElement.Q<ObjectField>("graph-picker");
            objectField.SetValueWithoutNotify(graph != null && EditorUtility.IsPersistent(graph) ? graph : null);
            nodeFilter.SetValueWithoutNotify(string.Empty);
            RefreshFooter();
            RefreshNodeList();
            RefreshSelection();
            ShowMessage(graph == null ? Tr("Ready") : Tr("Right-click the canvas or use + Node to add a node."));
        }

        private void RefreshFooter()
        {
            if (canvas == null) return;
            var open = graph != null;
            documentTitle.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            counters.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            saveButton.SetEnabled(open);
            addButton.SetEnabled(open);
            emptyState.style.display = open ? DisplayStyle.None : DisplayStyle.Flex;
            if (!open) return;

            var dirty = hasUnsavedChanges || (!ownsGraph && EditorUtility.IsDirty(graph));
            var format = activeStore != null
                ? storeLabel ?? (activeStore is GraphDataAsset ? Tr("Unity graph data") : Tr("Custom graph store"))
                : ownsGraph ? Tr("JSON document") : Tr("Unity graph asset");
            documentTitle.text = dirty ? graph.name + " *" : graph.name;
            documentTitle.tooltip = graph.name + "\n" + format + (dirty ? "\n" + Tr("Unsaved changes") : string.Empty);
            var issues = graph.Diagnostics;
            counters.text = string.Format(Tr("Nodes {0} · Edges {1}"), graph.Nodes.Count, graph.Edges.Count);
            if (issues.Count > 0) counters.text += " · " + string.Format(Tr("Issues {0}"), issues.Count);
            counters.tooltip = string.Join("\n", issues.Take(8).Select(issue => issue.GetText(Tr)));
        }

        private void RefreshNodeList()
        {
            nodeList.Clear();
            if (graph == null)
            {
                nodeList.Add(Text(Tr("No graph loaded"), "sugar-muted"));
                return;
            }

            var query = nodeFilter.value?.Trim() ?? string.Empty;
            var matches = graph.Nodes.Where(node => node != null && (node.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || node.GetType().Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)).ToArray();
            foreach (var node in matches)
            {
                var item = Button(node.name, node.GetType().Name, () => canvas.Inspect(node, true));
                item.AddToClassList("sugar-node-list-item");
                item.EnableInClassList("sugar-node-list-active", node == canvas.SelectedNode);
                nodeList.Add(item);
            }

            if (matches.Length == 0) nodeList.Add(Text(query.Length == 0 ? Tr("Add the first node from the canvas.") : Tr("No matching nodes"), "sugar-muted"));
        }

        private void RefreshSelection()
        {
            var selected = canvas.SelectedNode;
            if (fieldPlacement == NodeFieldPlacement.Sidebar && (selected != inspected || selected == null))
            {
                inspected = selected;
                inspector.Show(graph, selected, rebuild => OnFieldsEdited(selected, rebuild));
            }
            RefreshNodeList();
        }

        private void OnFieldsEdited(Node node, bool rebuild)
        {
            if (rebuild)
            {
                inspected = null;
                canvas.Rebuild();
                RefreshSelection();
            }
            else canvas.RefreshNode(node);
            MarkEdited();
        }

        private void SetFieldPlacement(NodeFieldPlacement placement)
        {
            if (fieldPlacement == placement) return;
            fieldPlacement = placement;
            EditorPrefs.SetInt(FieldPlacementKey, (int)placement);
            canvas.FieldPlacement = placement;
            inspectorPane.style.display = placement == NodeFieldPlacement.Sidebar ? DisplayStyle.Flex : DisplayStyle.None;
            if (placement != NodeFieldPlacement.Sidebar) inspector.Show(null, null, null);
            inspected = null;
            canvas.Rebuild();
            RefreshSelection();
        }

        private DropdownMenuAction.Status FieldPlacementStatus(NodeFieldPlacement placement) =>
            fieldPlacement == placement ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal;

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (!(evt.ctrlKey || evt.commandKey)) return;
            if (evt.keyCode == KeyCode.S) { SaveChanges(); evt.StopPropagation(); }
            else if (evt.keyCode == KeyCode.F) { nodeFilter.Focus(); evt.StopPropagation(); }
        }

        private void ZoomBy(float factor)
        {
            if (graph == null) return;
            var current = canvas.viewTransform.scale.x;
            var scale = Mathf.Clamp(current * factor, 0.25f, 2f);
            var anchor = canvas.worldBound.size * 0.5f;
            var translation = anchor - (anchor - (Vector2)canvas.viewTransform.position) * (scale / current);
            canvas.UpdateViewTransform(translation, Vector3.one * scale);
        }

        private void ShowMessage(string message)
        {
            if (status != null) { status.text = message; status.tooltip = message; }
        }

        private void Run(Action action)
        {
            try { action(); }
            catch (Exception error)
            {
                ShowMessage(EditorText.ReportError(error));
            }
        }

        private DropdownMenuAction.Status HasGraph() => graph == null ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal;
        private static void Toggle(VisualElement element) => element.style.display =
            element.resolvedStyle.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None;
        private static DropdownMenuAction.Status Visibility(VisualElement element) => element == null
            || element.resolvedStyle.display == DisplayStyle.None ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Checked;
        private static Label Text(string text, string labelClass) => NodeInspectorElement.Text(text, labelClass);

        private static Button Button(string text, string tooltip, Action action)
        {
            var button = new Button(action) { text = text, tooltip = tooltip };
            button.AddToClassList("sugar-button");
            return button;
        }

        [OnOpenAsset]
        public static bool OpenAsset(int instanceID, int line)
        {
            var asset = EditorUtility.InstanceIDToObject(instanceID);
            if (asset is Graph target)
            {
                OpenGraph(target);
                return true;
            }

            if (asset is JsonGraphAsset reference && reference.Source != null)
            {
                var window = Instance;
                window.Show();
                if (window.ConfirmSwitch())
                    window.Run(() => window.OpenJsonFile(Path.GetFullPath(AssetDatabase.GetAssetPath(reference.Source)), reference));
                return true;
            }
            if (asset is IGraphStore store)
            {
                if (store is GraphDataAsset data && string.IsNullOrEmpty(data.Load()?.graphType)) return false;
                OpenStore(store);
                return true;
            }
            return false;
        }

        private sealed class NodeSearchProvider : ScriptableObject, ISearchWindowProvider
        {
            internal Type[] Types;
            internal Action<Type> Picked;

            public System.Collections.Generic.List<SearchTreeEntry> CreateSearchTree(SearchWindowContext context)
                => NodeAttributeHandler.Instance.BuildNodeSearchTree(Types);

            public bool OnSelectEntry(SearchTreeEntry searchTreeEntry, SearchWindowContext context)
            {
                if (searchTreeEntry.userData is not Type type) return false;
                Picked?.Invoke(type);
                return true;
            }
        }
    }
}
