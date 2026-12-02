using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;
using PortView = UnityEditor.Experimental.GraphView.Port;

namespace SugarNode.Editor
{
    internal sealed class NodeElement : UnityEditor.Experimental.GraphView.Node
    {
        private readonly Label summary;
        private readonly Label tag;
        private readonly Action selectionChanged;

        internal Node Model { get; }
        internal Dictionary<string, PortView> Ports { get; } = new Dictionary<string, PortView>();

        internal NodeElement(Node model, NodeGridElement canvas, Action selectionChanged)
        {
            Model = model;
            this.selectionChanged = selectionChanged;
            AddToClassList("sugar-node");
            var attributes = NodeAttributeHandler.Instance;
            var accent = attributes.GetNodeColor(model.GetType());
            titleContainer.style.borderLeftColor = accent;
            titleContainer.AddToClassList("sugar-node-heading");
            style.width = attributes.GetNodeWidth(model.GetType());

            tag = new Label(ObjectNamesForNode(model.GetType().Name));
            tag.AddToClassList("sugar-node-tag");
            tag.pickingMode = PickingMode.Ignore;
            titleContainer.parent.Insert(titleContainer.parent.IndexOf(titleContainer), tag);
            summary = new Label();
            summary.AddToClassList("sugar-node-summary");
            summary.pickingMode = PickingMode.Ignore;
            extensionContainer.Add(summary);

            foreach (var port in model.Inputs.Cast<Port>().Concat(model.Outputs))
            {
                if (Ports.ContainsKey(port.Guid)) continue;
                var view = new SugarPortView(port, canvas);
                Ports.Add(port.Guid, view);
                (port is InputPort ? inputContainer : outputContainer).Add(view);
            }

            RefreshContent();
            RefreshPorts();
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
        private sealed class FlowPortType { }
        internal Port Model { get; }

        internal SugarPortView(Port model, NodeGridElement canvas)
            : base(Orientation.Horizontal, model is InputPort ? Direction.Input : Direction.Output,
                model.Capacity == 1 ? Capacity.Single : Capacity.Multi,
                model.ValueType == typeof(void) ? typeof(FlowPortType) : model.ValueType)
        {
            Model = model;
            userData = model;
            portName = model.PortName;
            tooltip = model.ValueType == typeof(void) ? "Flow" : model.ValueType.Name;
            portColor = PortColor(model.ValueType);
            m_EdgeConnector = new EdgeConnector<Edge>(new Listener(canvas));
            this.AddManipulator(m_EdgeConnector);
        }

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
