using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SugarNode.Editor.Demos
{
    internal sealed class DialogueExample : EditorWindow
    {
        internal const string AssetPath = DemoProject.Root + "/Dialogue/Harbor.json";
        private const string Menu = DemoProject.Menu + "01 Dialogue/";
        private DialogueGraph graph;
        private DialogueNode current;

        [MenuItem(Menu + "Edit JSON graph")]
        private static void Edit() => NodeEditorWindow.OpenJson(Path.GetFullPath(AssetPath));

        [MenuItem(Menu + "Play dialogue")]
        private static void Open()
        {
            var window = GetWindow<DialogueExample>("Harbor Dialogue");
            window.StartDialogue();
        }

        public void CreateGUI()
        {
            if (graph == null) StartDialogue();
            else ShowStep();
        }

        private void StartDialogue()
        {
            try
            {
                DemoProject.Destroy(graph);
                graph = LoadGraph();
                current = Next(graph.Nodes.OfType<DialogueStartNode>().Single().next);
                ShowStep();
            }
            catch (Exception error) { ShowError(error); }
        }

        internal static DialogueGraph LoadGraph()
        {
            var source = AssetDatabase.LoadAssetAtPath<TextAsset>(AssetPath);
            if (source == null) throw new FileNotFoundException("Missing dialogue graph.", AssetPath);
            var registry = GraphTypeRegistry.Discover();
            var store = new JsonGraphStore(registry, () => source.text);
            return (DialogueGraph)GraphDataConverter.Create(store.Load(), registry);
        }

        internal static DialogueNode Next(OutputPort port) => port.Connection?.Node as DialogueNode
            ?? throw new InvalidOperationException($"Connect the dialogue output '{port.PortName}' to the next step.");

        private void ShowStep()
        {
            if (current is DialogueEndNode) { Close(); return; }
            var root = rootVisualElement;
            root.Clear();
            root.style.paddingLeft = 20;
            root.style.paddingRight = 20;
            root.style.paddingTop = 20;
            switch (current)
            {
                case DialogueLineNode line:
                    root.Add(new Label(line.speaker) { style = { unityFontStyleAndWeight = FontStyle.Bold } });
                    root.Add(new Label(line.line) { style = { whiteSpace = WhiteSpace.Normal, marginBottom = 12 } });
                    AddChoice("Continue", line.next);
                    break;
                case DialogueChoiceNode choice:
                    root.Add(new Label(choice.question) { style = { whiteSpace = WhiteSpace.Normal, marginBottom = 12 } });
                    foreach (var option in choice.options) AddChoice(option.PortName, option);
                    break;
            }
        }

        private void AddChoice(string text, OutputPort output)
        {
            rootVisualElement.Add(new Button(() =>
            {
                try { current = Next(output); ShowStep(); }
                catch (Exception error) { ShowError(error); }
            }) { text = text });
        }

        private void ShowError(Exception error)
        {
            rootVisualElement.Clear();
            rootVisualElement.Add(new HelpBox(error.Message, HelpBoxMessageType.Error));
        }

        private void OnDisable()
        {
            DemoProject.Destroy(graph);
            graph = null;
            current = null;
        }

        internal static void CreateAsset()
        {
            if (File.Exists(AssetPath)) return;
            var graph = ScriptableObject.CreateInstance<DialogueGraph>();
            try
            {
                graph.name = "Harbor Dialogue";
                var start = DemoProject.Add<DialogueStartNode>(graph, "Start", 20, 225);
                var greeting = DemoProject.Add<DialogueLineNode>(graph, "At the pier", 305, 225);
                greeting.speaker = "Ferryman";
                greeting.line = "The last boat leaves soon.";
                var choice = DemoProject.Add<DialogueChoiceNode>(graph, "Choose a route", 600, 225);
                choice.question = "Will you take the ferry?";
                choice.options.Add(new DialogueOptionPort("Take the ferry"));
                choice.options.Add(new DialogueOptionPort("Follow the shore"));
                var ferry = DemoProject.Add<DialogueLineNode>(graph, "Ferry crossing", 920, 65);
                ferry.speaker = "Ferryman";
                ferry.line = "Watch for the lantern upriver.";
                var shore = DemoProject.Add<DialogueLineNode>(graph, "Shore path", 920, 385);
                shore.speaker = "Guard";
                shore.line = "The gate is open. This way.";
                var end = DemoProject.Add<DialogueEndNode>(graph, "End", 1220, 225);

                DemoProject.Connect(graph, start.next, greeting.previous);
                DemoProject.Connect(graph, greeting.next, choice.previous);
                DemoProject.Connect(graph, choice.options[0], ferry.previous);
                DemoProject.Connect(graph, choice.options[1], shore.previous);
                DemoProject.Connect(graph, ferry.next, end.previous);
                DemoProject.Connect(graph, shore.next, end.previous);
                var registry = GraphTypeRegistry.Discover();
                File.WriteAllText(AssetPath, GraphJson.Write(GraphDataConverter.Capture(graph, registry), registry));
                AssetDatabase.ImportAsset(AssetPath);
            }
            finally { DemoProject.Destroy(graph); }
        }
    }
}
