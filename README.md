# SugarNode

SugarNode 是基于 UI Toolkit 和 GraphView 的 Unity 节点编辑器。当前在 Unity `2022.3.62f3` 上验证。打开 **Window > SugarNodeEditor** 后可在左侧选择图资产，也可以双击 Project 面板中的图资产进入编辑器。

## 编辑器

- 用 **+ Node** 或右键菜单搜索并创建节点。画布支持框选、复制粘贴、删除、连线、平移、缩放和 **Frame all**。
- 左侧 Graph Explorer 可按节点名和类型过滤并定位。**View > Node fields** 可切换 **Side panel**、**On node** 和 **Hidden**。节点内展开 **Fields** 后，可以从端口所在的字段行直接拉线。折叠字段时端口回到节点上方，以便继续查看和连接。侧栏还可改节点名和预览类型化输出。
- 业务列表和端口列表都支持加项、复制、删除，以及用手柄或上下箭头重排。重排保留端口 ID 和连线。复制保留字段值，给新端口分配 ID。删除会清理该项及其子项的连接。这些操作可以撤销和重做。
- **文件、视图、保存** 在底栏右侧。**文件 > 打开 JSON** 直接编辑 JSON 图。**文件 > 导出** 提供可编辑 JSON、精简的运行时 JSON 和 Unity 资产。按 **Ctrl/Cmd+S** 也可保存。
- 界面默认英文。安装简体中文语言包并在 Unity Editor 的 `Edit → Preferences → Languages` 中切换后，界面、提示、警告和报错会跟随编辑器语言。新增语言可参照 [zh_hans.po](Assets/SugarNode/Editor/zh_hans.po) 在编辑器程序集里添加 Unity 支持的语言表。

## 示例

从 Unity 的 **Tools > SugarNode > Examples** 打开各个示例。每个示例有自己的目录、图和节点脚本，统一编译在仅供编辑器使用的 `SugarNode.Demos.Editor` 程序集中。运行预览可以在编辑模式直接操作。

| 示例 | 可以体验 |
| --- | --- |
| [01 Dialogue](Assets/SugarNode/Demos/Editor/Dialogue) | 用 **Play dialogue** 读取 `Harbor.json`。从唯一的开始节点进入，点击 **Continue** 或选项前进，到结束节点时关闭窗口。**Edit JSON graph** 直接打开同一份 JSON。 |
| [02 Quests](Assets/SugarNode/Demos/Editor/Quests) | 用 **Test badge conditions** 测试 0、2、3 或 4 枚徽章。条件规则的输出口写在 `List<Rule>` 的各项中，港口许可证可以调用另一张警卫审查图。两张图是直接相互引用的 ScriptableObject 资产。 |
| [03 Behavior Tree](Assets/SugarNode/Demos/Editor/BehaviorTree) | 用 **Run visual debugger** 查看每秒掷一次随机数，并在 Console 打印 `0` 或 `1`。画布标记运行中、成功和失败，顶部可暂停及查看计数。 |
| [04 Theme](Assets/SugarNode/Demos/Editor/Themes) | 用 **Open Neon Harbor** 和 **Open Unity default** 比较同一张灯光图的两套外观。独立 USS 调整网格、面板、工具栏、节点和端口。 |

## 调试与样式扩展

运行时可为一张图实例建立 `new GraphDebugSession(graph)`，在节点开始和结束时调用 `SetState(node, state)`。编辑器中的 `NodeGridElement.Observe(session)` 会显示只读画布，根据状态事件更新节点。调试状态保存在会话内。

底栏 **View > Theme > Load USS…** 可加载项目中的其他 USS 资产。脚本可调用 `NodeEditorWindow.OpenGraph(graph)?.SetCustomStyle(styleSheet)`，传 `null` 恢复默认样式。可参考 [NeonHarbor.uss](Assets/SugarNode/Demos/Editor/Themes/NeonHarbor.uss) 覆盖默认颜色变量、网格间距、节点边框和端口样式。节点类仍可用 `NodeColor` 和 `NodeWidth` 设置各自的强调色和宽度。

## 架构

| 模块 | 职责 |
| --- | --- |
| [图模型](Assets/SugarNode/NodeDataBase) | `Graph`、`Node` 保留原有 ScriptableObject 架构。图持久化一份边列表，加载后按 ID 建立端口索引和连接。旧资产的输出端口连接记录会读入图级边表。 |
| [编辑器](Assets/SugarNode/Editor) | GraphView 管理画布，侧栏和节点内共用字段树与列表操作。结构变更在一个 Undo 组中更新字段和连线。原有菜单、默认名、节点颜色、宽度和图类型约束 Attribute 仍由编辑器和图模型使用。 |
| [示例节点](Assets/SugarNode/Demos/Editor) | 示例演示固定端口、嵌套业务列表、动态选项、任务资产引用和运行状态上报。 |

定义新节点时，直接声明 Unity 可序列化的字段。图在加载后遍历字段、`[Serializable]` 类或结构体、一维数组和 `List<T>`，发现端口后才用 GUID 恢复连线。字段路径用于显示层级，列表索引可以随重排改变。旧节点的 `InitPort` / `InitPortList` 仍能读取已有数据。可直接参考 [QuestConditionNode.cs](Assets/SugarNode/Demos/Editor/Quests/QuestConditionNode.cs)。

`CreateMenu("分组/节点")` 定义搜索菜单路径，`NodeDefaultName` 设置新节点的标题，`NodeWidth` 使用 100% 缩放下的布局点数，`NodeColor` 可用 0–1 的浮点数或 0–255 的整数。图类型可用 `OnlyAllowNode` 限定节点类型，用 `RequiredNode` 指定最低数量，并通过 `maxNum` 限定上限。比如 `[RequiredNode(typeof(DialogueStartNode), maxNum = 1)]` 会让图编辑器保留且仅允许一个对话入口。

业务节点可以放在项目自己的运行时程序集里，程序集引用 `SugarNode`。如果图要在 Player 中运行，业务节点使用运行时类型，并在 JSON 图中使用这些类型注册的标识。

## 存储

**节点开发者定义字段，项目开发者选择存储方式。** `GraphData` 表示图版本、节点类型与 ID、字段、动态端口、顺序和边。所有存储共享 `GraphDataConverter` 的建图逻辑。同个项目可以混用多种格式，每张图有自己的保存目标。

- **Unity 图资产**保留现有图和节点子资产。也可导出 **Unity graph data**，由独立的 `GraphDataAsset` 使用 `[SerializeReference]` 保存具体节点数据类。
- **JSON** 通过 `[GraphType("my.node")]` 标识节点类型，v2 的 `fields` 保存节点声明的可序列化字段以及嵌套端口 ID。加载时先还原字段，再恢复边。保留 v1 读取和可选的 `CaptureData` / `RestoreData` 自定义业务数据钩子。字段仍遵循 Unity 序列化规则。
- **自定义存储**可实现 `IGraphStore.Load()` 和 `Save(GraphData)`，再调用 `NodeEditorWindow.OpenStore(store)` 接入编辑器。实现该接口的 ScriptableObject 资产也可双击打开。运行时可用 `GraphDataConverter.Create` 从图数据建图，或用 `JsonGraphAsset` 从 `TextAsset` 建图。
- **运行时 JSON** 省略编辑器坐标并压缩格式空白。可移植的资产引用应使用项目的稳定资源键，由节点在运行时解析。整个 Player 的包体取决于所包含的图、资源和依赖。

节点内编辑常见字段和列表。不具备原生控件的字段可切到侧栏。Odin 集成与托管引用的类型选择器留待后续。

JSON 读写使用 Unity 内置的 `JsonUtility` 和 .NET 的 `JsonReaderWriterFactory`。后者在内存中拆装各节点的 `fields` 和可选的 `data` 对象。
