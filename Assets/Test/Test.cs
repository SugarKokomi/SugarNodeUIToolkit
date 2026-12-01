using UnityEngine;
using System.Linq;
using System.Collections.Generic;
using SugarNode;
using System;

// [ExecuteInEditMode]
public class Test : MonoBehaviour
{
    public List<MyClass2222> list;

    public M_DialogueGraph m_DialogueGraph;
    // public MyClass2222 item => list[1];
    void Start()
    {
        m_DialogueGraph.TryBuildAllRuntimeCache();
        foreach (var _node in m_DialogueGraph.Nodes)
        {
            Debug.Log(_node.name);
        }
        var node0 = (m_DialogueGraph.Nodes as List<Node>)[0];
        var node1 = (m_DialogueGraph.Nodes as List<Node>)[1];
        var node2 = (m_DialogueGraph.Nodes as List<Node>)[2];
        Debug.Log(node1.GetValue(node2.DefaultInput.Connection));
    }
}
[Serializable]
public class FadeBranch : OutputPort<bool>//任务失败的分支。传出一个bool值，标记游玩时是否死亡过一次
{
    public bool taskFail = false;
    void Dosomething()
    {
        if (taskFail)
            Debug.Log("游戏失败");
    }
}
[Serializable]
public class MyClass2222
{
    public string sdouhaiu;
    public MyClass2222()
    {
        Debug.Log("wyoiufgwiuofg");
    }
    ~MyClass2222()
    {
        Debug.Log("this instance was destroy");
    }
}