using System;
namespace SugarNode
{
    /// <summary>
    /// 限制图中某类节点的数量。编辑器会补齐最低数量，可设置 <c>maxNum</c> 限制新增。
    /// <para>Constrains the count of a node type. The editor fills the minimum, and <c>maxNum</c> can cap additions.</para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = true)]
    public class RequiredNodeAttribute : Attribute
    {
        public Type nodeType;
        public uint minNum = 1;
        public uint maxNum = uint.MaxValue;

        /// <summary>
        /// 声明需要保留的节点类型及其最低数量。
        /// <para>Declares a required node type and its minimum count.</para>
        /// </summary>
        public RequiredNodeAttribute(Type nodeType, uint minNum = 1)
        {
            this.nodeType = nodeType;
            this.minNum = minNum;
        }
    }
}
