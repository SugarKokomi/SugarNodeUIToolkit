using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using UnityEngine;

namespace SugarNode
{
    /// <summary>Writes node data as nested JSON while letting Unity map each registered data type's fields.</summary>
    public static class GraphJson
    {
        public static string Write(GraphData data, GraphTypeRegistry registry)
        {
            var root = ReadTree(JsonUtility.ToJson(data));
            root.Element("references")?.Remove();
            var nodes = root.Element("nodes")?.Elements("item").ToList();
            if (nodes == null || nodes.Count != data.nodes.Count) throw new FormatException("Unable to encode graph nodes.");

            for (var i = 0; i < nodes.Count; i++)
            {
                var record = data.nodes[i];
                nodes[i].Element("data")?.Remove();
                if (!data.includesLayout) nodes[i].Element("position")?.Remove();
                if (record.data == null) continue;
                if (registry.Resolve(record.type).Data != record.data.GetType())
                    throw new FormatException($"Unexpected data type for {record.type}.");

                var payload = ReadTree(JsonUtility.ToJson(record.data));
                if (payload.Descendants("instanceID").Any(id => (string)id.Attribute("type") == "number" && id.Value != "0"))
                    throw new InvalidOperationException($"{record.title} embeds a Unity object. Export a stable resource key or use a Unity asset.");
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
            if ((string)version?.Attribute("type") != "number" || version?.Value != GraphData.CurrentVersion.ToString()
                || (string)nodes?.Attribute("type") != "array" || (string)root.Element("edges")?.Attribute("type") != "array")
                throw new FormatException("Unsupported or incomplete SugarNode JSON document.");

            var payloads = nodes.Elements("item").Select(item => item.Element("data")).ToList();
            foreach (var payload in payloads) payload?.Remove();
            var result = JsonUtility.FromJson<GraphData>(WriteTree(root, false));
            if (result?.nodes == null || result.nodes.Count != payloads.Count)
                throw new FormatException("The graph node list could not be decoded.");
            if (root.Element("includesLayout") == null) result.includesLayout = true;

            for (var i = 0; i < result.nodes.Count; i++)
            {
                var entry = registry.Resolve(result.nodes[i]?.type);
                var payload = payloads[i];
                if (payload == null) continue;
                if (entry.Data == null || (string)payload.Attribute("type") != "object")
                    throw new FormatException($"Unexpected node data for {result.nodes[i].type}.");

                payload.Name = "root";
                result.nodes[i].data = (NodeData)JsonUtility.FromJson(WriteTree(payload, false), entry.Data);
            }
            return result;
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
            if (write == null) throw new InvalidOperationException("This JSON source is read-only.");
            write(GraphJson.Write(data, registry));
        }
    }
}
