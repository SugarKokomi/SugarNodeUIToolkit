using System;
using System.IO;
using System.Linq;
using System.Text;
using SugarNode.Samples;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SugarNode.Editor
{
    internal sealed class DemoWorkspace : EditorWindow
    {
        internal const string Root = "Assets/SugarNode/Demos/Editor";
        internal const string Folder = Root + "/Graphs";
        internal const string DialoguePath = Folder + "/01 Lantern Gate.asset";
        internal const string ValuesPath = Folder + "/02 Typed Calculation.asset";
        internal const string StressPath = Folder + "/03 Sixty Node Canvas.asset";
        internal const string ListPath = Folder + "/04 Dynamic Number List.asset";
        internal const string JsonPath = Folder + "/Lantern Gate.json";
        private Label result;

        [InitializeOnLoadMethod]
        private static void RegisterLauncher() => NodeEditorWindow.OpenDemos = Open;

        [MenuItem("Tools/SugarNode/Open Demo Library")]
        internal static void Open()
        {
            Undo.FlushUndoRecordObjects();
            var window = GetWindow<DemoWorkspace>("SugarNode Demos");
            window.minSize = new Vector2(420, 355);
            window.Show();
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            ApplyStyle(root);
            var scroll = new ScrollView();
            scroll.AddToClassList("sugar-demo");
            root.Add(scroll);
            scroll.Add(Text("SUGARNODE", "sugar-overline"));
            scroll.Add(Text("Demo library", "sugar-empty-title"));

            Card(scroll, "Lantern Gate", "Play a three-choice dialogue. Reorder its ports in the inspector and follow the same branch.",
                DialoguePath, ("Play", () => DialoguePreview.Show(LoadDemo(DialoguePath))));
            Card(scroll, "Typed Calculation", "Typed connections evaluate (3 + 4) × 10 through the graph.",
                ValuesPath, ("Evaluate", () =>
                {
                    var graph = LoadDemo(ValuesPath);
                    graph.TryBuildAllRuntimeCache();
                    var output = graph.Nodes.OfType<NumberNode>().Single(node => node.name == "Result");
                    result.text = $"Result  ·  {output.result.GetValue()}";
                }));
            Card(scroll, "Sixty Node Canvas", "Inspect, pan, zoom and edit 60 nodes with linked rows of values.", StressPath);
            Card(scroll, "Dynamic Number List", "Add or reorder typed inputs. Two connected values and one default add up to 15.",
                ListPath, ("Evaluate", () => result.text = $"Total  ·  {EvaluateList(LoadDemo(ListPath))}"));
            result = Text(string.Empty, "sugar-section-title");
            scroll.Add(result);
        }

        private static void Card(VisualElement parent, string title, string text, string path,
            (string Title, Action Action)? extra = null)
        {
            var card = new VisualElement();
            card.AddToClassList("sugar-demo-card");
            card.Add(Text(title, "sugar-section-title"));
            card.Add(Text(text, "sugar-muted"));
            var row = new VisualElement();
            row.AddToClassList("sugar-row");
            row.Add(Button("Open graph", () => NodeEditorWindow.OpenGraph(LoadDemo(path))));
            if (extra.HasValue) row.Add(Button(extra.Value.Title, extra.Value.Action));
            if (path == DialoguePath)
                row.Add(Button("Open JSON", () =>
                {
                    LoadDemo(DialoguePath);
                    NodeEditorWindow.OpenJsonDocument(Path.GetFullPath(JsonPath));
                }));
            card.Add(row);
            parent.Add(card);
        }

        private static Label Text(string value, string css) => NodeInspectorElement.Text(value, css);

        internal static void ApplyStyle(VisualElement root)
        {
            root.AddToClassList("sugar-workspace");
            var shared = Resources.Load<StyleSheet>("NodeEditorWindow_StyleSheet");
            var demos = AssetDatabase.LoadAssetAtPath<StyleSheet>(Root + "/Windows/DemoWorkspace.uss");
            if (shared != null && !root.styleSheets.Contains(shared)) root.styleSheets.Add(shared);
            if (demos != null && !root.styleSheets.Contains(demos)) root.styleSheets.Add(demos);
        }

        private static Button Button(string label, Action action)
        {
            var button = new Button(action) { text = label };
            button.AddToClassList("sugar-button");
            return button;
        }

        private static Graph LoadDemo(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<Graph>(path) == null
                || (path == DialoguePath && AssetDatabase.LoadAssetAtPath<TextAsset>(JsonPath) == null))
                CreateMissingDemos();
            return AssetDatabase.LoadAssetAtPath<Graph>(path);
        }

        [MenuItem("Tools/SugarNode/Create Missing Demo Assets")]
        public static void CreateMissingDemos()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            if (AssetDatabase.LoadAssetAtPath<Graph>(DialoguePath) == null) SaveDemo(BuildDialogue(), DialoguePath);
            if (AssetDatabase.LoadAssetAtPath<Graph>(ValuesPath) == null) SaveDemo(BuildValues(), ValuesPath);
            if (AssetDatabase.LoadAssetAtPath<Graph>(StressPath) == null) SaveDemo(BuildStress(), StressPath);
            if (AssetDatabase.LoadAssetAtPath<Graph>(ListPath) == null) SaveDemo(BuildList(), ListPath);
            if (!File.Exists(JsonPath))
            {
                var registry = GraphTypeRegistry.Discover();
                var graph = AssetDatabase.LoadAssetAtPath<Graph>(DialoguePath);
                var json = GraphJson.Write(GraphDataConverter.Capture(graph, registry), registry);
                File.WriteAllText(JsonPath, json, new UTF8Encoding(false));
                AssetDatabase.ImportAsset(JsonPath);
            }
        }

        internal static SugarDemoGraph BuildDialogue()
        {
            var graph = CreateInstance<SugarDemoGraph>();
            graph.name = "Lantern Gate";
            var start = Line(graph, "At the gate", "Keeper", "The market is closing. Where will you go?", 30, 185);
            var choice = Add<DialogueChoiceNode>(graph, "Choose your route", 315, 175);
            choice.prompt = "Pick a route through the old district.";
            choice.choices.Add(new OutputPort("Market square"));
            choice.choices.Add(new OutputPort("Harbor steps"));
            choice.choices.Add(new OutputPort("Quiet lane"));
            var market = Line(graph, "Market square", "Merchant", "A last lantern for the road?", 640, 25);
            var harbor = Line(graph, "Harbor steps", "Ferryman", "The river is calm tonight.", 640, 185);
            var lane = Line(graph, "Quiet lane", "Keeper", "You find a letter under the arch.", 640, 345);
            Connect(graph, start.next, choice.previous);
            Connect(graph, choice.choices[0], market.previous);
            Connect(graph, choice.choices[1], harbor.previous);
            Connect(graph, choice.choices[2], lane.previous);
            return graph;
        }

        internal static SugarDemoGraph BuildValues()
        {
            var graph = CreateInstance<SugarDemoGraph>();
            graph.name = "Typed Calculation";
            var first = Number(graph, "Base reward", 3, NumberOperation.Constant, 25, 40);
            var second = Number(graph, "Bonus", 4, NumberOperation.Constant, 25, 205);
            var factor = Number(graph, "Multiplier", 10, NumberOperation.Constant, 320, 315);
            var sum = Number(graph, "Subtotal", 0, NumberOperation.Add, 320, 122);
            var final = Number(graph, "Result", 0, NumberOperation.Multiply, 615, 160);
            Connect(graph, first.result, sum.a);
            Connect(graph, second.result, sum.b);
            Connect(graph, sum.result, final.a);
            Connect(graph, factor.result, final.b);
            return graph;
        }

        private static SugarDemoGraph BuildStress()
        {
            var graph = CreateInstance<SugarDemoGraph>();
            graph.name = "Sixty Node Canvas";
            var grid = new NumberNode[6, 10];
            for (var row = 0; row < 6; row++)
            for (var col = 0; col < 10; col++)
            {
                grid[row, col] = Number(graph, $"Lane {row + 1} · Stage {col + 1}", row + 1,
                    col == 0 ? NumberOperation.Constant : NumberOperation.Add, 20 + col * 285, 40 + row * 165);
            }
            for (var row = 0; row < 6; row++)
            for (var col = 1; col < 10; col++)
            {
                Connect(graph, grid[row, col - 1].result, grid[row, col].a);
                if (row > 0 && col % 2 == 0) Connect(graph, grid[row - 1, col - 1].result, grid[row, col].b);
            }
            return graph;
        }

        private static SugarDemoGraph BuildList()
        {
            var graph = CreateInstance<SugarDemoGraph>();
            graph.name = "Dynamic Number List";
            var first = Number(graph, "Base score", 5, NumberOperation.Constant, 25, 45);
            var second = Number(graph, "Bonus score", 7, NumberOperation.Constant, 25, 235);
            var sum = Add<SumListNode>(graph, "Weighted score", 360, 115);
            sum.values.Add(new InputPort<float>("Base"));
            sum.values.Add(new InputPort<float>("Bonus"));
            sum.values.Add(new InputPort<float>("Fallback", 3));
            Connect(graph, first.result, sum.values[0]);
            Connect(graph, second.result, sum.values[1]);
            return graph;
        }

        private static object EvaluateList(Graph graph)
        {
            graph.TryBuildAllRuntimeCache();
            return graph.Nodes.OfType<SumListNode>().Single().result.GetValue();
        }

        private static DialogueLineNode Line(Graph graph, string name, string speaker, string text, float x, float y)
        {
            var node = Add<DialogueLineNode>(graph, name, x, y);
            node.speaker = speaker;
            node.line = text;
            return node;
        }

        private static NumberNode Number(Graph graph, string name, float value, NumberOperation operation, float x, float y)
        {
            var node = Add<NumberNode>(graph, name, x, y);
            node.constant = value;
            node.operation = operation;
            return node;
        }

        private static T Add<T>(Graph graph, string name, float x, float y) where T : Node
        {
            var node = CreateInstance<T>();
            node.name = name;
            node.gridPos = new Vector2(x, y);
            graph.AddNode(node);
            return node;
        }

        private static void Connect(Graph graph, OutputPort source, InputPort target)
        {
            graph.TryBuildAllRuntimeCache();
            if (!graph.ConnectPort(source, target))
                throw new InvalidOperationException($"Demo cannot connect {source.PortName} to {target.PortName}.");
        }

        private static void SaveDemo(Graph graph, string path)
        {
            AssetDatabase.CreateAsset(graph, path);
            foreach (var node in graph.Nodes) AssetDatabase.AddObjectToAsset(node, graph);
            GraphEditing.SaveAsset(graph);
        }
    }

    internal sealed class DialoguePreview : EditorWindow
    {
        [SerializeField] private Graph graph;
        private Node current;

        internal static void Show(Graph graph)
        {
            var window = GetWindow<DialoguePreview>("Dialogue Preview");
            window.minSize = new Vector2(375, 245);
            window.graph = graph;
            window.Restart();
            window.Show();
        }

        public void CreateGUI() => Restart();

        private void Restart()
        {
            if (graph == null) return;
            graph.TryBuildAllRuntimeCache();
            current = graph.Nodes.OfType<DialogueLineNode>().FirstOrDefault();
            Draw();
        }

        private void Draw()
        {
            var root = rootVisualElement;
            root.Clear();
            DemoWorkspace.ApplyStyle(root);
            root.AddToClassList("sugar-demo");
            root.Add(NodeInspectorElement.Text(graph.name, "sugar-overline"));
            if (current is DialogueLineNode line)
            {
                root.Add(NodeInspectorElement.Text(line.speaker, "sugar-section-title"));
                root.Add(NodeInspectorElement.Text(line.line, "sugar-empty-copy"));
                if (line.next.Connection != null) root.Add(MakeButton("Continue", () => Follow(line.next)));
                else root.Add(NodeInspectorElement.Text("End of this route.", "sugar-muted"));
            }
            else if (current is DialogueChoiceNode choice)
            {
                root.Add(NodeInspectorElement.Text(choice.prompt, "sugar-empty-copy"));
                foreach (var port in choice.choices)
                {
                    var button = MakeButton(port.PortName, () => Follow(port));
                    button.SetEnabled(port.Connection != null);
                    root.Add(button);
                }
            }
            root.Add(MakeButton("Restart", Restart));
        }

        private void Follow(OutputPort port)
        {
            current = port.Connection?.Node;
            Draw();
        }

        private static Button MakeButton(string label, Action action)
        {
            var view = new Button(action) { text = label };
            view.AddToClassList("sugar-button");
            return view;
        }
    }
}
