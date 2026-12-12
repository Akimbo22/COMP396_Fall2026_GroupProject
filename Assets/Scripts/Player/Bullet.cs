using UnityEngine;
using ModularSciFiPack;
using RobotFPSMinimal;

public class Bullet : MonoBehaviour
{
    [Header("Bullet Settings")]
    [SerializeField] private float bulletLifetime = 5f;

    [Header("Optional Effects")]
    [SerializeField] private GameObject impactEffect;
    [SerializeField] private float impactEffectLifetime = 2f;

    [Header("Debugging")]
    [SerializeField] private bool debugLogs = true;

    private bool hasCollided;

    private void Start()
    {
        Destroy(gameObject, bulletLifetime);

        if (debugLogs)
            Debug.Log("[Bullet] Spawned successfully", this);
    }

    private void OnCollisionEnter(Collision hitObject)
    {
        if (hasCollided)
            return;

        Collider hitCollider = hitObject.collider;
        GameObject target = hitCollider.gameObject;

        if (debugLogs)
            Debug.Log("[Bullet] Collided with: " + target.name, this);

        // Ignore collisions with the player.
        if (hitCollider.GetComponentInParent
            <SimpleFirstPersonController>() != null)
        {
            Collider bulletCollider = GetComponent<Collider>();

            if (bulletCollider != null)
                Physics.IgnoreCollision(bulletCollider, hitCollider);

            return;
        }

        // Identify enemies even if their collider is on a child.
        EnemyHealth enemy =
            hitCollider.GetComponentInParent<EnemyHealth>();

        bool hitEnemy = enemy != null ||
                        target.CompareTag("Enemy") ||
                        target.CompareTag("Boss");

        bool hitGround = target.CompareTag("Ground");

        // Preserve the original collision filtering.
        if (!hitEnemy && !hitGround)
            return;

        hasCollided = true;

        // Optional impact particles.
        if (impactEffect != null && hitObject.contactCount > 0)
        {
            ContactPoint contact = hitObject.GetContact(0);

            GameObject effect = Instantiate(
                impactEffect,
                contact.point,
                Quaternion.LookRotation(contact.normal)
            );

            Destroy(effect, impactEffectLifetime);
        }

        // The player controller already handles damage.
        // Never destroy the enemy directly here.

        Destroy(gameObject);
    }
}