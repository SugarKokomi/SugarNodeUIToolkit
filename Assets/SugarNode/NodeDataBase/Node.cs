using System.Collections.Generic;

namespace SugarNode
{
    public interface INode
    {
        IPort GetPort(string guid);
        IEnumerable<string> GetAllPortsGUID();
        bool SetValue(string propertyName, object value);
        object GetValue(string propertyName);
    }
}