using System;
using Unity.Behavior;
using UnityEngine;

[Serializable, Unity.Properties.GeneratePropertyBag]
[Condition(name: "OnTriggerExit", story: "[Enemy] exits [Agent] [Trigger]", category: "Conditions", id: "8aca3bcfc6f1a3862ecdc5a9f86d4f4a")]
public partial class OnTriggerExitCondition : Condition
{
    [SerializeReference] public BlackboardVariable<GameObject> Enemy;
    [SerializeReference] public BlackboardVariable<GameObject> Agent;
    [SerializeReference] public BlackboardVariable<BoxCollider> Trigger;

    public override bool IsTrue()
    {
        return true;
    }

    public override void OnStart()
    {
    }

    public override void OnEnd()
    {
    }
}
