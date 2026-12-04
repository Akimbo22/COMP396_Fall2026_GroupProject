using Unity.Behavior;
using UnityEngine;

public class BasicEnemy : MonoBehaviour
{
    [SerializeField] private BehaviorGraph _graph;
    [SerializeField] private GameObjectEventChannel _goEventChannel;

    private void Awake()
    {
        _graph = GetComponent<BehaviorGraphAgent>().Graph;
        _goEventChannel.OnEventRaised += UpdateGraphReferences;
    }

    private void OnDisable()
    {
        _goEventChannel.OnEventRaised -= UpdateGraphReferences;
    }

    private void UpdateGraphReferences(GameObject goRef)
    {
        _graph.BlackboardReference.SetVariableValue("EnemyReference", goRef);
    }
}
