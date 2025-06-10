using UnityEngine;
using System.Linq;
using System.Collections.Generic;
using SugarNode;
using System;

public class Test : MonoBehaviour
{
    void Start()
    {
        var obj = new ChildClass();
        obj.DoSomeThing();
        ((BaseClass)obj).DoSomeThing();

        BaseClass baseClass = obj;

        ICanDoSomeThing canDoSomeThing;
        canDoSomeThing = baseClass;

        canDoSomeThing.DoSomeThing();
    }
}

public interface ICanDoSomeThing
{
    void DoSomeThing();
}
public abstract class BaseClass : ICanDoSomeThing
{
    public virtual void DoSomeThing()
    {
        Debug.Log(nameof(BaseClass));
    }
}
public class ParentClass : BaseClass
{
    public override void DoSomeThing()
    {
        Debug.Log(nameof(ParentClass));
    }
}
public class ChildClass : ParentClass
{
    public override void DoSomeThing()
    {

        Debug.Log(nameof(ChildClass));
    }
}