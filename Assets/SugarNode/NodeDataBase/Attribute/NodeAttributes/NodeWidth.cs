using System;
namespace SugarNode
{
    /// <summary> 用于修改节点的宽度 </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
    public sealed class NodeWidthAttribute : Attribute
    {
        public float width;
        /// <summary>
        /// 指定画布在 100% 缩放时的节点宽度。
        /// </summary>
        /// <param name="width">UI Toolkit 布局点数。非正数使用默认宽度。</param>
        public NodeWidthAttribute(float width)
        {
            this.width = width;
        }
    }
}
