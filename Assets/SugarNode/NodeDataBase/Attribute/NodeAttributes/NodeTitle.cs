using System;
using UnityEngine;
namespace SugarNode
{
    /// <summary>
    /// 指定新节点的默认名称。
    /// <para>Sets the default name for newly created nodes.</para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
    public sealed class NodeDefaultNameAttribute : Attribute
    {
        public string name;

        /// <summary>
        /// 定义创建节点时使用的名称。
        /// <para>Defines the name assigned when a node is created.</para>
        /// </summary>
        public NodeDefaultNameAttribute(string name = "")
        {
            this.name = name;
        }
    }
}
