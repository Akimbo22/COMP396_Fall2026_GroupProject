using System;
using Unity.Behavior;
using UnityEngine;
using Unity.Properties;

#if UNITY_EDITOR
[CreateAssetMenu(menuName = "Behavior/Event Channels/EnemyDetected")]
#endif
[Serializable, GeneratePropertyBag]
[EventChannelDescription(name: "EnemyDetected", message: "[Agent] has spotted [Enemy]", category: "Events", id: "1c83ad9e5097255115e8be1e1866d121")]
public sealed partial class EnemyDetected : EventChannel<GameObject, GameObject> { }

