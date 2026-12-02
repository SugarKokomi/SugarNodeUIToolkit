using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using static SugarNode.Editor.NodeInspectorElement;
using static SugarNode.Editor.EditorText;

namespace SugarNode.Editor
{
    internal enum NodeFieldPlacement { Sidebar, Inline, Hidden }

    /// <summary>
    /// 放在 SugarNode 编辑窗口中的可滚动节点检查器。
    /// <para>Scrollable node inspector used by the SugarNode graph editor.</para>
    /// </summary>
    public sealed class NodeInspectorElement : ScrollView
    {
        private NodeFieldEditor fields;

        public NodeInspectorElement() : base(ScrollViewMode.Vertical)
        {
            AddToClassList("sugar-inspector-scroll");
            horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        }

        internal void Show(Graph graph, Node node, Action<bool> onEdited)
        {
            fields?.Dispose();
            fields = null;
            Clear();

            if (node == null)
            {
                Add(Text(Tr("No node selected"), "sugar-section-title"));
                Add(Text(Tr("Select a node to edit its properties and dynamic ports."), "sugar-muted"));
                return;
            }

            Add(Text(ObjectNames.NicifyVariableName(node.GetType().Name), "sugar-overline"));
            var title = new TextField(Tr("Node name")) { value = node.name, isDelayed = true };
            title.RegisterValueChangedCallback(evt =>
            {
                if (string.IsNullOrWhiteSpace(evt.newValue)) { title.SetValueWithoutNotify(node.name); return; }
                GraphEditing.Edit(graph, Tr("Rename node"), () => node.name = evt.newValue.Trim(), node);
                onEdited(false);
            });
            Add(title);
            fields = new NodeFieldEditor(graph, node, false, onEdited);
            Add(fields);

            foreach (var port in node.Outputs.Where(port => port.ValueType != typeof(void)))
            {
                var output = Text($"{port.PortName}  ·  {port.ValueType.Name}", "sugar-muted");
                var preview = new Button(() =>
                {
                    try { output.text = $"{port.PortName}  ·  {port.GetValue() ?? Tr("Null")}"; }
                    catch (Exception error) { output.text = EditorText.ReportError(error); }
                }) { text = Tr("Evaluate") };
                var row = Row();
                output.style.flexGrow = 1;
                row.Add(output);
                row.Add(preview);
                Add(row);
            }
        }

        internal static VisualElement Row()
        {
            var row = new VisualElement();
            row.AddToClassList("sugar-row");
            return row;
        }

        internal static Label Text(string content, string style)
        {
            var label = new Label(content);
            label.AddToClassList(style);
            return label;
        }
    }

    internal sealed class NodeFieldEditor : VisualElement, IDisposable
    {
        private readonly Graph graph;
        private readonly Node node;
        private readonly bool inline;
        private readonly Action<bool> edited;
        private readonly SerializedObject serializedNode;
        private readonly Dictionary<string, Port> fieldPorts;
        private readonly Dictionary<string, PortList> fieldLists;
        private readonly Dictionary<string, VisualElement> portRows = new Dictionary<string, VisualElement>();
        private readonly HashSet<long> referenceAncestors = new HashSet<long>();
        private bool disposed;

        internal NodeFieldEditor(Graph graph, Node node, bool inline, Action<bool> edited)
        {
            this.graph = graph;
            this.node = node;
            this.inline = inline;
            this.edited = edited;
            fieldPorts = node.AllPorts.Where(port => port.FieldPath != null)
                .ToDictionary(port => port.FieldPath);
            fieldLists = node.PortLists.Where(list => list.FieldPath != null).ToDictionary(list => list.FieldPath);
            serializedNode = new SerializedObject(node);

            using var iterator = serializedNode.GetIterator();
            if (iterator.NextVisible(true))
            {
                do
                {
                    if (iterator.propertyPath != "m_Script") AddProperty(this, iterator.Copy());
                } while (iterator.NextVisible(false));
            }

            foreach (var list in node.PortLists.Where(list => list.FieldPath == null))
                AddLegacyList(list);

            this.TrackSerializedObjectValue(serializedNode, _ =>
            {
                if (disposed) return;
                EditorUtility.SetDirty(graph);
                edited(false);
            });
            RegisterCallback<DetachFromPanelEvent>(_ => Dispose());
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            this.Unbind();
            serializedNode.Dispose();
        }

        internal VisualElement GetVisiblePortRow(string id)
        {
            if (!portRows.TryGetValue(id, out var row)) return null;
            for (var parent = row.parent; parent != this; parent = parent.parent)
            {
                if (parent is Foldout group && !group.value) return null;
            }
            return row;
        }

        private void AddProperty(VisualElement parent, SerializedProperty property, string label = null)
        {
            label ??= property.displayName;
            if (fieldPorts.TryGetValue(property.propertyPath, out var port))
            {
                var row = new VisualElement();
                var titleRow = Row();
                titleRow.AddToClassList("sugar-field-port");
                row.Add(titleRow);
                var name = property.FindPropertyRelative("portName");
                if (name != null)
                {
                    var title = new TextField(label) { isDelayed = true, tooltip = port.PortName };
                    title.AddToClassList("sugar-port-field-name");
                    titleRow.Add(title);
                    title.BindProperty(name);
                }
                else titleRow.Add(Text(label, "sugar-port-field-name"));
                if (inline) portRows.Add(port.Guid, titleRow);
                if (property.FindPropertyRelative("defaultValue") is SerializedProperty value)
                    AddProperty(row, value, Tr("Default"));
                parent.Add(row);
                return;
            }

            if (fieldLists.TryGetValue(property.propertyPath, out var list))
            {
                var items = property.FindPropertyRelative("items");
                if (items != null) AddCollection(parent, items, ObjectNames.NicifyVariableName(list.Label));
                return;
            }

            if (property.isArray && property.propertyType != SerializedPropertyType.String)
            {
                AddCollection(parent, property, label);
                return;
            }

            if (property.propertyType == SerializedPropertyType.Generic || property.propertyType == SerializedPropertyType.ManagedReference)
            {
                var isReference = property.propertyType == SerializedPropertyType.ManagedReference;
                if (isReference && property.managedReferenceValue == null)
                {
                    parent.Add(Text(string.Format(Tr("{0} · Empty reference"), label), "sugar-muted"));
                    return;
                }

                var referenceId = isReference ? property.managedReferenceId : 0;
                if (isReference && !referenceAncestors.Add(referenceId))
                {
                    parent.Add(Text(string.Format(Tr("{0} · Reference to a parent"), label), "sugar-muted"));
                    return;
                }

                var group = new Foldout { text = label, value = property.isExpanded };
                group.RegisterValueChangedCallback(evt => { if (evt.target == group) property.isExpanded = evt.newValue; });
                using var child = property.Copy();
                using var end = property.GetEndProperty();
                if (child.NextVisible(true))
                {
                    do
                    {
                        if (SerializedProperty.EqualContents(child, end) || child.depth <= property.depth) break;
                        AddProperty(group, child.Copy());
                    } while (child.NextVisible(false));
                }
                if (isReference) referenceAncestors.Remove(referenceId);
                parent.Add(group);
                return;
            }

            IBindable control = inline ? NativeField(property, label) : new PropertyField(property, label);
            if (control == null)
            {
                parent.Add(Text(string.Format(Tr("{0} · Edit in Inspector"), label), "sugar-muted"));
                return;
            }
            parent.Add((VisualElement)control);
            control.BindProperty(property);
        }

        private BindableElement NativeField(SerializedProperty property, string label)
        {
            switch (property.propertyType)
            {
                case SerializedPropertyType.Boolean: return new Toggle(label);
                case SerializedPropertyType.Integer:
                    return property.type == "long" || property.type == "ulong" ? new LongField(label) : new IntegerField(label);
                case SerializedPropertyType.Float:
                    return property.type == "double" ? new DoubleField(label) : new FloatField(label);
                case SerializedPropertyType.String: return new TextField(label) { isDelayed = true };
                case SerializedPropertyType.Color: return new ColorField(label);
                case SerializedPropertyType.Vector2: return new Vector2Field(label);
                case SerializedPropertyType.Vector3: return new Vector3Field(label);
                case SerializedPropertyType.Vector4: return new Vector4Field(label);
                case SerializedPropertyType.Vector2Int: return new Vector2IntField(label);
                case SerializedPropertyType.Vector3Int: return new Vector3IntField(label);
                case SerializedPropertyType.Rect: return new RectField(label);
                case SerializedPropertyType.RectInt: return new RectIntField(label);
                case SerializedPropertyType.Bounds: return new BoundsField(label);
                case SerializedPropertyType.BoundsInt: return new BoundsIntField(label);
                case SerializedPropertyType.AnimationCurve: return new CurveField(label);
                case SerializedPropertyType.Gradient: return new GradientField(label);
                case SerializedPropertyType.Enum:
                    if (NodeFields.GetValue(node, property.propertyPath) is Enum value)
                        return value.GetType().IsDefined(typeof(FlagsAttribute), false) ? new EnumFlagsField(label, value) : new EnumField(label, value);
                    return null;
                case SerializedPropertyType.ObjectReference:
                    return new ObjectField(label) { allowSceneObjects = false, objectType = NodeFields.GetDeclaredType(node, property.propertyPath) };
                default: return null;
            }
        }

        private void AddCollection(VisualElement parent, SerializedProperty property, string label)
        {
            var path = property.propertyPath;
            var card = new VisualElement();
            card.AddToClassList("sugar-port-list");
            var title = Row();
            var add = new Button(() => Change(CollectionChange.Add)) { text = Tr("+ Add") };
            var heading = Text($"{label}  ·  {property.arraySize}", "sugar-section-title");
            heading.style.flexGrow = 1;
            title.Add(heading);
            title.Add(add);
            card.Add(title);

            var rows = new VisualElement();
            for (var i = 0; i < property.arraySize; i++)
            {
                var row = new VisualElement();
                row.AddToClassList("sugar-port-row");
                AddCollectionControls(row, rows, i, property.arraySize, Change, true);
                AddProperty(row, property.GetArrayElementAtIndex(i), string.Format(Tr("Item {0}"), i + 1));
                rows.Add(row);
            }
            card.Add(rows);
            parent.Add(card);

            void Change(CollectionChange change, int index = -1, int target = -1)
            {
                GraphEditing.EditCollection(graph, node, path, change, index, target);
                edited(true);
            }
        }

        private void AddLegacyList(PortList list)
        {
            var card = new VisualElement();
            card.AddToClassList("sugar-port-list");
            card.Add(Text(ObjectNames.NicifyVariableName(list.Label), "sugar-section-title"));
            card.Add(new Button(() => Change(CollectionChange.Add, -1, -1)) { text = Tr("+ Add") });
            var rows = new VisualElement();
            for (var i = 0; i < list.Count; i++)
            {
                var index = i;
                var port = list.Get(i);
                var row = new VisualElement();
                row.AddToClassList("sugar-port-row");
                AddCollectionControls(row, rows, i, list.Count, Change, false);
                var name = new TextField { value = port.PortName, isDelayed = true };
                name.RegisterValueChangedCallback(evt =>
                    EditLegacy(Tr("Rename port"), () => graph.RenameListPort(node, list, index, evt.newValue)));
                row.Add(name);
                rows.Add(row);
            }
            card.Add(rows);
            Add(card);

            void Change(CollectionChange change, int index, int target)
            {
                switch (change)
                {
                    case CollectionChange.Add:
                        EditLegacy(Tr("Add port"), () => graph.AddListPort(node, list, string.Format(Tr("Port {0}"), list.Count + 1)));
                        break;
                    case CollectionChange.Remove:
                        EditLegacy(Tr("Remove port"), () => graph.RemoveListPort(node, list, index));
                        break;
                    case CollectionChange.Move:
                        EditLegacy(Tr("Reorder port"), () => graph.MoveListPort(node, list, index, target));
                        break;
                }
            }

            void EditLegacy(string label, Action change)
            {
                GraphEditing.Edit(graph, label, change, node);
                edited(true);
            }
        }

        private static void AddCollectionControls(VisualElement row, VisualElement rows, int index, int count,
            Action<CollectionChange, int, int> change, bool canDuplicate)
        {
            var controls = Row();
            var grip = Text("::", "sugar-grip");
            grip.tooltip = Tr("Drag to reorder");
            controls.Add(grip);
            controls.Add(new VisualElement { style = { flexGrow = 1 } });
            SmallButton("↑", Tr("Move up"), index > 0, () => change(CollectionChange.Move, index, index - 1));
            SmallButton("↓", Tr("Move down"), index + 1 < count, () => change(CollectionChange.Move, index, index + 1));
            if (canDuplicate) SmallButton("＋", Tr("Duplicate item"), true, () => change(CollectionChange.Duplicate, index, -1));
            SmallButton("×", Tr("Remove item"), true, () => change(CollectionChange.Remove, index, -1));
            row.Add(controls);

            var target = index;
            grip.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                target = index;
                grip.CapturePointer(evt.pointerId);
                row.AddToClassList("sugar-drag-source");
                evt.StopImmediatePropagation();
            });
            grip.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!grip.HasPointerCapture(evt.pointerId)) return;
                target = 0;
                for (var i = 0; i < rows.childCount; i++)
                {
                    rows[i].RemoveFromClassList("sugar-drag-target");
                    if (evt.position.y >= rows[i].worldBound.center.y) target = i;
                }
                rows[target].AddToClassList("sugar-drag-target");
                evt.StopImmediatePropagation();
            });
            grip.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!grip.HasPointerCapture(evt.pointerId)) return;
                var destination = target;
                grip.ReleasePointer(evt.pointerId);
                if (index != destination) change(CollectionChange.Move, index, destination);
                evt.StopImmediatePropagation();
            });
            grip.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                row.RemoveFromClassList("sugar-drag-source");
                foreach (var child in rows.Children()) child.RemoveFromClassList("sugar-drag-target");
            });

            void SmallButton(string content, string tooltip, bool enabled, Action action)
            {
                var button = new Button(action) { text = content, tooltip = tooltip };
                button.AddToClassList("sugar-icon-button");
                button.SetEnabled(enabled);
                controls.Add(button);
            }
        }
    }
}
