using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;

namespace SugarNode.Editor
{
    internal sealed class NodeAttributeHandler
    {
        internal static NodeAttributeHandler Instance { get; } = new NodeAttributeHandler();

        internal string GetNodeCreateMenu(Type nodeType)
        {
            var path = nodeType.GetCustomAttribute<CreateMenuAttribute>(false)?.menuPath;
            var parts = (path ?? string.Empty).Split('/').Select(part => part.Trim()).Where(part => part.Length > 0);
            var normalized = string.Join("/", parts);
            return normalized.Length == 0 ? nodeType.Name : normalized;
        }

        internal string GetNodeDefaultName(Type nodeType)
        {
            var name = nodeType.GetCustomAttribute<NodeDefaultNameAttribute>(true)?.name;
            return string.IsNullOrWhiteSpace(name) ? nodeType.Name : name.Trim();
        }

        internal float GetNodeWidth(Type nodeType)
        {
            var width = nodeType.GetCustomAttribute<NodeWidthAttribute>(true)?.width ?? 224;
            return width > 0 && !float.IsInfinity(width) ? width : 224;
        }

        internal Color GetNodeColor(Type nodeType) => nodeType.GetCustomAttribute<NodeColorAttribute>(true)?.color
            ?? new Color(0.48f, 0.71f, 1f);

        internal IEnumerable<Type> GetAllowedNodeTypes(Graph graph) => TypeCache.GetTypesDerivedFrom<Node>().Where(graph.Allows);

        internal List<SearchTreeEntry> BuildNodeSearchTree(IEnumerable<Type> types)
        {
            var entries = new List<SearchTreeEntry> { new SearchTreeGroupEntry(new GUIContent(L10n.Tr("Create node")), 0) };
            var previous = Array.Empty<string>();
            foreach (var type in types.OrderBy(GetNodeCreateMenu, StringComparer.OrdinalIgnoreCase))
            {
                var path = GetNodeCreateMenu(type).Split('/');
                var groupCount = path.Length - 1;
                var shared = 0;
                while (shared < groupCount && shared < previous.Length - 1
                    && string.Equals(previous[shared], path[shared], StringComparison.OrdinalIgnoreCase))
                    shared++;

                for (var i = shared; i < groupCount; i++)
                    entries.Add(new SearchTreeGroupEntry(new GUIContent(path[i]), i + 1));

                entries.Add(new SearchTreeEntry(new GUIContent(path[groupCount])) { level = path.Length, userData = type });
                previous = path;
            }
            return entries;
        }

        internal IEnumerable<Type> GetAllGraphTypes() => TypeCache.GetTypesDerivedFrom<Graph>()
            .Where(type => !type.IsAbstract && !type.ContainsGenericParameters)
            .OrderBy(type => GetGraphCreateMenu(type).order)
            .ThenBy(type => GetGraphCreateMenu(type).menuName, StringComparer.OrdinalIgnoreCase);

        internal CreateAssetMenuAttribute GetGraphCreateMenu(Type graphType)
        {
            var attribute = graphType.GetCustomAttribute<CreateAssetMenuAttribute>();
            return new CreateAssetMenuAttribute
            {
                menuName = string.IsNullOrWhiteSpace(attribute?.menuName) ? graphType.Name : attribute.menuName,
                fileName = string.IsNullOrWhiteSpace(attribute?.fileName) ? graphType.Name : attribute.fileName,
                order = attribute?.order ?? 0
            };
        }

        internal IEnumerable<RequiredNodeAttribute> GetRequiredNodes(Type graphType)
            => graphType.GetCustomAttributes<RequiredNodeAttribute>(true);
    }
}
