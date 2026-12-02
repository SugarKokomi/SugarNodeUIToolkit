using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SugarNode.Editor.Demos
{
    internal static class DemoProject
    {
        internal const string Root = "Assets/SugarNode/Demos/Editor";
        internal const string Menu = "Tools/SugarNode/Examples/";

        internal static T Add<T>(Graph graph, string title, float x, float y) where T : Node
        {
            var node = ScriptableObject.CreateInstance<T>();
            node.name = title;
            node.gridPos = new Vector2(x, y);
            graph.AddNode(node);
            return node;
        }

        internal static void Connect(Graph graph, OutputPort output, InputPort input)
        {
            graph.TryClearAllRuntimeCache();
            graph.TryBuildAllRuntimeCache();
            if (!graph.ConnectPort(output, input))
                throw new InvalidOperationException($"Could not connect {output.PortName} to {input.PortName}.");
        }

        internal static void Destroy(Graph graph)
        {
            if (graph == null) return;
            foreach (var node in graph.Nodes) Object.DestroyImmediate(node);
            Object.DestroyImmediate(graph);
        }

        public static void CreateAssets()
        {
            DialogueExample.CreateAsset();
            QuestExample.CreateAssets();
            BehaviorExample.CreateAsset();
            ThemeExample.CreateAsset();
            AssetDatabase.SaveAssets();
        }
    }
}
