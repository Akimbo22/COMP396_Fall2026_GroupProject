using UnityEngine;

namespace RobotFPSMinimal
{
    [DisallowMultipleComponent]
    public class EnemyScoreAward : MonoBehaviour
    {
        [Min(0)] public int points = 100;
        [Tooltip("Optional. Leave empty to find EnemyHealth on this object. For other enemy systems, wire their death event to AwardScore instead.")]
        [SerializeField] private EnemyHealth enemy;
        private bool awarded;

        private void Awake()
        {
            if (enemy == null) enemy = GetComponent<EnemyHealth>();
        }

        private void OnEnable()
        {
            if (enemy != null) enemy.onDeath.AddListener(Award);
        }

        private void OnDisable()
        {
            if (enemy != null) enemy.onDeath.RemoveListener(Award);
        }

        // Also available for existing Inspector event bindings.
        public void Award() { AwardScore(); }

        // Call from the actual death event, never from the damage/hit event.
        public void AwardScore()
        {
            if (awarded || (enemy != null && !enemy.IsDead)) return;
            var run = RunTimer.Instance;
            if (run == null || !run.IsScoring) return;
            awarded = true;
            run.RecordEnemyDefeat(Mathf.Max(0, points));
        }
    }
}
