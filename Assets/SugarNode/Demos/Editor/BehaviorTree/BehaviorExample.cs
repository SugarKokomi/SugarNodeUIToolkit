using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SugarNode.Editor.Demos
{
    internal sealed class BehaviorExample : EditorWindow
    {
        internal const string AssetPath = DemoProject.Root + "/BehaviorTree/Probability Tree.asset";
        private const string Menu = DemoProject.Menu + "03 Behavior Tree/";
        private NodeGridElement canvas;
        private BehaviorRunner runner;
        private Label status;
        private Button toggle;
        private bool running;

        [MenuItem(Menu + "Run visual debugger")]
        private static void Open()
        {
            var window = GetWindow<BehaviorExample>("Behavior Tree Debugger");
            window.minSize = new Vector2(650, 400);
        }

        [MenuItem(Menu + "Edit behavior tree")]
        private static void Edit() => NodeEditorWindow.OpenGraph(AssetDatabase.LoadAssetAtPath<BehaviorGraph>(AssetPath));

        public void CreateGUI()
        {
            var root = rootVisualElement;
            GraphEditorStyle.ApplyDefaults(root);
            var toolbar = new VisualElement { style = { flexDirection = FlexDirection.Row, paddingLeft = 6, paddingTop = 4 } };
            toggle = new Button(Toggle) { text = "Start" };
            toggle.AddToClassList("sugar-button");
            toolbar.Add(toggle);
            var frame = new Button(() => canvas.FrameAll()) { text = "Frame all" };
            frame.AddToClassList("sugar-button");
            toolbar.Add(frame);
            status = new Label { style = { marginLeft = 8, alignSelf = Align.Center } };
            toolbar.Add(status);
            root.Add(toolbar);
            canvas = new NodeGridElement();
            root.Add(canvas);
            try
            {
                var graph = AssetDatabase.LoadAssetAtPath<BehaviorGraph>(AssetPath);
                runner = new BehaviorRunner(graph, () => UnityEngine.Random.value, number => Debug.Log(number));
                canvas.Observe(runner.DebugSession);
                Toggle();
            }
            catch (Exception error)
            {
                toggle.SetEnabled(false);
                root.Add(new HelpBox(error.Message, HelpBoxMessageType.Error));
            }
        }

        private void Toggle()
        {
            running = !running;
            if (running)
            {
                runner.Start(EditorApplication.timeSinceStartup);
                EditorApplication.update += UpdateTree;
            }
            else
            {
                EditorApplication.update -= UpdateTree;
                runner.Pause();
            }
            RefreshStatus();
        }

        private void UpdateTree()
        {
            if (runner.Tick(EditorApplication.timeSinceStartup)) RefreshStatus();
        }

        private void RefreshStatus()
        {
            toggle.text = running ? "Pause" : "Start";
            status.text = $"{runner.Status}   |   Success {runner.Successes}   Failure {runner.Failures}";
        }

        private void OnDisable()
        {
            EditorApplication.update -= UpdateTree;
            running = false;
            canvas?.Observe(null);
        }

        internal static void CreateAsset()
        {
            if (AssetDatabase.LoadAssetAtPath<BehaviorGraph>(AssetPath) != null) return;
            var graph = ScriptableObject.CreateInstance<BehaviorGraph>();
            graph.name = "Probability Tree";
            var chance = DemoProject.Add<BehaviorChanceNode>(graph, "Roll once per second", 35, 220);
            var success = DemoProject.Add<BehaviorLogNode>(graph, "Print 1", 430, 95);
            success.number = 1;
            success.succeeds = true;
            var failure = DemoProject.Add<BehaviorLogNode>(graph, "Print 0", 430, 350);
            failure.number = 0;
            DemoProject.Connect(graph, chance.success, success.previous);
            DemoProject.Connect(graph, chance.failure, failure.previous);
            GraphEditing.SaveNewAsset(graph, AssetPath);
        }
    }
}
