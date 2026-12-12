using UnityEngine;
using ModularSciFiPack;
namespace RobotFPSMinimal
{
    [DisallowMultipleComponent]
    public class Pickup : MonoBehaviour
    {
        // Preserve existing serialized enum values; append Ammo rather than inserting it.
        public enum PickupKind { Collectible = 0, Health = 1, SpeedBoost = 2, DamageBoost = 3, Ammo = 4 }
        public PickupKind kind;
        [Tooltip("Collectible units, health restored, or ammo rounds added, depending on Kind.")]
        [Min(1)] public int amount = 1;
        [Min(1f)] public float multiplier = 1.5f;
        [Min(0.1f)] public float duration = 10f;
        public AudioClip pickupSFX;
        [Range(0f,1f)] public float volume = 1f;
        [Tooltip("Collectible points per unit. -1 uses RunTimer's default; 0 awards no points.")]
        [Min(-1)] public int pointsPerItem = -1;
        bool collected;
        void OnTriggerEnter(Collider other)
        {
            if (collected || Time.timeScale <= 0f) return;
            var player = other.GetComponentInParent<SimpleFirstPersonController>();
            if (player == null || player.IsDead || !player.isActiveAndEnabled) return;
            var run = RunTimer.Instance;
            if (run != null && !run.IsScoring) return;
            if (kind == PickupKind.Collectible && (run == null || !run.IsScoring))
            {
                if (run == null) Debug.LogWarning("Pickup: Add RunTimer to a root object in the first gameplay scene.", this);
                return;
            }
            int count = Mathf.Max(1, amount);
            switch (kind)
            {
                case PickupKind.Health: if (!player.Heal(count)) return; break;
                case PickupKind.Ammo: if (!player.AddAmmo(count)) return; break;
                case PickupKind.Collectible:
                    // Player already increments RunTimer's count and default points; never count twice.
                    player.AddCollectible(count);
                    if (pointsPerItem >= 0) run.AdjustCollectiblePoints(count * (pointsPerItem - Mathf.Max(0, run.defaultPointsPerCollectible)));
                    break;
                case PickupKind.SpeedBoost: player.ApplySpeedBoost(multiplier, duration); break;
                case PickupKind.DamageBoost: player.ApplyDamageBoost(multiplier, duration); break;
            }
            collected = true;
            // Disable immediately to prevent further trigger callbacks before Destroy.
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (pickupSFX != null) AudioSource.PlayClipAtPoint(pickupSFX, transform.position, volume);
            Destroy(gameObject);
        }
    }
}
