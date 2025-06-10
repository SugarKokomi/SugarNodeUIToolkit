using System.Collections.Generic;

namespace SugarNode
{
    public enum PortDirection { Input, Output }
    public interface IPort
    {
        string GetGUID();
        PortDirection PortDirection { get; }
        string ConnectionWith(string guid);
        string DisConnectionWith(string guid);
        IEnumerable<IEdge> GetEdges();
    }
}