using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SugarNode.Editor
{
    internal static class GraphEditorStyle
    {
        internal static void ApplyDefaults(VisualElement root)
        {
            root.AddToClassList("sugar-workspace");
            root.EnableInClassList("sugar-light", !EditorGUIUtility.isProSkin);
            var style = Resources.Load<StyleSheet>("NodeEditorWindow_StyleSheet");
            if (style != null && !root.styleSheets.Contains(style)) root.styleSheets.Add(style);
        }
    }
}
