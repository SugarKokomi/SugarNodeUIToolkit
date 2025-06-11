using System.Collections.Generic;

namespace SugarNode
{
    public enum PortDirection { Input, Output }
    public interface IPort
    {
        string PortGUID{ get; }
        PortDirection PortDirection { get; }
        IEnumerable<IEdge> GetAllConnections();
        bool ConnectedTo(string guid);
        bool DisonnectedTo(string guid);
        bool IsConnectedTo(string guid);
    }
}