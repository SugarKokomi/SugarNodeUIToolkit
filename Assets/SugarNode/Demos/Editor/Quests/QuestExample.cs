using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SugarNode.Editor.Demos
{
    internal sealed class QuestExample : EditorWindow
    {
        internal const string MainPath = DemoProject.Root + "/Quests/Harbor Permit.asset";
        internal const string LinkedPath = DemoProject.Root + "/Quests/Guard Clearance.asset";
        private const string Menu = DemoProject.Menu + "02 Quests/";

        [MenuItem(Menu + "Test badge conditions")]
        private static void Open() => GetWindow<QuestExample>("Harbor Quests");

        [MenuItem(Menu + "Edit permit graph")]
        private static void EditMain() => NodeEditorWindow.OpenGraph(AssetDatabase.LoadAssetAtPath<QuestGraph>(MainPath));

        [MenuItem(Menu + "Edit linked clearance")]
        private static void EditLinked() => NodeEditorWindow.OpenGraph(AssetDatabase.LoadAssetAtPath<QuestGraph>(LinkedPath));

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.paddingLeft = 12;
            root.style.paddingRight = 12;
            var badges = new SliderInt("Badges owned", 0, 4) { value = 2, showInputField = true };
            var evaluate = new Button { text = "Evaluate quest" };
            var trace = new ScrollView();
            trace.style.flexGrow = 1;
            root.Add(badges);
            root.Add(evaluate);
            root.Add(trace);
            evaluate.clicked += Run;
            Run();

            void Run()
            {
                trace.Clear();
                var graph = AssetDatabase.LoadAssetAtPath<QuestGraph>(MainPath);
                var lines = new List<string>();
                try
                {
                    var success = graph.Evaluate(badges.value, lines);
                    trace.Add(new HelpBox(success ? "Permit granted" : "Permit denied",
                        success ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning));
                    foreach (var line in lines) trace.Add(new Label(line));
                }
                catch (Exception error) { trace.Add(new HelpBox(error.Message, HelpBoxMessageType.Error)); }
            }
        }

        internal static void CreateAssets()
        {
            var clearance = AssetDatabase.LoadAssetAtPath<QuestGraph>(LinkedPath);
            if (clearance == null)
            {
                clearance = ScriptableObject.CreateInstance<QuestGraph>();
                clearance.name = "Guard Clearance";
                var start = DemoProject.Add<QuestStartNode>(clearance, "Start clearance", 20, 175);
                var gate = MakeGate(clearance, "Guard clearance", 3, "Security check passed");
                var pass = MakeResult(clearance, "Clearance granted", true, 715, 60);
                var fail = MakeResult(clearance, "Clearance requires three badges", false, 715, 305);
                DemoProject.Connect(clearance, start.next, gate.previous);
                DemoProject.Connect(clearance, gate.rules[0].next, pass.previous);
                DemoProject.Connect(clearance, gate.fallback, fail.previous);
                GraphEditing.SaveNewAsset(clearance, LinkedPath);
            }

            if (AssetDatabase.LoadAssetAtPath<QuestGraph>(MainPath) != null) return;
            var permit = ScriptableObject.CreateInstance<QuestGraph>();
            permit.name = "Harbor Permit";
            var entry = DemoProject.Add<QuestStartNode>(permit, "Request permit", 20, 175);
            var condition = MakeGate(permit, "Permit requirements", 2, "Can apply for a harbor permit");
            condition.rules.Insert(0, new QuestConditionNode.Rule
            {
                description = "Trusted visitor: clearance waived", minimumBadges = 4,
                next = new OutputPort("Trusted", capacity: 1)
            });
            var reference = DemoProject.Add<QuestReferenceNode>(permit, "Ask the guard", 710, 165);
            reference.quest = clearance;
            var granted = MakeResult(permit, "Harbor permit granted", true, 1015, 45);
            var denied = MakeResult(permit, "Harbor permit denied", false, 1015, 350);
            DemoProject.Connect(permit, entry.next, condition.previous);
            DemoProject.Connect(permit, condition.rules[0].next, granted.previous);
            DemoProject.Connect(permit, condition.rules[1].next, reference.previous);
            DemoProject.Connect(permit, condition.fallback, denied.previous);
            DemoProject.Connect(permit, reference.completed, granted.previous);
            DemoProject.Connect(permit, reference.blocked, denied.previous);
            GraphEditing.SaveNewAsset(permit, MainPath);
        }

        private static QuestConditionNode MakeGate(QuestGraph graph, string title, int badges, string description)
        {
            var node = DemoProject.Add<QuestConditionNode>(graph, title, 330, 165);
            node.rules.Add(new QuestConditionNode.Rule { description = description, minimumBadges = badges });
            return node;
        }

        private static QuestEndNode MakeResult(QuestGraph graph, string result, bool success, float x, float y)
        {
            var node = DemoProject.Add<QuestEndNode>(graph, success ? "Granted" : "Denied", x, y);
            node.success = success;
            node.result = result;
            return node;
        }
    }
}
