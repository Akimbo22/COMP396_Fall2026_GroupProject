using UnityEngine;
using UnityEngine.Events;
using ModularSciFiPack;
namespace RobotFPSMinimal
{
    [DisallowMultipleComponent]
    public class EnemyHealth : MonoBehaviour
    {
        [Min(1)] public int maxHP = 100;
        public int CurrentHP { get; private set; }
        [Header("Diagnostics")]
        public bool debugHealth = true;
        public bool disableRootMotion = true;
        [Tooltip("Optional despawn after death; off preserves existing scene/pooling logic.")]
        public bool despawnAfterDeath = false;
        [Min(0f)] public float deathDespawnDelay = 3f;
        public bool IsDead { get; private set; }
        [Header("Optional animation")]
        public Animator animator;
        public string hitTrigger = "Hit", deathBool = "Dead";
        [Header("Optional attack event")]
        public SimpleFirstPersonController player;
        [Min(1)] public int attackDamage = 15;
        [Tooltip("Off prevents the old melee animation event from stacking with ranged shots.")]
        public bool allowMeleeAlongsideRanged = false;
        [Min(0.1f)] public float attackRange = 2f;
        [Header("On death")]
        public Behaviour[] disableOnDeath;
        public Collider[] disableColliders;
        public UnityEvent onHit = new UnityEvent(), onDeath = new UnityEvent();
        public AudioSource audioSource;
        public AudioClip hitSFX, deathSFX, attackSFX;
        void Awake()
        {
            CurrentHP = Mathf.Max(1, maxHP);
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator != null && disableRootMotion) animator.applyRootMotion = false;
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            if (audioSource == null) { audioSource = gameObject.AddComponent<AudioSource>(); audioSource.playOnAwake = false; audioSource.spatialBlend = 0.8f; audioSource.maxDistance = 30f; }
            if (debugHealth)
            {
                Debug.Log($"[EnemyHealth] {name}: spawned HP {CurrentHP}/{maxHP}", this);
                if (animator == null || animator.runtimeAnimatorController == null)
                    Debug.LogWarning($"[EnemyHealth] {name}: assign a model Animator with a controller.", this);
                else
                {
                    if (!HasParameter(hitTrigger, AnimatorControllerParameterType.Trigger)) Debug.LogWarning($"[EnemyHealth] {name}: missing Trigger '{hitTrigger}'.", this);
                    if (!HasParameter(deathBool, AnimatorControllerParameterType.Bool)) Debug.LogWarning($"[EnemyHealth] {name}: missing Bool '{deathBool}'.", this);
                }
            }
        }
        public void TakeDamage(int amount)
        {
            if (IsDead || amount <= 0) return;
            int before = CurrentHP;
            CurrentHP = Mathf.Max(0, CurrentHP - amount);
            if (debugHealth) Debug.Log($"[EnemyHealth] {name}: damage {amount}, HP {before} -> {CurrentHP}/{maxHP}", this);
            if (CurrentHP > 0)
            {
                if (animator != null && HasParameter(hitTrigger, AnimatorControllerParameterType.Trigger)) animator.SetTrigger(hitTrigger);
                Play(hitSFX); onHit.Invoke(); return;
            }
            IsDead = true;
            if (animator != null)
            {
                if (HasParameter(hitTrigger, AnimatorControllerParameterType.Trigger)) animator.ResetTrigger(hitTrigger);
                if (HasParameter(deathBool, AnimatorControllerParameterType.Bool)) animator.SetBool(deathBool, true);
            }
            foreach (var shooter in GetComponentsInChildren<EnemyRangedShooter>(true)) shooter.StopShooting();
            if (disableOnDeath != null) foreach (var b in disableOnDeath) if (b != null && b != this && b != animator && b != audioSource) b.enabled = false;
            if (disableColliders != null) foreach (var c in disableColliders) if (c != null) c.enabled = false;
            Play(deathSFX); onDeath.Invoke();
            if (despawnAfterDeath) Destroy(gameObject, Mathf.Max(deathDespawnDelay, deathSFX != null ? deathSFX.length : 0f));
        }
        [ContextMenu("Test/Take 25 Damage (Play Mode)")]
        private void TestDamage()
        {
            if (Application.isPlaying) TakeDamage(25);
        }
        [ContextMenu("Test/Print Current Health (Play Mode)")]
        private void PrintHealth()
        {
            if (Application.isPlaying) Debug.Log($"[EnemyHealth] {name}: HP {CurrentHP}/{maxHP}, dead={IsDead}", this);
        }
        // Call once at the actual impact frame from your existing enemy AI/animation event.
        public void AttackPlayer()
        {
            if (IsDead) return;
            if (!allowMeleeAlongsideRanged)
                foreach (var shooter in GetComponentsInChildren<EnemyRangedShooter>())
                    if (shooter.isActiveAndEnabled) return;
            if (player == null) player = FindFirstObjectByType<SimpleFirstPersonController>();
            if (player == null || player.IsDead || Vector3.Distance(transform.position, player.transform.position) > attackRange) return;
            player.TakeDamage(attackDamage, this); Play(attackSFX);
        }
        bool HasParameter(string name, AnimatorControllerParameterType type)
        { if (animator == null || animator.runtimeAnimatorController == null) return false; foreach (var p in animator.parameters) if (p.name == name && p.type == type) return true; return false; }
        void Play(AudioClip clip) { if (audioSource != null && clip != null) audioSource.PlayOneShot(clip); }
    }
}
