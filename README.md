# SugarNode

SugarNode 是一个基于 Unity UI Toolkit 和 GraphView 的可视化节点编辑器。项目用对话图验证节点、动态端口和连线，当前处于重构阶段。Unity 版本为 `2022.1.9f1c1`，编辑器入口为 `Window > SugarNodeEditor`。

## 当前架构

| 模块 | 职责 |
| --- | --- |
| [图模型](Assets/SugarNode/NodeDataBase) | `Graph` 是图资产，`Node` 是子资产。节点用 `InputPort<T>`、`OutputPort<T>` 声明端口。输出端口保存所连接的输入端口 ID，图加载时恢复连接，节点通过 `GetValue` 提供输出。 |
| [编辑器](Assets/SugarNode/Editor) | UI Toolkit 和 GraphView 处理画布、节点选择和拉线。选中节点后在侧栏编辑字段，Attribute 定义节点的创建菜单及显示样式。 |
| [示例](Assets/Test) | `M_DialogueGraph` 和测试节点演示如何扩展图模型与声明分支输出。 |

`main` 从重构前的 `1e292fd` 继续开发。归档分支 `codex/archive-first-rework` 保留了图级边表、`ListPort<T>` 和节点内字段编辑的实验。图级边表便于统一删除和恢复连接。实验留下的主要问题是动态端口 ID 重复、列表排序与画布拖动冲突，以及连线写回与重建尚未接通。

## 存储设计（开发计划）

**节点开发者定义保存哪些字段，项目开发者选择存储方式。** 各种存储通过统一的图读写接口加载和保存 `GraphData`。图数据包含格式版本、节点 ID 与类型、业务字段、动态端口和边。编辑器布局按需保存。加载时统一创建节点、注册端口，再按 ID 恢复边，端口索引和画布元素随之生成。

| 存储方式 | 实现思路 |
| --- | --- |
| ScriptableObject | 直接保存结构化的 `GraphData`。节点记录可用 `[SerializeReference]` 的 `NodeData` 字段保存不同类型的业务数据。场景仍可引用图资产。 |
| JSON | 用 JSON 表达同一份图数据，便于控制层级和字段。`M_DialogueGraph` 可以作为 Unity 引用入口，持有 JSON `TextAsset`。编辑保存时写回 JSON 源文件。立绘、音频等资源用项目提供的资源键解析。 |
| 自定义存储 | 开发者实现同一个图读写接口，自定义格式和字段编码，加载后提供同样的 `GraphData`。 |

同一个项目可以混用不同存储方式，每张图指定一个数据来源和保存目标。切换格式时通过 `GraphData` 显式转换。[Unity `SerializeReference`](https://docs.unity3d.com/2022.1/Documentation/ScriptReference/SerializeReference.html)

### 节点字段与端口

节点开发者注册稳定的类型标识，例如 `dialogue.line` 对应 `DialogueData`。JSON 读取器先读取 `type`，查到具体数据类，再把 `data` 子对象交给序列化器填充 `str`、`sentence` 等字段。已有节点可以在迁移时显式映射字段。

```json
{
  "id": "node-17",
  "type": "dialogue.line",
  "data": {
    "str": "村口问候",
    "sentence": "欢迎来到这里。"
  }
}
```

已取得具体类型和子对象文本时，可以用 `JsonUtility.FromJson(json, type)`。如果要直接处理嵌套的 JSON 子对象，JSON 读写层可以用 Json.NET 的 `JToken.ToObject(type, serializer)`。存储依赖放在各自的读写层。[Unity JSON 序列化](https://docs.unity3d.com/2022.3/Documentation/Manual/JSONSerialization.html) · [Json.NET 子对象反序列化](https://www.newtonsoft.com/json/help/html/M_Newtonsoft_Json_Linq_JToken_ToObject_1.htm)

对话选项可以直接携带稳定 ID、文本和条件。节点根据有序的选项列表生成输出端口，边通过节点 ID 和选项 ID 定位端点。排序只改列表顺序，连线继续跟随原来的选项。

### 编辑保存与构建导出

编辑时可选 `.asset` 或 JSON。构建时可按需导出运行所需的节点字段和边，省去布局等编辑数据。对包体敏感的项目可以自定义导出格式和字段范围，并用同一张图的实际构建产物比较体积。

## 后续任务

1. **确定图数据和端口规则**。用一份图级边列表表示连接。新增动态端口时立即生成 ID，重排时保留 ID，删除时一起移除关联边。
2. **验证两种存储**。用一类节点、三个动态选项和一条边完成 `.asset → GraphData → JSON → GraphData` 往返，核对节点字段、选项顺序和连线端点。
3. **接回画布交互**。让增删、重排和连线经过同一套图编辑操作，接通保存、重建和 Undo。把端口视图索引限定在当前画布，并明确节点标题、列表手柄和端口各自接管的拖动。
4. **开放扩展和构建导出**。在示例通过验证后开放自定义读写接口，并用实际构建检查字段裁剪和包体收益。
