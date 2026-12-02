using System;
namespace SugarNode
{
    /// <summary>
    /// 限制图可包含的节点类型，也允许这些类型的具体派生节点。
    /// <para>Restricts the graph to the allowed node types and their concrete subclasses.</para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = true)]
    public sealed class OnlyAllowNodeAttribute : Attribute
    {
        public Type nodeType;

        /// <summary>
        /// 为图声明一个允许的节点类型。
        /// <para>Declares an allowed node type for the graph.</para>
        /// </summary>
        public OnlyAllowNodeAttribute(Type nodeType)
        {
            this.nodeType = nodeType;
        }
    }
}
