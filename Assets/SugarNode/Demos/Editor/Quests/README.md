# 02 任务系统

在 Unity 打开 **Tools > SugarNode > Examples > 02 Quests > Test badge conditions**。修改徽章数量后点击 **Evaluate quest**，下方会列出判定和任务引用的执行过程。

| 徽章数 | 结果 |
| --- | --- |
| 0 | 申请条件未通过，直接拒绝 |
| 2 | 可以申请，但警卫审查要求 3 枚，最终拒绝 |
| 3 | 可以申请并通过警卫审查，获得许可 |
| 4 | 命中列表中优先判断的规则，跳过审查 |

用 **Edit permit graph** 编辑 [Harbor Permit.asset](Harbor%20Permit.asset)，用 **Edit linked clearance** 编辑 [Guard Clearance.asset](Guard%20Clearance.asset)。[QuestConditionNode.cs](QuestConditionNode.cs) 的每条 `Rule` 自带一个 `OutputPort`。切到 **View > Node fields > On node**，展开条件节点的字段和规则，即可从对应字段行拉线。重排规则会改变判定顺序，已有连线会随原规则保留。

[QuestReferenceNode.cs](QuestReferenceNode.cs) 用普通 Unity 对象字段引用另一张任务图。两张图都由 Unity 直接序列化为 ScriptableObject 资产。
