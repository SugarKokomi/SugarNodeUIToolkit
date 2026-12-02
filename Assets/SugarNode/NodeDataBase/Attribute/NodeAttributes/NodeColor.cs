using System;
using UnityEngine;
namespace SugarNode
{
    /// <summary>
    /// 设置节点标题区域的强调色。
    /// <para>Sets the accent color used in the node header.</para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
    public sealed class NodeColorAttribute : Attribute
    {
        public Color color = Color.white;

        /// <summary>
        /// 使用 0 到 1 的 RGB 分量设置节点强调色。
        /// <para>Sets the node accent color using RGB components from 0 to 1.</para>
        /// </summary>
        public NodeColorAttribute(float r, float g, float b) => this.color = new Color(r, g, b);

        /// <summary>
        /// 使用 0 到 255 的 RGB 分量设置节点强调色。
        /// <para>Sets the node accent color using RGB components from 0 to 255.</para>
        /// </summary>
        public NodeColorAttribute(uint r, uint g, uint b) => this.color = new Color(r / 255f, g / 255f, b / 255f);
    }
}
