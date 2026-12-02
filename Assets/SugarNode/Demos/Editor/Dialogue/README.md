# 01 对话系统

在 Unity 打开 **Tools > SugarNode > Examples > 01 Dialogue > Play dialogue**。点击 **Continue** 到达选项，选乘渡船或沿岸步行，读完各自的台词后再点一次 **Continue**。到达结束节点时，对话窗口会关闭。重新打开菜单可走另一条分支。

- 用 **Edit JSON graph** 编辑同一份 [Harbor.json](Harbor.json)。选中台词或选项节点，在 **View > Node fields** 选择侧栏或节点内编辑。新增的选项需要接到下一个节点，保存后重新播放可查看效果。
- [DialogueGraph.cs](DialogueGraph.cs) 用 `RequiredNode` 保证编辑器里有且只有一个开始节点。[DialogueChoiceNode.cs](DialogueChoiceNode.cs) 用 `ListPort<DialogueOptionPort>` 保存选项，每个选项只连到一个下一步。
- [DialogueExample.cs](DialogueExample.cs) 通过 `JsonGraphStore` 读取图，按端口的连接推进。关窗时释放这次预览加载的图实例。
