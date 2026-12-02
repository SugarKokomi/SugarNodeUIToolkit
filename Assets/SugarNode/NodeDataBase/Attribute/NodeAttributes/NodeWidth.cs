using System;
namespace SugarNode
{
    /// <summary>
    /// 指定节点卡片在画布 100% 缩放时的宽度。
    /// <para>Sets the node card width at 100% canvas zoom.</para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
    public sealed class NodeWidthAttribute : Attribute
    {
        public float width;

        /// <summary>
        /// 用 UI Toolkit 布局点设置宽度。无效值使用默认宽度。
        /// <para>Sets the width in UI Toolkit layout points. Invalid values use the default width.</para>
        /// </summary>
        public NodeWidthAttribute(float width)
        {
            this.width = width;
        }
    }
}
