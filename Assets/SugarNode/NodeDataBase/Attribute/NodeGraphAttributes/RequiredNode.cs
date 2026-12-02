using System;
namespace SugarNode
{
    /// <summary>
    /// <para> 强制某个NodeGraph必须拥有某些节点 </para>
    /// <para> SugarNode 编辑器创建或打开图时补齐，并阻止将该类型的节点删到最低数量以下。 </para>
    /// <para> 抽象类型可由图允许的具体子类满足。 </para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = true)]
    public class RequiredNodeAttribute : Attribute
    {
        public Type nodeType;
        public uint minNum = 1;
        public RequiredNodeAttribute(Type nodeType, uint minNum = 1)
        {
            this.nodeType = nodeType;
            this.minNum = minNum;
        }
    }
}
