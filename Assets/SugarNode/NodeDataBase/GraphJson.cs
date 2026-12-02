using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using UnityEngine;

namespace SugarNode
{
    /// <summary>Stores serialized node fields and optional custom payloads as nested JSON.</summary>
    public static class GraphJson
    {
        public static string Write(GraphData data, GraphTypeRegistry registry)
        {
            var root = ReadTree(JsonUtility.ToJson(data));
            root.Element("references")?.Remove();
            var nodes = root.Element("nodes")?.Elements("item").ToList();
            if (nodes == null || nodes.Count != data.nodes.Count) throw GraphDiagnostic.InvalidFormat("Unable to encode graph nodes.");

            for (var i = 0; i < nodes.Count; i++)
            {
                var record = data.nodes[i];
                nodes[i].Element("data")?.Remove();
                nodes[i].Element("fieldsJson")?.Remove();
                if (!data.includesLayout) nodes[i].Element("position")?.Remove();
                if (!string.IsNullOrEmpty(record.fieldsJson))
                {
                    var fields = ReadTree(record.fieldsJson);
                    RequirePortable(fields, record.title);
                    fields.Name = "fields";
                    nodes[i].Add(fields);
                }
                if (record.data == null) continue;
                if (registry.Resolve(record.type).Data != record.data.GetType())
                    throw GraphDiagnostic.InvalidFormat("Unexpected data type for {0}.", record.type);

                var payload = ReadTree(JsonUtility.ToJson(record.data));
                RequirePortable(payload, record.title);
                payload.Name = "data";
                nodes[i].Add(payload);
            }
            return WriteTree(root, data.includesLayout);
        }

        public static GraphData Read(string json, GraphTypeRegistry registry)
        {
            var root = ReadTree(json);
            var version = root.Element("version");
            var nodes = root.Element("nodes");
            if ((string)version?.Attribute("type") != "number" || !int.TryParse(version.Value, out var schema) || !GraphData.SupportsVersion(schema)
                || (string)nodes?.Attribute("type") != "array" || (string)root.Element("edges")?.Attribute("type") != "array")
                throw GraphDiagnostic.InvalidFormat("Unsupported or incomplete SugarNode JSON document.");

            var payloads = nodes.Elements("item").Select(item => item.Element("data")).ToList();
            var fields = nodes.Elements("item").Select(item => item.Element("fields")).ToList();
            foreach (var item in nodes.Elements("item")) item.Element("fieldsJson")?.Remove();
            foreach (var payload in payloads) payload?.Remove();
            foreach (var field in fields) field?.Remove();
            var result = JsonUtility.FromJson<GraphData>(WriteTree(root, false));
            if (result?.nodes == null || result.nodes.Count != payloads.Count)
                throw GraphDiagnostic.InvalidFormat("The graph node list could not be decoded.");
            if (root.Element("includesLayout") == null) result.includesLayout = true;

            for (var i = 0; i < result.nodes.Count; i++)
            {
                var entry = registry.Resolve(result.nodes[i]?.type);
                if (fields[i] != null)
                {
                    if (schema < 2 || (string)fields[i].Attribute("type") != "object")
                        throw GraphDiagnostic.InvalidFormat("Unexpected fields for {0}.", result.nodes[i].type);
                    fields[i].Name = "root";
                    result.nodes[i].fieldsJson = WriteTree(fields[i], false);
                }
                var payload = payloads[i];
                if (payload == null) continue;
                if (entry.Data == null || (string)payload.Attribute("type") != "object")
                    throw GraphDiagnostic.InvalidFormat("Unexpected node data for {0}.", result.nodes[i].type);

                payload.Name = "root";
                result.nodes[i].data = (NodeData)JsonUtility.FromJson(WriteTree(payload, false), entry.Data);
            }
            return result;
        }

        internal static string CaptureFields(Node node)
        {
            var root = ReadTree(JsonUtility.ToJson(node));
            FilterNodeFields(node, root);
            return WriteTree(root, false);
        }

        internal static void RestoreFields(Node node, string json)
        {
            var root = ReadTree(json);
            if ((string)root.Attribute("type") != "object") throw GraphDiagnostic.InvalidFormat("Node fields must be an object.");
            FilterNodeFields(node, root);
            RequirePortable(root, node.name);
            JsonUtility.FromJsonOverwrite(WriteTree(root, false), node);
        }

        private static void FilterNodeFields(Node node, XElement root)
        {
            var fields = new HashSet<string>(NodeFields.SerializedFields(node.GetType(), true).Select(field => field.Name));
            foreach (var element in root.Elements().ToArray())
            {
                if (element.Name != "references" && !fields.Contains(element.Name.LocalName)) element.Remove();
            }
        }

        private static void RequirePortable(XElement payload, string title)
        {
            if (payload.Descendants("instanceID").Any(id => (string)id.Attribute("type") == "number" && id.Value != "0"))
                throw GraphDiagnostic.InvalidOperation("{0} embeds a Unity object. Export a stable resource key or use a Unity asset.", title);
        }

        private static XElement ReadTree(string json)
        {
            using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max);
            return XElement.Load(reader, LoadOptions.PreserveWhitespace);
        }

        private static string WriteTree(XElement root, bool pretty)
        {
            using var buffer = new MemoryStream();
            using (var writer = JsonReaderWriterFactory.CreateJsonWriter(buffer, Encoding.UTF8, false, pretty, "  "))
                root.WriteTo(writer);
            return Encoding.UTF8.GetString(buffer.ToArray());
        }
    }

    public sealed class JsonGraphStore : IGraphStore
    {
        private readonly GraphTypeRegistry registry;
        private readonly Func<string> read;
        private readonly Action<string> write;

        public JsonGraphStore(GraphTypeRegistry registry, Func<string> read, Action<string> write = null)
        {
            this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
            this.read = read ?? throw new ArgumentNullException(nameof(read));
            this.write = write;
        }

        public GraphData Load() => GraphJson.Read(read(), registry);

        public void Save(GraphData data)
        {
            if (write == null) throw GraphDiagnostic.InvalidOperation("This JSON source is read-only.");
            write(GraphJson.Write(data, registry));
        }
    }
}
