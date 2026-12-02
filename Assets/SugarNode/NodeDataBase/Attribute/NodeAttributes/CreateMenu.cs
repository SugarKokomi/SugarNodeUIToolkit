using System;
namespace SugarNode
{
    /// <summary>
    /// 指定节点在编辑器创建菜单中的分组和名称。用斜杠分隔分组。
    /// <para>Sets the node's group and name in the editor creation menu. Use slashes to separate groups.</para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class CreateMenuAttribute : Attribute
    {
        public string menuPath;

        /// <summary>
        /// 指定节点的创建菜单路径。
        /// <para>Sets the creation menu path for this node.</para>
        /// </summary>
        public CreateMenuAttribute(string menuPath)
        {
            this.menuPath = menuPath;
        }
    }
}
