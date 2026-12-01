using UnityEngine;

public class Test : MonoBehaviour
{
    public M_DialogueGraph m_DialogueGraph;
    void Start()
    {
        if (m_DialogueGraph == null)
            return;

        m_DialogueGraph.TryBuildAllRuntimeCache();
        foreach (var node in m_DialogueGraph.Nodes)
        {
            Debug.Log(node.name);
        }
    }
}
