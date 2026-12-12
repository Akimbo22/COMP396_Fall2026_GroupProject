using UnityEngine;
using ModularSciFiPack;

namespace RobotFPSMinimal
{
    [DisallowMultipleComponent]
    public class EnemyRangedShooter : MonoBehaviour
    {
        [Header("Detection")]
        [Min(0.1f)] public float detectionRange = 18f;
        [Range(1f, 360f)] public float fieldOfView = 360f;
        [Tooltip("Include player, walls and other solid obstacles. Trigger colliders are ignored.")]
        public LayerMask lineOfSightMask = ~0;
        [Min(0.05f)] public float targetSearchInterval = 0.25f;
        [Header("Shooting")]
        public Transform muzzle;
        [Min(0f)] public float fallbackMuzzleHeight = 1.2f;
        [Min(1)] public int damage = 10;
        [Min(0.1f)] public float shotInterval = 3f;
        [Min(0f)] public float reactionDelay = 0.5f;
        [Min(0f)] public float shotWindup = 0.2f;
        public bool disableRootMotion = true;
        [Tooltip("Optional: rotate this root toward the target. Leave off if your AI handles rotation.")]
        public bool facePlayer;
        [Min(0f)] public float turnSpeed = 360f;
        [Header("Optional effects")]
        public Animator animator;
        public string shootTrigger = "Shoot";
        public AudioSource audioSource;
        public AudioClip shootSFX;
        public ParticleSystem muzzleFlash;
        public LineRenderer tracer;
        [Min(0.01f)] public float tracerDuration = 0.08f;
        public bool debugLogs = true;
        private SimpleFirstPersonController target;
        private EnemyHealth health;
        private float nextSearch, nextShot, visibleSince, hideTracerAt;
        private bool wasVisible, stopped, pendingShot;
        private float fireAt;
        private int triggerHash;
        private bool hasShootTrigger;
        Vector3 Origin => muzzle != null ? muzzle.position : transform.position + Vector3.up * fallbackMuzzleHeight;

        void Awake()
        {
            health = GetComponent<EnemyHealth>();
            if (health == null) health = GetComponentInParent<EnemyHealth>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator != null && disableRootMotion) animator.applyRootMotion = false;
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            if (audioSource == null) { audioSource = gameObject.AddComponent<AudioSource>(); audioSource.playOnAwake = false; audioSource.spatialBlend = 0.8f; audioSource.maxDistance = 30f; }
            if (debugLogs) Debug.Log($"[EnemyShooter] {name} #{GetInstanceID()}: damage={damage}, interval={shotInterval}, sound={(shootSFX != null ? shootSFX.name : "NOT ASSIGNED")}", this);
            if (animator != null && !string.IsNullOrEmpty(shootTrigger))
                foreach (var p in animator.parameters)
                    if (p.name == shootTrigger && p.type == AnimatorControllerParameterType.Trigger)
                    { triggerHash = p.nameHash; hasShootTrigger = true; break; }
            if (animator == null || animator.runtimeAnimatorController == null)
                Debug.LogWarning($"[EnemyShooter] {name}: missing Animator or Animator Controller. Damage can still work.", this);
            else if (!hasShootTrigger)
                Debug.LogWarning($"[EnemyShooter] {name}: Animator '{animator.name}' has no Trigger named '{shootTrigger}'.", this);
            if (tracer != null) { tracer.useWorldSpace = true; tracer.positionCount = 2; tracer.enabled = false; }
        }

        void Update()
        {
            if (tracer != null && tracer.enabled && Time.time >= hideTracerAt) tracer.enabled = false;
            if (stopped || (health != null && health.IsDead)) { StopShooting(); return; }
            if (Time.timeScale <= 0f) return;
            var run = RunTimer.Instance;
            if (run != null && !run.IsScoring) return;
            if (!RobotPlayerLocator.IsLive(target) && Time.time >= nextSearch)
            {
                nextSearch = Time.time + Mathf.Max(0.05f, targetSearchInterval);
                target = RobotPlayerLocator.FindLivePlayer();
            }
            if (!RobotPlayerLocator.IsLive(target)) { wasVisible = false; pendingShot = false; return; }
            var body = target.GetComponent<CharacterController>();
            Vector3 aim = body != null ? body.bounds.center : target.transform.position + Vector3.up;
            Vector3 direction = aim - Origin;
            if (direction.sqrMagnitude < 0.0001f || direction.magnitude > detectionRange ||
                Vector3.Angle(transform.forward, direction) > fieldOfView * 0.5f || !CanSee(aim))
            { wasVisible = false; pendingShot = false; return; }
            if (!wasVisible)
            {
                visibleSince = Time.time;
                wasVisible = true;
                if (debugLogs) Debug.Log(name + ": detected " + target.name, this);
            }
            if (facePlayer)
            {
                Vector3 flat = aim - transform.position; flat.y = 0f;
                if (flat.sqrMagnitude > 0.0001f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), turnSpeed * Time.deltaTime);
            }
            if (!CanSee(aim)) { pendingShot = false; return; }
            if (!pendingShot)
            {
                if (Time.time < visibleSince + reactionDelay || Time.time < nextShot) return;
                pendingShot = true;
                fireAt = Time.time + Mathf.Max(0f, shotWindup);
                if (hasShootTrigger && animator != null) animator.SetTrigger(triggerHash);
            }
            if (Time.time < fireAt) return;
            pendingShot = false;
            nextShot = Time.time + Mathf.Max(0.1f, shotInterval);
            if (audioSource != null && shootSFX != null) audioSource.PlayOneShot(shootSFX);
            if (muzzleFlash != null) muzzleFlash.Play();
            if (tracer != null)
            {
                tracer.SetPosition(0, Origin); tracer.SetPosition(1, aim);
                tracer.enabled = true; hideTracerAt = Time.time + Mathf.Max(0.01f, tracerDuration);
            }
            Debug.DrawLine(Origin, aim, Color.red, 0.2f);
            target.TakeDamage(Mathf.Max(1, damage), this);
            if (debugLogs) Debug.Log(name + ": fired; player HP " + target.CurrentHP + "/" + target.maxHP, this);
        }

        bool CanSee(Vector3 aim)
        {
            Vector3 delta = aim - Origin;
            float distance = delta.magnitude;
            if (distance < 0.001f) return false;
            var hits = Physics.RaycastAll(Origin, delta / distance, distance + 0.05f, lineOfSightMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform) || (health != null && hit.collider.transform.IsChildOf(health.transform))) continue;
                // First non-self solid collider must belong to our live target.
                return hit.collider.GetComponentInParent<SimpleFirstPersonController>() == target;
            }
            return false;
        }

        [ContextMenu("Test/Play Shoot Animation Only (Play Mode)")]
        private void TestShootAnimation()
        {
            if (!Application.isPlaying) return;
            if (animator == null || !hasShootTrigger)
            {
                Debug.LogWarning($"[EnemyShooter] {name}: cannot test; check Animator and Trigger '{shootTrigger}'.", this);
                return;
            }
            animator.SetTrigger(triggerHash);
            Debug.Log($"[EnemyShooter] {name}: triggered '{shootTrigger}' (animation-only test).", this);
        }
        // Wire another enemy controller's actual death event to this when not using EnemyHealth.
        public void StopShooting()
        {
            stopped = true;
            pendingShot = false;
            wasVisible = false;
            if (tracer != null) tracer.enabled = false;
            enabled = false;
        }
        void OnDisable() { if (tracer != null) tracer.enabled = false; wasVisible = false; pendingShot = false; }
        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.75f, 1f, 0.6f);
            Gizmos.DrawWireSphere(Origin, detectionRange);
        }
    }
}
