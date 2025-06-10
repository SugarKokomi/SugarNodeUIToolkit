#define SugarNode
using System.Collections.Generic;

namespace SugarNode
{
    public interface INode
    {
        IPort GetPort(string guid);
        IEnumerable<string> GetAllPortsGUID();
    }
}