# 04 自定义图样式

在 Unity 打开 **Tools > SugarNode > Examples > 04 Theme > Open Neon Harbor**。用同一菜单下的 **Open Unity default** 在同一张灯光图上恢复 Unity 风格，方便比较网格、工具栏、底栏和节点的外观。

- [NeonHarbor.uss](NeonHarbor.uss) 覆盖颜色变量、网格间距、面板布局、节点圆角、字体和端口边框。把自己的 USS 放入项目后，通过底栏 **View > Theme > Load USS…** 加载，或选择 **Restore default** 清除。
- [ThemeExample.cs](ThemeExample.cs) 展示用脚本切换样式。调用 `NodeEditorWindow.OpenGraph(graph)?.SetCustomStyle(styleSheet)` 应用一份 USS，传入 `null` 恢复默认。
- [ThemeSignalNode.cs](ThemeSignalNode.cs) 和 [ThemeMixerNode.cs](ThemeMixerNode.cs) 展示 `NodeColor` 和 `NodeWidth`。这些 Attribute 可以为特定节点类设置强调色和宽度。
