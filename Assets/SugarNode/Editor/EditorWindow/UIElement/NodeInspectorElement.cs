using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace SugarNode.Editor
{
    public sealed class NodeInspectorElement : ScrollView
    {
        private Graph model;
        private Node node;
        private SerializedObject serializedNode;
        private string fieldSnapshot;
        private Action<bool> edited;

        public NodeInspectorElement() : base(ScrollViewMode.Vertical)
        {
            AddToClassList("sugar-inspector-scroll");
            horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        }

        internal void Show(Graph graph, Node selection, Action<bool> onEdited)
        {
            Clear();
            serializedNode?.Dispose();
            serializedNode = null;
            model = graph;
            node = selection;
            edited = onEdited;

            if (node == null)
            {
                Add(Text("No node selected", "sugar-section-title"));
                Add(Text("Select a node to edit its properties and dynamic ports.", "sugar-muted"));
                return;
            }

            Add(Text(ObjectNames.NicifyVariableName(node.GetType().Name), "sugar-overline"));
            var title = new TextField("Node name") { value = node.name, isDelayed = true };
            title.RegisterValueChangedCallback(evt =>
            {
                if (string.IsNullOrWhiteSpace(evt.newValue)) { title.SetValueWithoutNotify(node.name); return; }
                GraphEditing.Edit(model, "Rename node", () => node.name = evt.newValue.Trim(), node);
                edited(false);
            });
            Add(title);
            serializedNode = new SerializedObject(node);
            fieldSnapshot = EditorJsonUtility.ToJson(node);
            ShowProperties();
            ShowInputDefaults();
            foreach (var list in node.PortLists)
                ShowPortList(list);
            ShowOutputs();
        }

        private void ShowProperties()
        {
            var iterator = serializedNode.GetIterator();
            var enterChildren = true;
            var fields = new VisualElement();
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (iterator.propertyPath == "m_Script") continue;
                var field = FindField(node.GetType(), iterator.name);
                if (field != null && (typeof(Port).IsAssignableFrom(field.FieldType)
                    || typeof(PortList).IsAssignableFrom(field.FieldType)))
                    continue;

                AddProperty(fields, iterator.Copy());
            }

            if (fields.childCount == 0) return;
            Add(Text("Properties", "sugar-section-title"));
            Add(fields);
        }

        private void ShowPortList(PortList list)
        {
            var card = new VisualElement();
            card.AddToClassList("sugar-port-list");
            var header = new VisualElement();
            header.AddToClassList("sugar-row");
            header.Add(Text($"{list.Label}  ·  {list.Count}", "sugar-section-title"));
            header.Add(new VisualElement { style = { flexGrow = 1 } });
            header.Add(new Button(() => EditPorts("Add port", () => model.AddListPort(node, list, $"Port {list.Count + 1}")))
                { text = "+ Add", tooltip = "Create a new list port" });
            card.Add(header);
            if (list.Count == 0) card.Add(Text("Add a port to create another connection point.", "sugar-muted"));

            var rows = new VisualElement();
            var listProperty = FindPortListProperty(list);
            for (var i = 0; i < list.Count; i++)
            {
                var index = i;
                var port = list.Get(i);
                var row = new VisualElement();
                row.AddToClassList("sugar-port-row");
                var controls = new VisualElement();
                controls.AddToClassList("sugar-row");
                var grip = Text("::", "sugar-grip");
                grip.tooltip = "Drag to reorder";
                controls.Add(grip);
                ConfigureGrip(grip, row, rows, list, index);

                var label = new TextField { isDelayed = true, value = port.PortName };
                label.AddToClassList("sugar-port-name");
                label.tooltip = "Port label";
                label.RegisterValueChangedCallback(evt =>
                {
                    if (string.IsNullOrWhiteSpace(evt.newValue)) { label.SetValueWithoutNotify(port.PortName); return; }
                    EditPorts("Rename port", () => model.RenameListPort(node, list, index, evt.newValue));
                });
                controls.Add(label);
                controls.Add(SmallButton("↑", "Move up", i > 0, () => EditPorts("Reorder ports", () => model.MoveListPort(node, list, index, index - 1))));
                controls.Add(SmallButton("↓", "Move down", i + 1 < list.Count, () => EditPorts("Reorder ports", () => model.MoveListPort(node, list, index, index + 1))));
                controls.Add(SmallButton("×", "Remove port and its connections", true, () => EditPorts("Remove port", () => model.RemoveListPort(node, list, index))));
                row.Add(controls);

                var value = listProperty != null && i < listProperty.arraySize
                    ? listProperty.GetArrayElementAtIndex(i).FindPropertyRelative("defaultValue") : null;
                if (value != null) AddProperty(row, value, "Default");
                rows.Add(row);
            }

            card.Add(rows);
            Add(card);
        }

        private void ShowInputDefaults()
        {
            var fields = new VisualElement();
            for (var type = node.GetType(); type != null && type != typeof(Node); type = type.BaseType)
            {
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (!typeof(InputPort).IsAssignableFrom(field.FieldType)
                        || field.GetValue(node) is not InputPort port || !node.Inputs.Contains(port))
                        continue;

                    var property = serializedNode.FindProperty(field.Name)?.FindPropertyRelative("defaultValue");
                    if (property != null) AddProperty(fields, property, port.PortName);
                }
            }

            if (fields.childCount == 0) return;
            Add(Text("Input defaults", "sugar-section-title"));
            fields.tooltip = "Used when the input is unconnected.";
            Add(fields);
        }

        private void ConfigureGrip(Label grip, VisualElement row, VisualElement rows, PortList list, int index)
        {
            var target = index;
            void ClearDrag()
            {
                row.RemoveFromClassList("sugar-drag-source");
                foreach (var child in rows.Children()) child.RemoveFromClassList("sugar-drag-target");
            }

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
            });
            grip.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!grip.HasPointerCapture(evt.pointerId)) return;
                grip.ReleasePointer(evt.pointerId);
                ClearDrag();
                if (index != target) EditPorts("Reorder ports", () => model.MoveListPort(node, list, index, target));
                evt.StopImmediatePropagation();
            });
            grip.RegisterCallback<PointerCaptureOutEvent>(_ => ClearDrag());
        }

        private void ShowOutputs()
        {
            var typed = false;
            foreach (var port in node.Outputs) typed |= port.ValueType != typeof(void);
            if (!typed) return;

            Add(Text("Values", "sugar-section-title"));
            foreach (var port in node.Outputs)
            {
                if (port.ValueType == typeof(void)) continue;
                var output = Text($"{port.PortName}  ·  {port.ValueType.Name}", "sugar-muted");
                var preview = new Button(() =>
                {
                    try { output.text = $"{port.PortName}  ·  {port.GetValue() ?? "null"}"; }
                    catch (Exception error) { output.text = error.Message; }
                }) { text = "Evaluate" };
                var row = new VisualElement();
                row.AddToClassList("sugar-row");
                output.style.flexGrow = 1;
                row.Add(output);
                row.Add(preview);
                Add(row);
            }
        }

        private void AddProperty(VisualElement parent, SerializedProperty property, string label = null)
        {
            var view = new PropertyField(property, label);
            parent.Add(view);
            view.BindProperty(property);
            view.RegisterCallback<SerializedPropertyChangeEvent>(_ =>
            {
                var current = EditorJsonUtility.ToJson(node);
                if (current == fieldSnapshot) return;
                fieldSnapshot = current;
                EditorUtility.SetDirty(model);
                edited(false);
            });
        }

        private SerializedProperty FindPortListProperty(PortList list)
        {
            var type = node.GetType();
            while (type != null && type != typeof(Node))
            {
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (typeof(PortList).IsAssignableFrom(field.FieldType) && ReferenceEquals(field.GetValue(node), list))
                        return serializedNode.FindProperty(field.Name)?.FindPropertyRelative("items");
                }
                type = type.BaseType;
            }
            return null;
        }

        private void EditPorts(string title, Action apply)
        {
            GraphEditing.Edit(model, title, apply, node);
            edited(true);
        }

        private static FieldInfo FindField(Type type, string name)
        {
            while (type != null)
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null) return field;
                type = type.BaseType;
            }
            return null;
        }

        private static Button SmallButton(string text, string tooltip, bool enabled, Action action)
        {
            var button = new Button(action) { text = text, tooltip = tooltip };
            button.AddToClassList("sugar-icon-button");
            button.SetEnabled(enabled);
            return button;
        }

        internal static Label Text(string content, string style)
        {
            var label = new Label(content);
            label.AddToClassList(style);
            return label;
        }
    }
}
