# SugarNode

SugarNode 是基于 UI Toolkit 和 GraphView 的 Unity 节点编辑器。当前在 Unity `2022.3.62f3` 上验证。打开 **Window > SugarNodeEditor**，在左侧选择图资产，或从 **Demos** 打开示例库。双击 Project 面板中的图资产也可以进入编辑器。

## 编辑器

- 用 **+ Node** 或右键菜单搜索并创建节点。画布支持框选、复制粘贴、删除、连线、平移、缩放和 **Frame all**。
- 左侧 Graph Explorer 可按节点名和类型过滤并定位。右侧 Inspector 可改名、编辑业务字段、预览类型化输出，以及管理动态端口。
- 在动态端口列表用 **+ Add** 增加端口，用手柄拖动或用上下箭头重排。排序保留端口 ID，删除同时清理相关边。这些操作以及画布编辑可撤销和重做。
- **File > Open JSON** 直接编辑 JSON 图。**File > Export** 提供可编辑 JSON、精简的运行时 JSON 和 Unity 资产。按 **Ctrl/Cmd+S** 或点击 **Save** 保存。**View** 可收起左右面板。

## 示例和验证

示例图、JSON、节点脚本和验证工具集中在 [Demos/Editor](Assets/SugarNode/Demos/Editor)。示例代码由只针对 Editor 平台的 `SugarNode.Demos.Editor` 编译。默认构建场景与演示资产之间的引用已移除。

| 示例 | 可以体验 |
| --- | --- |
| [Lantern Gate](Assets/SugarNode/Demos/Editor/Graphs/01%20Lantern%20Gate.asset) | 三选项分支对话。重排选项后仍能到达同一目的地。示例库里的 **Play** 可试玩，也有 [JSON 版本](Assets/SugarNode/Demos/Editor/Graphs/Lantern%20Gate.json)。 |
| [Typed Calculation](Assets/SugarNode/Demos/Editor/Graphs/02%20Typed%20Calculation.asset) | 浮点端口连接和上游取值。`(3 + 4) × 10` 的结果为 `70`。 |
| [Sixty Node Canvas](Assets/SugarNode/Demos/Editor/Graphs/03%20Sixty%20Node%20Canvas.asset) | 60 个节点与 74 条边，用于验证画布加载、缩放、搜索和多选。 |
| [Dynamic Number List](Assets/SugarNode/Demos/Editor/Graphs/04%20Dynamic%20Number%20List.asset) | 类型化输入列表。两个连入的值和一个未连入端口的默认值合计 `15`。 |

用 **Tools > SugarNode > Verify Demo Graphs** 验证图结构、JSON 往返、类型化计算、大图绘制和动态端口的 Undo/Redo。**Create Missing Demo Assets** 只补建缺失的示例。

在 Unity Project 面板的 [Demos/Editor/Nodes](Assets/SugarNode/Demos/Editor/Nodes) 可以找到每种示例节点的脚本。台词、分支选项、数值和求和列表分别对应 `DialogueLineNode.cs`、`DialogueChoiceNode.cs`、`NumberNode.cs` 和 `SumListNode.cs`。同一种节点脚本可以生成多个图内节点实例。常量、加法和乘法共用 `NumberNode`，通过实例的 `operation` 字段切换。

## 架构

| 模块 | 职责 |
| --- | --- |
| [图模型](Assets/SugarNode/NodeDataBase) | `Graph`、`Node` 保留原有 ScriptableObject 架构。图持久化一份边列表，加载后按 ID 建立端口索引和连接。旧资产的输出端口连接记录会读入图级边表。 |
| [编辑器](Assets/SugarNode/Editor) | GraphView 管理画布，Inspector 独立处理字段与列表交互。图操作统一记录 Undo。原有菜单、默认名、节点颜色、宽度和图类型约束 Attribute 仍由编辑器和图模型使用。 |
| [示例节点](Assets/SugarNode/Demos/Editor/Nodes) | 示例演示固定端口、`ListPort<T>`、稳定的端口槽位和自定义业务数据。 |

定义节点时，在 `Init()` 中用 `InitPort("slot", port)` 注册固定端口，用 `InitPortList("key", "Label", list)` 注册动态列表。固定槽位和列表键应跨版本保持稳定。使用图模型的增删、重排和连线方法修改已挂入图的列表。

`CreateMenu("分组/节点")` 定义搜索菜单路径，`NodeDefaultName` 设置新节点的标题，`NodeWidth` 使用 100% 缩放下的布局点数，`NodeColor` 可用 0–1 的浮点数或 0–255 的整数。图类型可用 `OnlyAllowNode` 限定节点类型，用 `RequiredNode` 指定最低数量。SugarNode 编辑器创建或打开图时补齐必需节点，并拦截低于最低数量的删除。

业务节点可以放在项目自己的运行时程序集里，程序集引用 `SugarNode`。如果图要在 Player 中运行，业务节点使用运行时类型，并在 JSON 图中使用这些类型注册的标识。

## 存储

**节点开发者定义字段，项目开发者选择存储方式。** `GraphData` 表示图版本、节点类型与 ID、字段、动态端口、顺序和边。所有存储共享 `GraphDataConverter` 的建图逻辑。同个项目可以混用多种格式，每张图有自己的保存目标。

- **Unity 图资产**保留现有图和节点子资产。也可导出 **Unity graph data**，由独立的 `GraphDataAsset` 使用 `[SerializeReference]` 保存具体节点数据类。
- **JSON** 根据稳定的 `type` 查找具体的节点数据类，用 `JsonUtility` 将嵌套的 `data` 对象映射到各字段。通过 `[GraphType("my.node", typeof(MyNodeData))]` 注册标识，并用 `CaptureData` / `RestoreData` 声明保存和恢复的业务数据。
- **自定义存储**可实现 `IGraphStore.Load()` 和 `Save(GraphData)`，再调用 `NodeEditorWindow.OpenStore(store)` 接入编辑器。实现该接口的 ScriptableObject 资产也可双击打开。运行时可用 `GraphDataConverter.Create` 从图数据建图，或用 `JsonGraphAsset` 从 `TextAsset` 建图。
- **运行时 JSON** 省略编辑器坐标并压缩格式空白。可移植的资产引用应使用项目的稳定资源键，由节点在运行时解析。整个 Player 的包体取决于所包含的图、资源和依赖。

编辑器独立提供原生 Inspector。Odin 可按项目需求作为额外的 Inspector 集成。

JSON 读写使用 Unity 内置的 `JsonUtility` 和 .NET 的 `JsonReaderWriterFactory`。后者只在内存中定位和拼接各节点的 `data`，保存结果仍是 JSON。节点数据字段遵循 Unity 的序列化规则。
