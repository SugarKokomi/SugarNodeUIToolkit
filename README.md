# SugarNode

SugarNode 是基于 UI Toolkit 和 GraphView 的 Unity 节点编辑器。当前在 Unity `2022.3.62f3` 上验证。打开 **Window > SugarNodeEditor** 后可在左侧选择图资产，也可以双击 Project 面板中的图资产进入编辑器。

## 编辑器

- 用 **+ Node** 或右键菜单搜索并创建节点。画布支持框选、复制粘贴、删除、连线、平移、缩放和 **Frame all**。
- 左侧 Graph Explorer 可按节点名和类型过滤并定位。**View > Node fields** 可切换 **Side panel**、**On node** 和 **Hidden**。节点内展开 **Fields** 后，可以从端口所在的字段行直接拉线。折叠字段时端口回到节点上方，以便继续查看和连接。侧栏还可改节点名和预览类型化输出。
- 业务列表和端口列表都支持加项、复制、删除，以及用手柄或上下箭头重排。重排保留端口 ID 和连线。复制保留字段值，给新端口分配 ID。删除会清理该项及其子项的连接。这些操作可以撤销和重做。
- **文件、视图、保存** 在底栏右侧。**文件 > 打开 JSON** 直接编辑 JSON 图。**文件 > 导出** 提供可编辑 JSON、精简的运行时 JSON 和 Unity 资产。按 **Ctrl/Cmd+S** 也可保存。
- 界面默认英文。安装简体中文语言包并在 Unity Editor 的 `Edit → Preferences → Languages` 中切换后，界面、提示、警告和报错会跟随编辑器语言。新增语言可参照 [zh_hans.po](Assets/SugarNode/Editor/zh_hans.po) 在编辑器程序集里添加 Unity 支持的语言表。

## 示例和验证

示例图、JSON、节点脚本和验证工具集中在 [Demos/Editor](Assets/SugarNode/Demos/Editor)。示例代码由只针对 Editor 平台的 `SugarNode.Demos.Editor` 编译。默认构建场景与演示资产之间的引用已移除。

| 示例 | 可以体验 |
| --- | --- |
| [Lantern Gate](Assets/SugarNode/Demos/Editor/Graphs/01%20Lantern%20Gate.asset) | 三选项分支对话。重排选项后仍能到达同一目的地。可从底栏打开 [JSON 版本](Assets/SugarNode/Demos/Editor/Graphs/Lantern%20Gate.json)。 |
| [Typed Calculation](Assets/SugarNode/Demos/Editor/Graphs/02%20Typed%20Calculation.asset) | 浮点端口连接和上游取值。`(3 + 4) × 10` 的结果为 `70`。 |
| [Sixty Node Canvas](Assets/SugarNode/Demos/Editor/Graphs/03%20Sixty%20Node%20Canvas.asset) | 60 个节点与 74 条边，用于验证画布加载、缩放、搜索和多选。 |
| [Dynamic Number List](Assets/SugarNode/Demos/Editor/Graphs/04%20Dynamic%20Number%20List.asset) | 类型化输入列表。两个连入的值和一个未连入端口的默认值合计 `15`。 |
| [Nested Choices](Assets/SugarNode/Demos/Editor/Graphs/05%20Nested%20Choices.asset) | `List<Choice>` 的每个选项带输出端口，选项里的 `List<Rule>` 还能定义自己的端口。试试移动带规则的选项。 |
| [Nested Input Lists](Assets/SugarNode/Demos/Editor/Graphs/06%20Nested%20Input%20Lists.asset) | `List<MyClass>` 的每项各有一个 `ListPort<InputPort>` 和一个 `OutputPort`。展开条目后，可以直接从内层字段行接线或重排端口。 |

用 **Tools > SugarNode > Verify Demo Graphs** 验证图结构、JSON 往返、类型化计算、大图绘制和动态端口的 Undo/Redo。**Create Missing Demo Assets** 只补建缺失的示例。

在 Unity Project 面板的 [Demos/Editor/Nodes](Assets/SugarNode/Demos/Editor/Nodes) 可以找到每种示例节点的脚本。台词、分支选项、数值和求和列表分别对应 `DialogueLineNode.cs`、`DialogueChoiceNode.cs`、`NumberNode.cs` 和 `SumListNode.cs`。同一种节点脚本可以生成多个图内节点实例。常量、加法和乘法共用 `NumberNode`，通过实例的 `operation` 字段切换。

## 架构

| 模块 | 职责 |
| --- | --- |
| [图模型](Assets/SugarNode/NodeDataBase) | `Graph`、`Node` 保留原有 ScriptableObject 架构。图持久化一份边列表，加载后按 ID 建立端口索引和连接。旧资产的输出端口连接记录会读入图级边表。 |
| [编辑器](Assets/SugarNode/Editor) | GraphView 管理画布，侧栏和节点内共用字段树与列表操作。结构变更在一个 Undo 组中更新字段和连线。原有菜单、默认名、节点颜色、宽度和图类型约束 Attribute 仍由编辑器和图模型使用。 |
| [示例节点](Assets/SugarNode/Demos/Editor/Nodes) | 示例演示固定端口、嵌套业务列表、`ListPort<T>` 和自定义业务数据。 |

定义新节点时，直接声明 Unity 可序列化的字段。图在加载后遍历字段、`[Serializable]` 类或结构体、一维数组和 `List<T>`，发现端口后才用 GUID 恢复连线。字段路径用于显示层级，列表索引可以随重排改变。旧节点的 `InitPort` / `InitPortList` 仍能读取已有数据。可直接参考 [NestedChoiceNode.cs](Assets/SugarNode/Demos/Editor/Nodes/NestedChoiceNode.cs)。

`CreateMenu("分组/节点")` 定义搜索菜单路径，`NodeDefaultName` 设置新节点的标题，`NodeWidth` 使用 100% 缩放下的布局点数，`NodeColor` 可用 0–1 的浮点数或 0–255 的整数。图类型可用 `OnlyAllowNode` 限定节点类型，用 `RequiredNode` 指定最低数量。SugarNode 编辑器创建或打开图时补齐必需节点，并拦截低于最低数量的删除。

业务节点可以放在项目自己的运行时程序集里，程序集引用 `SugarNode`。如果图要在 Player 中运行，业务节点使用运行时类型，并在 JSON 图中使用这些类型注册的标识。

## 存储

**节点开发者定义字段，项目开发者选择存储方式。** `GraphData` 表示图版本、节点类型与 ID、字段、动态端口、顺序和边。所有存储共享 `GraphDataConverter` 的建图逻辑。同个项目可以混用多种格式，每张图有自己的保存目标。

- **Unity 图资产**保留现有图和节点子资产。也可导出 **Unity graph data**，由独立的 `GraphDataAsset` 使用 `[SerializeReference]` 保存具体节点数据类。
- **JSON** 通过 `[GraphType("my.node")]` 标识节点类型，v2 的 `fields` 保存节点声明的可序列化字段以及嵌套端口 ID。加载时先还原字段，再恢复边。保留 v1 读取和可选的 `CaptureData` / `RestoreData` 自定义业务数据钩子。字段仍遵循 Unity 序列化规则。
- **自定义存储**可实现 `IGraphStore.Load()` 和 `Save(GraphData)`，再调用 `NodeEditorWindow.OpenStore(store)` 接入编辑器。实现该接口的 ScriptableObject 资产也可双击打开。运行时可用 `GraphDataConverter.Create` 从图数据建图，或用 `JsonGraphAsset` 从 `TextAsset` 建图。
- **运行时 JSON** 省略编辑器坐标并压缩格式空白。可移植的资产引用应使用项目的稳定资源键，由节点在运行时解析。整个 Player 的包体取决于所包含的图、资源和依赖。

节点内编辑常见字段和列表。不具备原生控件的字段可切到侧栏。Odin 集成与托管引用的类型选择器留待后续。

JSON 读写使用 Unity 内置的 `JsonUtility` 和 .NET 的 `JsonReaderWriterFactory`。后者在内存中拆装各节点的 `fields` 和可选的 `data` 对象。
