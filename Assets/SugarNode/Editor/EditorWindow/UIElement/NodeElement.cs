using System;
using System.Collections.Generic;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;
using PortView = UnityEditor.Experimental.GraphView.Port;
using static SugarNode.Editor.EditorText;

namespace SugarNode.Editor
{
    internal sealed class NodeElement : UnityEditor.Experimental.GraphView.Node
    {
        private const float InlineFieldsExtraWidth = 12f;
        private readonly Label summary;
        private readonly Label tag;
        private readonly Action selectionChanged;
        private NodeFieldEditor fields;
        private Foldout fieldFoldout;
        private Func<NodeFieldEditor> createFields;
        private Label debugBadge;

        internal Node Model { get; }
        internal Dictionary<string, SugarPortView> Ports { get; } = new Dictionary<string, SugarPortView>();

        internal NodeElement(Node model, NodeGridElement canvas, Action selectionChanged)
        {
            Model = model;
            this.selectionChanged = selectionChanged;
            AddToClassList("sugar-node");
            var attributes = NodeAttributeHandler.Instance;
            var accent = attributes.GetNodeColor(model.GetType());
            titleContainer.style.borderLeftColor = accent;
            titleContainer.AddToClassList("sugar-node-heading");
            var extraWidth = canvas.FieldPlacement == NodeFieldPlacement.Inline ? InlineFieldsExtraWidth : 0f;
            style.width = attributes.GetNodeWidth(model.GetType()) + extraWidth;

            tag = new Label(ObjectNamesForNode(model.GetType().Name));
            tag.AddToClassList("sugar-node-tag");
            tag.pickingMode = PickingMode.Ignore;
            titleContainer.parent.Insert(titleContainer.parent.IndexOf(titleContainer), tag);
            summary = new Label();
            summary.AddToClassList("sugar-node-summary");
            summary.pickingMode = PickingMode.Ignore;
            extensionContainer.Add(summary);

            foreach (var port in model.AllPorts)
            {
                if (Ports.ContainsKey(port.Guid)) continue;
                var view = new SugarPortView(port, canvas);
                Ports.Add(port.Guid, view);
                (port is InputPort ? inputContainer : outputContainer).Add(view);
            }

            canvas.AddInlineFields(this);
            RefreshContent();
            RefreshExpandedState();
            SetPosition(new Rect(model.gridPos, Vector2.zero));
        }

        internal void RefreshContent()
        {
            title = Model.name;
            var text = Model.GetTips();
            summary.text = text;
            summary.tooltip = text;
            summary.style.display = string.IsNullOrWhiteSpace(text) ? DisplayStyle.None : DisplayStyle.Flex;
            foreach (var port in Ports.Values) port.portName = port.Model.PortName;
        }

        internal void SetDebugState(NodeDebugState state)
        {
            EnableInClassList("sugar-debug-running", state == NodeDebugState.Running);
            EnableInClassList("sugar-debug-success", state == NodeDebugState.Success);
            EnableInClassList("sugar-debug-failure", state == NodeDebugState.Failure);
            if (debugBadge == null && state == NodeDebugState.Idle) return;
            if (debugBadge == null)
            {
                debugBadge = new Label { pickingMode = PickingMode.Ignore };
                debugBadge.AddToClassList("sugar-debug-badge");
                tag.parent.Insert(tag.parent.IndexOf(tag) + 1, debugBadge);
            }
            debugBadge.style.display = state == NodeDebugState.Idle ? DisplayStyle.None : DisplayStyle.Flex;
            debugBadge.text = state switch
            {
                NodeDebugState.Running => Tr("Running"),
                NodeDebugState.Success => Tr("Success"),
                NodeDebugState.Failure => Tr("Failure"),
                _ => string.Empty
            };
        }

        public override bool expanded
        {
            get => base.expanded;
            set
            {
                if (value == base.expanded) return;
                if (!value && fields != null) CloseFields();
                base.expanded = value;
                if (value && fieldFoldout?.value == true) OpenFields();
            }
        }

        internal void AddInlineFields(bool open, Func<NodeFieldEditor> create, Action<bool> onToggle)
        {
            createFields = create;
            fieldFoldout = new Foldout { text = Tr("Fields") };
            fieldFoldout.AddToClassList("sugar-inline-fields");
            fieldFoldout.SetValueWithoutNotify(open);
            fieldFoldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.target != fieldFoldout) return;
                onToggle(evt.newValue);
                if (evt.newValue) OpenFields();
                else CloseFields();
            });
            fieldFoldout.RegisterCallback<MouseDownEvent>(evt => { if (evt.button == 0) evt.StopPropagation(); });
            fieldFoldout.RegisterCallback<KeyDownEvent>(ToggleFieldsWithArrow, TrickleDown.TrickleDown);
            fieldFoldout.RegisterCallback<KeyDownEvent>(evt => evt.StopPropagation());
            fieldFoldout.RegisterCallback<ExecuteCommandEvent>(evt => evt.StopPropagation());
            extensionContainer.Add(fieldFoldout);
            if (open && expanded) OpenFields();
        }

        private static void ToggleFieldsWithArrow(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.LeftArrow && evt.keyCode != KeyCode.RightArrow) return;
            if (evt.target is not VisualElement target) return;
            var foldout = target.GetFirstAncestorOfType<Foldout>();
            var toggle = foldout?.Q<Toggle>(className: Foldout.toggleUssClassName);
            if (toggle == null || (target != toggle && !toggle.Contains(target))) return;

            // Unity's arrow handling changes the foldout silently. Notify the socket placement too.
            foldout.value = evt.keyCode == KeyCode.RightArrow;
            evt.StopImmediatePropagation();
        }

        private void OpenFields()
        {
            if (fields != null) return;
            fields = createFields();
            fieldFoldout.Add(fields);
            fields.RegisterCallback<ChangeEvent<bool>>(evt =>
            {
                if (evt.target is Foldout) PlacePorts();
            });
            PlacePorts();
        }

        private void CloseFields()
        {
            if (fields == null) return;
            var previous = fields;
            fields = null;
            PlacePorts();
            previous.Dispose();
            fieldFoldout.Clear();
        }

        private void PlacePorts()
        {
            foreach (var port in Ports.Values)
            {
                var row = fields?.GetVisiblePortRow(port.Model.Guid);
                var input = port.direction == Direction.Input;
                var container = row ?? (input ? inputContainer : outputContainer);
                if (port.parent == container) continue;

                // Edges track their port's ancestor geometry. Force a detach and attach when changing rows.
                port.RemoveFromHierarchy();
                port.SetFieldRow(row);
                if (row != null && input) container.Insert(0, port);
                else container.Add(port);
            }
            RefreshExpandedState();
        }

        public override void OnSelected()
        {
            base.OnSelected();
            selectionChanged();
        }

        public override void OnUnselected()
        {
            base.OnUnselected();
            selectionChanged();
        }

        private static string ObjectNamesForNode(string typeName)
        {
            return UnityEditor.ObjectNames.NicifyVariableName(typeName.EndsWith("Node", StringComparison.Ordinal)
                ? typeName.Substring(0, typeName.Length - 4) : typeName);
        }
    }

    internal sealed class SugarPortView : PortView
    {
        private const float FieldSocketInset = 9f;
        private sealed class FlowPortType { }
        private VisualElement fieldRow;
        internal Port Model { get; }

        internal SugarPortView(Port model, NodeGridElement canvas)
            : base(Orientation.Horizontal, model is InputPort ? Direction.Input : Direction.Output,
                model.Capacity == 1 ? Capacity.Single : Capacity.Multi,
                model.ValueType == typeof(void) ? typeof(FlowPortType) : model.ValueType)
        {
            Model = model;
            userData = model;
            AddToClassList("sugar-port");
            AddToClassList(model is InputPort ? "sugar-port-input" : "sugar-port-output");
            portName = model.PortName;
            tooltip = model.ValueType == typeof(void) ? Tr("Flow") : model.ValueType.Name;
            if (model.FieldPath != null) tooltip += "\n" + model.FieldPath.Replace(".Array.data[", "[");
            portColor = PortColor(model.ValueType);
            m_EdgeConnector = new EdgeConnector<Edge>(new Listener(canvas));
            this.AddManipulator(m_EdgeConnector);
        }

        internal void SetFieldRow(VisualElement row)
        {
            fieldRow?.UnregisterCallback<GeometryChangedEvent>(AlignWithNodeEdge);
            fieldRow = row;
            style.left = StyleKeyword.Null;
            EnableInClassList("sugar-field-socket", row != null);
            fieldRow?.RegisterCallback<GeometryChangedEvent>(AlignWithNodeEdge);
        }

        private void AlignWithNodeEdge(GeometryChangedEvent evt)
        {
            var card = node?.mainContainer;
            if (card == null || float.IsNaN(layout.width)) return;
            var input = direction == Direction.Input;
            var boundary = input ? card.contentRect.xMin + FieldSocketInset : card.contentRect.xMax - FieldSocketInset;
            var center = card.ChangeCoordinatesTo(fieldRow, new Vector2(boundary, 0)).x;
            var rowRect = fieldRow.contentRect;
            var restingCenter = input ? rowRect.xMin + layout.width / 2 : rowRect.xMax - layout.width / 2;
            style.left = center - restingCenter;
        }

        public override bool ContainsPoint(Vector2 localPoint) => fieldRow != null
            ? new Rect(Vector2.zero, layout.size).Contains(localPoint) : base.ContainsPoint(localPoint);

        internal static Color PortColor(Type type)
        {
            if (type == typeof(void)) return new Color(0.78f, 0.83f, 0.88f);
            if (type == typeof(string)) return new Color(0.73f, 0.59f, 0.96f);
            if (type == typeof(bool)) return new Color(0.98f, 0.58f, 0.59f);
            if (type == typeof(float) || type == typeof(int) || type == typeof(double))
                return new Color(0.43f, 0.81f, 0.72f);
            return new Color(0.48f, 0.70f, 0.98f);
        }

        private sealed class Listener : IEdgeConnectorListener
        {
            private readonly NodeGridElement canvas;
            internal Listener(NodeGridElement canvas) => this.canvas = canvas;
            public void OnDropOutsidePort(Edge edge, Vector2 position) { }
            public void OnDrop(GraphView graphView, Edge edge) => canvas.CommitConnection(edge);
        }
    }
}
