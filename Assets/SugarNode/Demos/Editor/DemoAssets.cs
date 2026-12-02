using System;
using System.IO;
using System.Linq;
using System.Text;
using SugarNode.Samples;
using UnityEditor;
using UnityEngine;

namespace SugarNode.Editor
{
    internal static class DemoAssets
    {
        internal const string Root = "Assets/SugarNode/Demos/Editor";
        internal const string Folder = Root + "/Graphs";
        internal const string DialoguePath = Folder + "/01 Lantern Gate.asset";
        internal const string ValuesPath = Folder + "/02 Typed Calculation.asset";
        internal const string StressPath = Folder + "/03 Sixty Node Canvas.asset";
        internal const string ListPath = Folder + "/04 Dynamic Number List.asset";
        internal const string NestedPath = Folder + "/05 Nested Choices.asset";
        internal const string NestedInputsPath = Folder + "/06 Nested Input Lists.asset";
        internal const string JsonPath = Folder + "/Lantern Gate.json";

        [MenuItem("Tools/SugarNode/Create Missing Demo Assets")]
        public static void CreateMissingDemos()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            if (AssetDatabase.LoadAssetAtPath<Graph>(DialoguePath) == null) SaveDemo(BuildDialogue(), DialoguePath);
            if (AssetDatabase.LoadAssetAtPath<Graph>(ValuesPath) == null) SaveDemo(BuildValues(), ValuesPath);
            if (AssetDatabase.LoadAssetAtPath<Graph>(StressPath) == null) SaveDemo(BuildStress(), StressPath);
            if (AssetDatabase.LoadAssetAtPath<Graph>(ListPath) == null) SaveDemo(BuildList(), ListPath);
            if (AssetDatabase.LoadAssetAtPath<Graph>(NestedPath) == null) SaveDemo(BuildNested(), NestedPath);
            if (AssetDatabase.LoadAssetAtPath<Graph>(NestedInputsPath) == null) SaveDemo(BuildNestedInputs(), NestedInputsPath);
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
            var graph = ScriptableObject.CreateInstance<SugarDemoGraph>();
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
            var graph = ScriptableObject.CreateInstance<SugarDemoGraph>();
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
            var graph = ScriptableObject.CreateInstance<SugarDemoGraph>();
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
            var graph = ScriptableObject.CreateInstance<SugarDemoGraph>();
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


        private static SugarDemoGraph BuildNested()
        {
            var graph = ScriptableObject.CreateInstance<SugarDemoGraph>();
            graph.name = "Nested Choices";
            var choices = Add<NestedChoiceNode>(graph, "Choose a route", 75, 110);
            var harbor = new NestedChoiceNode.Choice { text = "Harbor steps", next = new OutputPort("Harbor") };
            harbor.rules.Add(new NestedChoiceNode.Rule { condition = "Gate is closed", alternate = new OutputPort("Gate closed") });
            var market = new NestedChoiceNode.Choice { text = "Market square", next = new OutputPort("Market") };
            choices.choices.Add(harbor);
            choices.choices.Add(market);
            Connect(graph, harbor.next, Line(graph, "Harbor steps", "Ferryman", "The river is calm tonight.", 550, 40).previous);
            Connect(graph, harbor.rules[0].alternate, Line(graph, "Closed gate", "Keeper", "Try the market instead.", 550, 220).previous);
            Connect(graph, market.next, Line(graph, "Market square", "Merchant", "A last lantern for the road?", 550, 400).previous);
            return graph;
        }

        private static SugarDemoGraph BuildNestedInputs()
        {
            var graph = ScriptableObject.CreateInstance<SugarDemoGraph>();
            graph.name = "Nested Input Lists";
            var node = Add<NestedInputListNode>(graph, "Grouped ports", 340, 60);
            var first = new NestedInputListNode.MyClass { outputs = new OutputPort("A out") };
            first.inputs.Add(new InputPort("A1"));
            first.inputs.Add(new InputPort("A2"));
            var second = new NestedInputListNode.MyClass { outputs = new OutputPort("B out") };
            second.inputs.Add(new InputPort("B1"));
            node.entries.Add(first);
            node.entries.Add(second);

            Connect(graph, Line(graph, "Signal A1", "Source", "Connected to A1.", 25, 20).next, first.inputs[0]);
            Connect(graph, Line(graph, "Signal A2", "Source", "Connected to A2.", 25, 180).next, first.inputs[1]);
            Connect(graph, Line(graph, "Signal B1", "Source", "Connected to B1.", 25, 340).next, second.inputs[0]);
            Connect(graph, first.outputs, Line(graph, "Result A", "Target", "Connected to A out.", 820, 60).previous);
            Connect(graph, second.outputs, Line(graph, "Result B", "Target", "Connected to B out.", 820, 340).previous);
            return graph;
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
            var node = ScriptableObject.CreateInstance<T>();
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

}
