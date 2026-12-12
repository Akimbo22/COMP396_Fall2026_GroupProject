using UnityEngine;
using ModularSciFiPack;
namespace RobotFPSMinimal
{
    [DisallowMultipleComponent]
    public class LevelExit : MonoBehaviour
    {
        [Tooltip("Exact next scene name. Leave blank ONLY for the final level.")]
        public string nextScene;
        bool used;
        void OnTriggerEnter(Collider other)
        {
            if (used) return;
            var player = other.GetComponentInParent<SimpleFirstPersonController>();
            if (player == null || player.IsDead || !player.isActiveAndEnabled) return;
            FinishLevel();
        }
        // Connect an existing exit event to this rather than loading the next scene directly.
        public void FinishLevel()
        {
            if (used) return;
            if (RunTimer.Instance == null) { Debug.LogError("No RunTimer in scene. Add it to a root GameObject in Level 1.", this); return; }
            used = RunTimer.Instance.CompleteLevel(nextScene);
        }
    }
}
