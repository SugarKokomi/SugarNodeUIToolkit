using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using static SugarNode.Editor.EditorText;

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
            ?? new Color(0.54f, 0.56f, 0.59f);

        internal IEnumerable<Type> GetAllowedNodeTypes(Graph graph, bool forCreation = false)
        {
            Func<Type, bool> allowed = forCreation ? graph.CanAdd : graph.Allows;
            return TypeCache.GetTypesDerivedFrom<Node>().Where(allowed);
        }

        internal List<SearchTreeEntry> BuildNodeSearchTree(IEnumerable<Type> types)
        {
            var entries = new List<SearchTreeEntry> { new SearchTreeGroupEntry(new GUIContent(Tr("Create node")), 0) };
            var previous = Array.Empty<string>();
            var ordered = types.Select(type => (Type: type, Path: GetNodeCreateMenu(type)))
                .OrderBy(entry => entry.Path, StringComparer.OrdinalIgnoreCase);
            foreach (var entry in ordered)
            {
                var path = entry.Path.Split('/');
                var groupCount = path.Length - 1;
                var shared = 0;
                while (shared < groupCount && shared < previous.Length - 1
                    && string.Equals(previous[shared], path[shared], StringComparison.OrdinalIgnoreCase))
                    shared++;

                for (var i = shared; i < groupCount; i++)
                    entries.Add(new SearchTreeGroupEntry(new GUIContent(path[i]), i + 1));

                entries.Add(new SearchTreeEntry(new GUIContent(path[groupCount])) { level = path.Length, userData = entry.Type });
                previous = path;
            }
            return entries;
        }

        internal IEnumerable<(Type Type, string MenuName, string FileName)> GetGraphCreateMenus()
        {
            var entries = TypeCache.GetTypesDerivedFrom<Graph>()
                .Where(type => !type.IsAbstract && !type.ContainsGenericParameters)
                .Select(type =>
                {
                    var attribute = type.GetCustomAttribute<CreateAssetMenuAttribute>();
                    var menuName = string.IsNullOrWhiteSpace(attribute?.menuName) ? type.Name : attribute.menuName;
                    var fileName = string.IsNullOrWhiteSpace(attribute?.fileName) ? type.Name : attribute.fileName;
                    return (Type: type, MenuName: menuName, FileName: fileName, Order: attribute?.order ?? 0);
                });
            return entries.OrderBy(entry => entry.Order)
                .ThenBy(entry => entry.MenuName, StringComparer.OrdinalIgnoreCase)
                .Select(entry => (entry.Type, entry.MenuName, entry.FileName));
        }

        internal IEnumerable<RequiredNodeAttribute> GetRequiredNodes(Type graphType)
            => graphType.GetCustomAttributes<RequiredNodeAttribute>(true);
    }
}
