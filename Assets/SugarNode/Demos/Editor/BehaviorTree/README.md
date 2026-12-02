# 03 行为树

在 Unity 打开 **Tools > SugarNode > Examples > 03 Behavior Tree > Run visual debugger**。示例自动开始，每秒掷一次随机数，按阈值选择一个子节点。当前节点以黄色显示 **Running**，完成后显示绿色 **Success** 或红色 **Failure**。两个分支分别在 Unity Console 打印 `1` 或 `0`，也可以在顶部看结果计数。点击 **Pause** 暂停，点击 **Start** 继续。

- 用 **Edit behavior tree** 编辑 [Probability Tree.asset](Probability%20Tree.asset)。修改根节点的阈值，以及子节点打印的数字和返回结果。关闭后重新打开调试窗口会读取最新的图。
- [BehaviorRunner.cs](BehaviorRunner.cs) 负责计时、选分支和执行节点。它把状态发布到 `GraphDebugSession`。[BehaviorExample.cs](BehaviorExample.cs) 使用 `NodeGridElement.Observe(session)` 显示只读调试画布。
- 自己的运行时逻辑可在 Unity 主线程调用 `session.SetState(node, state)`。用 `Clear()` 清除状态，用 `Observe(null)` 解除画布订阅。
