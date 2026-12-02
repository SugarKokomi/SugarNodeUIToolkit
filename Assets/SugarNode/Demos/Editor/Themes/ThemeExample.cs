using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SugarNode.Editor.Demos
{
    internal static class ThemeExample
    {
        internal const string StylePath = DemoProject.Root + "/Themes/NeonHarbor.uss";
        internal const string GraphPath = DemoProject.Root + "/Themes/Neon Harbor.asset";
        private const string Menu = DemoProject.Menu + "04 Theme/";

        [MenuItem(Menu + "Open Neon Harbor")]
        private static void OpenNeon() => Open(AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));

        [MenuItem(Menu + "Open Unity default")]
        private static void OpenDefault() => Open(null);

        private static void Open(StyleSheet style)
        {
            var graph = AssetDatabase.LoadAssetAtPath<ThemeGraph>(GraphPath);
            NodeEditorWindow.OpenGraph(graph)?.SetCustomStyle(style);
        }

        internal static void CreateAsset()
        {
            if (AssetDatabase.LoadAssetAtPath<ThemeGraph>(GraphPath) != null) return;
            var graph = ScriptableObject.CreateInstance<ThemeGraph>();
            graph.name = "Neon Harbor";
            var dock = DemoProject.Add<ThemeSignalNode>(graph, "Dock lantern", 30, 45);
            dock.level = 0.35f;
            var buoy = DemoProject.Add<ThemeSignalNode>(graph, "Channel beacon", 30, 270);
            buoy.level = 0.80f;
            var lights = DemoProject.Add<ThemeMixerNode>(graph, "Harbor lights", 430, 140);
            DemoProject.Connect(graph, dock.levelOut, lights.dock);
            DemoProject.Connect(graph, buoy.levelOut, lights.beacon);
            GraphEditing.SaveNewAsset(graph, GraphPath);
        }
    }
}
