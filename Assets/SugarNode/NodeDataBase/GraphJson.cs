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
    /// <summary>
    /// 使用 JSON 存取图文档，并保留节点字段和业务数据的嵌套结构。
    /// <para>Reads and writes JSON graph documents with nested node fields and custom payloads.</para>
    /// </summary>
    public static class GraphJson
    {
        /// <summary>
        /// 将图文档写为 JSON。运行时导出可生成省略画布坐标的紧凑 JSON。
        /// <para>Writes a graph document as JSON, with compact output and no canvas positions for runtime exports.</para>
        /// </summary>
        public static string Write(GraphData data, GraphTypeRegistry registry)
        {
            var root = ReadTree(JsonUtility.ToJson(data));
            root.Element("references")?.Remove();
            var nodes = root.Element("nodes")?.Elements("item").ToList();
            if (nodes == null || nodes.Count != data.nodes.Count) throw GraphDiagnostic.InvalidFormat("Unable to encode graph nodes.");

            for (var i = 0; i < nodes.Count; i++)
            {
                var record = data.nodes[i];
                var item = nodes[i];
                item.Element("data")?.Remove();
                item.Element("fieldsJson")?.Remove();
                if (!data.includesLayout) item.Element("position")?.Remove();
                if (!string.IsNullOrEmpty(record.fieldsJson))
                {
                    var fields = ReadTree(record.fieldsJson);
                    RequirePortable(fields, record.title);
                    fields.Name = "fields";
                    item.Add(fields);
                }
                if (record.data == null) continue;
                if (registry.Resolve(record.type).Data != record.data.GetType())
                    throw GraphDiagnostic.InvalidFormat("Unexpected data type for {0}.", record.type);

                var payload = ReadTree(JsonUtility.ToJson(record.data));
                RequirePortable(payload, record.title);
                payload.Name = "data";
                item.Add(payload);
            }
            return WriteTree(root, data.includesLayout);
        }

        /// <summary>
        /// 将支持的 JSON 文档解析为图数据，并用注册表解析业务数据类型。
        /// <para>Reads a supported JSON graph document and uses the registry to resolve node payload types.</para>
        /// </summary>
        public static GraphData Read(string json, GraphTypeRegistry registry)
        {
            var root = ReadTree(json);
            var version = root.Element("version");
            var nodes = root.Element("nodes");
            if ((string)version?.Attribute("type") != "number" || !int.TryParse(version.Value, out var schema) || !GraphData.SupportsVersion(schema)
                || (string)nodes?.Attribute("type") != "array" || (string)root.Element("edges")?.Attribute("type") != "array")
                throw GraphDiagnostic.InvalidFormat("Unsupported or incomplete SugarNode JSON document.");

            var nodePayloads = new List<(XElement Fields, XElement Data)>();
            foreach (var item in nodes.Elements("item"))
            {
                var fields = item.Element("fields");
                var payload = item.Element("data");
                nodePayloads.Add((fields, payload));
                item.Element("fieldsJson")?.Remove();
                fields?.Remove();
                payload?.Remove();
            }
            var result = JsonUtility.FromJson<GraphData>(WriteTree(root, false));
            if (result?.nodes == null || result.nodes.Count != nodePayloads.Count)
                throw GraphDiagnostic.InvalidFormat("The graph node list could not be decoded.");
            if (root.Element("includesLayout") == null) result.includesLayout = true;

            for (var i = 0; i < result.nodes.Count; i++)
            {
                var record = result.nodes[i];
                var entry = registry.Resolve(record?.type);
                var (fields, payload) = nodePayloads[i];
                if (fields != null)
                {
                    if (schema < 2 || (string)fields.Attribute("type") != "object")
                        throw GraphDiagnostic.InvalidFormat("Unexpected fields for {0}.", record.type);
                    fields.Name = "root";
                    record.fieldsJson = WriteTree(fields, false);
                }
                if (payload == null) continue;
                if (entry.Data == null || (string)payload.Attribute("type") != "object")
                    throw GraphDiagnostic.InvalidFormat("Unexpected data for {0}.", record.type);

                payload.Name = "root";
                record.data = (NodeData)JsonUtility.FromJson(WriteTree(payload, false), entry.Data);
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

    /// <summary>
    /// 使用读写委托将 JSON 图文档接入自定义位置或数据来源。
    /// <para>Connects JSON graph storage to a caller-provided source through read and write delegates.</para>
    /// </summary>
    public sealed class JsonGraphStore : IGraphStore
    {
        private readonly GraphTypeRegistry registry;
        private readonly Func<string> read;
        private readonly Action<string> write;

        /// <summary>
        /// 绑定 JSON 来源及可选的写入方式。只提供读取委托时，来源为只读。
        /// <para>Binds a JSON source and an optional writer. A reader alone creates a read-only source.</para>
        /// </summary>
        public JsonGraphStore(GraphTypeRegistry registry, Func<string> read, Action<string> write = null)
        {
            this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
            this.read = read ?? throw new ArgumentNullException(nameof(read));
            this.write = write;
        }

        /// <summary>
        /// 从绑定的来源读取并解析 JSON 图文档。
        /// <para>Reads and parses a JSON graph document from the bound source.</para>
        /// </summary>
        public GraphData Load() => GraphJson.Read(read(), registry);

        /// <summary>
        /// 将图文档编码为 JSON 并写入绑定的目标。
        /// <para>Encodes the graph document as JSON and writes it to the bound destination.</para>
        /// </summary>
        public void Save(GraphData data)
        {
            if (write == null) throw GraphDiagnostic.InvalidOperation("This JSON source is read-only.");
            write(GraphJson.Write(data, registry));
        }
    }
}
