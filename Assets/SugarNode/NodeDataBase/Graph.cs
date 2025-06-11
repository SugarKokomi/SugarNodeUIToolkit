using System.Collections.Generic;
using System;

namespace SugarNode
{
    public interface IGraph<T> where T : INode
    {
        IEnumerable<T> GetAllNodes();
        T AddNode(Type nodeType);
        bool RemoveNode(T node);
        void SaveSelf();
    }
}