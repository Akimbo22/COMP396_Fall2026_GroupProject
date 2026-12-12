using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using ModularSciFiPack;

namespace RobotFPSMinimal
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyHealth), typeof(EnemyScoreAward))]
    public sealed class MainframeRegularEnemy : MonoBehaviour
    {
        [Header("Detection")]
        [Min(0.1f)] public float activationRange = 15f;
        public bool requireSightToActivate = true;
        public bool alertWhenHit = true;
        public LayerMask sightMask = ~0;
        public float turnSpeed = 180f;
        public float modelYawOffset = 0f;
        public Transform muzzle;
        public Animator modelAnimator;
        [Header("Damage hitbox")]
        public CapsuleCollider damageHitbox;
        public bool maintainCombatHitbox = true;
        [Header("Movement")]
        public bool enableMovement = true;
        public NavMeshAgent navigationAgent;
        [Min(0.1f)] public float phaseOneMoveSpeed = 2.5f;
        [Min(0.1f)] public float phaseTwoMoveSpeed = 3.5f;
        [Min(1f)] public float preferredCombatDistance = 4f;
        [Min(0.1f)] public float destinationRefresh = 0.25f;
        [Header("Combat")]
        [Min(0.1f)] public float attackRange = 18f;
        [Min(1)] public int burstShots = 2, overdriveBurstShots = 3;
        public float burstWindup = 0.65f, burstSpacing = 0.22f, chargeWindup = 1.5f, pulseWindup = 1.1f;
        public int burstDamage = 5, chargeDamage = 12, pulseDamage = 10;
        public float pulseRadius = 3f, pulseHeightTolerance = 2.5f, chargeHitRadius = 0.55f;
        public float normalRecovery = 2f, overdriveRecovery = 1.3f;
        public bool enableOverdrive = false;
        [Range(0.01f, 0.99f)] public float phaseTwoAt = 0.5f;
        [Min(0.1f)] public float deathAnimationSeconds = 2.2f;
        [Header("Animation state names")]
        public string idleState = "Base Layer.Idle", runState = "Base Layer.Run", burstState = "Base Layer.Burst", chargeState = "Base Layer.Charge", pulseState = "Base Layer.Pulse", deathState = "Base Layer.Death";
        [Header("Audio and effects")]
        public AudioSource sfxSource;
        public AudioClip burstSFX, chargeSFX, pulseSFX, phaseSFX;
        public Material beamMaterial;
        [Header("Debug")]
        public bool debugLogs = false;

        enum Stage { Dormant, Combat, Dying }
        Stage stage;
        EnemyHealth health;
        SimpleFirstPersonController player;
        Coroutine attacks;
        int phase = 1, attackIndex;
        string attackLabel = "STANDBY";
        float nextSearch, nextDestination;
        bool movementWarning, hitAlert;
        LineRenderer effect;
        Material ownedMaterial;
        readonly System.Collections.Generic.HashSet<string> missingStates = new System.Collections.Generic.HashSet<string>();
        static readonly Color Red = new Color(1f, 0.28f, 0.22f), Gold = new Color(1f, 0.76f, 0.33f);

        void Awake()
        {
            health = GetComponent<EnemyHealth>();
            if (modelAnimator == null) modelAnimator = GetComponentInChildren<Animator>(true);
            if (modelAnimator != null)
            {
                modelAnimator.enabled = true;
                modelAnimator.applyRootMotion = false;
                modelAnimator.speed = 1f;
                modelAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            health.despawnAfterDeath = true;
            health.deathDespawnDelay = Mathf.Max(health.deathDespawnDelay, deathAnimationSeconds);
            health.allowMeleeAlongsideRanged = false;
            health.attackDamage = 0;
            health.hitTrigger = "";
            health.deathBool = "";
            foreach (var shooter in GetComponentsInChildren<EnemyRangedShooter>(true)) shooter.enabled = false;
            EnsureDamageHitbox();
            if (navigationAgent == null) navigationAgent = GetComponent<NavMeshAgent>();
            if (navigationAgent != null)
            {
                navigationAgent.updateRotation = false;
                navigationAgent.updatePosition = true;
                navigationAgent.autoBraking = true;
                StopMovement();
            }
            if (sfxSource == null) sfxSource = GetComponent<AudioSource>();
            if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            CreateEffect();
        }
        void Start()
        {
            StopMovement();
            if (!health.IsDead) PlayState(idleState);
        }
        void EnsureDamageHitbox()
        {
            if (damageHitbox == null || damageHitbox.gameObject != gameObject)
                damageHitbox = GetComponent<CapsuleCollider>();
            if (damageHitbox == null)
            {
                damageHitbox = gameObject.AddComponent<CapsuleCollider>();
                Bounds b = new Bounds(Vector3.up, new Vector3(1f, 2f, 1f));
                bool found = false;
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled || (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer))) continue;
                    Bounds w = r.bounds;
                    for (int x=-1;x<=1;x+=2) for(int y=-1;y<=1;y+=2) for(int z=-1;z<=1;z+=2)
                    {
                        Vector3 v=transform.InverseTransformPoint(w.center+Vector3.Scale(w.extents,new Vector3(x,y,z)));
                        if (!found) { b=new Bounds(v,Vector3.zero); found=true; } else b.Encapsulate(v);
                    }
                }
                damageHitbox.center=b.center; damageHitbox.direction=1;
                damageHitbox.radius=Mathf.Max(0.05f,Mathf.Max(b.extents.x,b.extents.z));
                damageHitbox.height=Mathf.Max(damageHitbox.radius*2f,b.size.y);
                if (debugLogs) Debug.LogWarning("[RegularSentinel] Missing damage hitbox recreated. Verify its fit in the Inspector.",this);
            }
            damageHitbox.isTrigger=false;
            damageHitbox.enabled=true;
        }
        void OnEnable()
        {
            if (health == null) return;
            health.onDeath.AddListener(OnEnemyDeath);
            health.onHit.AddListener(OnEnemyHit);
        }
        void OnDisable()
        {
            if (health != null)
            {
                health.onDeath.RemoveListener(OnEnemyDeath);
                health.onHit.RemoveListener(OnEnemyHit);
            }
            StopAllCoroutines(); attacks = null;
            StopMovement(); HideEffect();
            if (stage == Stage.Combat) stage = Stage.Dormant;
        }
        void OnDestroy() { if (ownedMaterial != null) Destroy(ownedMaterial); }
        void OnEnemyHit() { if (alertWhenHit) hitAlert = true; }
        void Update()
        {
            if (health == null || stage == Stage.Dying) return;
            if (health.IsDead) { OnEnemyDeath(); return; }
            if (maintainCombatHitbox && damageHitbox != null && (!damageHitbox.enabled || damageHitbox.isTrigger))
            {
                damageHitbox.isTrigger = false;
                damageHitbox.enabled = true;
            }
            if (Time.timeScale <= 0f) return;
            if (player != null && (player.IsDead || !player.isActiveAndEnabled))
            {
                player = null;
                if (stage == Stage.Combat) ResetCombat();
            }
            if (player == null && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 0.3f;
                var cam = Camera.main;
                if (cam != null) player = cam.GetComponentInParent<SimpleFirstPersonController>();
                if (player == null || player.IsDead || !player.isActiveAndEnabled)
                {
                    player = null;
                    foreach (var candidate in FindObjectsByType<SimpleFirstPersonController>(FindObjectsSortMode.None))
                    {
                        if (!candidate.IsDead && candidate.isActiveAndEnabled) { player = candidate; break; }
                    }
                }
            }
            if (player == null)
            {
                if (stage == Stage.Combat) ResetCombat();
                return;
            }
            if (stage == Stage.Dormant)
            {
                if (hitAlert || (Vector3.Distance(transform.position, PlayerPoint()) <= activationRange && (!requireSightToActivate || ClearSight(PlayerPoint()))))
                    StartCombat();
                return;
            }
            if (enableOverdrive && phase == 1 && health.CurrentHP <= Mathf.Max(1, health.maxHP) * Mathf.Clamp01(phaseTwoAt))
            {
                phase = 2; Play(phaseSFX);
            }
            bool navigating = navigationAgent != null && navigationAgent.isActiveAndEnabled && navigationAgent.isOnNavMesh && !navigationAgent.isStopped && navigationAgent.velocity.sqrMagnitude > 0.04f;
            if (!navigating && attackLabel != "CHARGED LASER / AIM LOCKED") Face(PlayerPoint());
        }
        void StartCombat()
        {
            if (health.IsDead || player == null || player.IsDead || stage != Stage.Dormant) return;
            hitAlert = false;
            stage = Stage.Combat;
            StopMovement();
            FaceInstant(PlayerPoint());
            PlayState(idleState);
            attacks = StartCoroutine(AttackLoop());
            if (debugLogs) Debug.Log("[RegularSentinel] Combat started.", this);
        }
        void ResetCombat()
        {
            if (attacks != null) StopCoroutine(attacks);
            attacks = null;
            stage = Stage.Dormant;
            attackLabel = "STANDBY";
            StopMovement(); HideEffect(); PlayState(idleState);
        }
        [ContextMenu("Test/Print enemy status")]
        void PrintStatus()
        {
            if (health == null) health = GetComponent<EnemyHealth>();
            Debug.Log($"[RegularSentinel] Stage={stage}, HP={health.CurrentHP}/{health.maxHP}, hitbox={(damageHitbox != null && damageHitbox.enabled)}, animator={(modelAnimator != null && modelAnimator.runtimeAnimatorController != null)}, navmesh={(navigationAgent != null && navigationAgent.isActiveAndEnabled && navigationAgent.isOnNavMesh)}", this);
        }
        bool CanNavigate()
        {
            if (!enableMovement) return false;
            bool ready = navigationAgent != null && navigationAgent.isActiveAndEnabled && navigationAgent.isOnNavMesh;
            if (!ready && !movementWarning)
            {
                movementWarning = true;
                Debug.LogWarning("[RegularSentinel] Movement unavailable. Add a NavMeshAgent on the enemy root and place it on a baked NavMesh. Stationary attacks remain enabled.", this);
            }
            return ready;
        }
        void StopMovement()
        {
            nextDestination = 0f;
            if (navigationAgent == null || !navigationAgent.isActiveAndEnabled || !navigationAgent.isOnNavMesh) return;
            navigationAgent.isStopped = true;
            navigationAgent.ResetPath();
        }
        void Reposition()
        {
            if (stage != Stage.Combat || health.IsDead || player == null || player.IsDead || !CanNavigate())
            {
                StopMovement(); PlayState(idleState); return;
            }
            Vector3 target = player.transform.position;
            bool sight = ClearSight(PlayerPoint());
            float preferred = Mathf.Clamp(preferredCombatDistance, 1f, Mathf.Max(1f, attackRange * 0.8f));
            if (sight && HorizontalDistance(target, transform.position) <= preferred + 0.25f && CanAttack())
            {
                StopMovement(); PlayState(idleState); return;
            }
            navigationAgent.speed = Mathf.Max(0.1f, phase == 2 ? phaseTwoMoveSpeed : phaseOneMoveSpeed);
            navigationAgent.stoppingDistance = sight ? preferred : 0.8f;
            if (Time.time >= nextDestination)
            {
                nextDestination = Time.time + Mathf.Max(0.1f, destinationRefresh);
                if (NavMesh.SamplePosition(target, out NavMeshHit sample, 2.5f, new NavMeshQueryFilter { agentTypeID = navigationAgent.agentTypeID, areaMask = navigationAgent.areaMask }))
                {
                    navigationAgent.isStopped = false;
                    if (!navigationAgent.SetDestination(sample.position)) StopMovement();
                }
                else StopMovement();
            }
            bool moving = !navigationAgent.isStopped && navigationAgent.velocity.sqrMagnitude > 0.04f;
            if (moving)
            {
                // Face the travel direction on bends; attack facing resumes when stopped.
                Face(transform.position + navigationAgent.velocity);
                PlayState(runState);
            }
            else PlayState(idleState);
        }
        IEnumerator RepositionFor(float duration)
        {
            float end = Time.time + duration;
            while (stage == Stage.Combat && !health.IsDead && player != null && !player.IsDead && Time.time < end)
            {
                Reposition();
                yield return null;
            }
        }
        IEnumerator AttackLoop()
        {
            yield return RepositionFor(0.7f);
            while (stage == Stage.Combat && !health.IsDead && player != null && !player.IsDead)
            {
                if (!CanAttack() || !ClearSight(PlayerPoint()))
                {
                    attackLabel = "PURSUIT / TAKE COVER";
                    yield return RepositionFor(0.35f); continue;
                }
                StopMovement();
                FaceInstant(PlayerPoint());
                int choice = attackIndex++ % 3;
                float distance = HorizontalDistance(PlayerPoint(), transform.position);
                // Save the close-range pulse for a nearby player rather than wasting it at range.
                if (choice == 2 && distance > pulseRadius) choice = 0;
                if (choice == 0) yield return Burst();
                else if (choice == 1) yield return Charge();
                else yield return Pulse();
                HideEffect(); attackLabel = "REPOSITIONING / RECHARGING"; PlayState(idleState);
                yield return RepositionFor(Mathf.Max(0.2f, phase == 2 ? overdriveRecovery : normalRecovery));
            }
            StopMovement();
            if (stage == Stage.Combat)
            {
                stage = Stage.Dormant;
                attacks = null;
                HideEffect(); PlayState(idleState);
            }
        }
        IEnumerator Burst()
        {
            attackLabel = "BURST FIRE / TAKE COVER"; PlayState(burstState);
            yield return new WaitForSeconds(Mathf.Max(0.1f, burstWindup));
            int count = Mathf.Max(1, phase == 2 ? overdriveBurstShots : burstShots);
            for (int i = 0; i < count; i++)
            {
                if (!CanAttack()) break;
                Vector3 point = PlayerPoint();
                bool clear = Trace(point, out Vector3 end);
                ShowBeam(Origin(), end, Red, 0.065f); Play(burstSFX);
                if (clear) player.TakeDamage(burstDamage, this);
                yield return new WaitForSeconds(Mathf.Min(0.09f, burstSpacing * 0.5f)); HideEffect();
                yield return new WaitForSeconds(Mathf.Max(0.08f, burstSpacing - 0.09f));
            }
        }
        IEnumerator Charge()
        {
            attackLabel = "CHARGED LASER / MOVE SIDEWAYS"; PlayState(chargeState); Play(chargeSFX);
            yield return new WaitForSeconds(0.35f);
            if (!CanAttack()) yield break;
            FaceInstant(PlayerPoint());
            Vector3 start = Origin(), dir = (PlayerPoint() - start).normalized;
            if (dir.sqrMagnitude < 0.01f) yield break;
            attackLabel = "CHARGED LASER / AIM LOCKED";
            Vector3 end = BeamEnd(start, dir, attackRange, out bool hitPlayer);
            ShowBeam(start, end, Gold, 0.035f);
            yield return new WaitForSeconds(Mathf.Max(0.45f, chargeWindup - 0.35f));
            if (!CanAttack()) yield break;
            end = BeamEnd(start, dir, attackRange, out hitPlayer);
            ShowBeam(start, end, Red, 0.22f); Play(burstSFX);
            if (hitPlayer || (DistanceToSegment(PlayerPoint(), start, end) <= chargeHitRadius && ClearSight(PlayerPoint())))
                player.TakeDamage(chargeDamage, this);
            yield return new WaitForSeconds(0.18f); HideEffect();
        }
        IEnumerator Pulse()
        {
            attackLabel = "ENERGY PULSE / BACK AWAY"; PlayState(pulseState); Play(pulseSFX);
            ShowRing(Gold, 0.07f);
            yield return new WaitForSeconds(Mathf.Max(0.2f, pulseWindup));
            if (!CanAttack()) yield break;
            ShowRing(Red, 0.22f);
            Vector3 p = PlayerPoint();
            if (HorizontalDistance(p, transform.position) <= pulseRadius && Mathf.Abs(p.y - Origin().y) <= pulseHeightTolerance && ClearSight(p))
                player.TakeDamage(pulseDamage, this);
            yield return new WaitForSeconds(0.22f); HideEffect();
        }
        bool CanAttack() => stage == Stage.Combat && !health.IsDead && player != null && !player.IsDead && Time.timeScale > 0f && Vector3.Distance(Origin(), PlayerPoint()) <= attackRange;
        Vector3 Origin() => muzzle != null ? muzzle.position : transform.position + Vector3.up * 1.4f;
        Vector3 PlayerPoint()
        {
            var cc = player.GetComponent<CharacterController>();
            return cc != null ? cc.transform.TransformPoint(cc.center) : player.transform.position + Vector3.up;
        }
        void Face(Vector3 point)
        {
            Vector3 dir = point - transform.position; dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir) * Quaternion.Euler(0f, modelYawOffset, 0f), turnSpeed * Time.deltaTime);
        }
        void FaceInstant(Vector3 point)
        {
            Vector3 dir = point - transform.position; dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, modelYawOffset, 0f);
        }
        bool ClearSight(Vector3 target) => Trace(target, out _);
        bool Trace(Vector3 target, out Vector3 end)
        {
            Vector3 start = Origin(), delta = target - start;
            if (delta.sqrMagnitude < 0.0001f) { end = target; return true; }
            end = BeamEnd(start, delta.normalized, delta.magnitude, out bool hitPlayer);
            return hitPlayer || (end - target).sqrMagnitude < 0.001f;
        }
        Vector3 BeamEnd(Vector3 start, Vector3 direction, float length, out bool hitPlayer)
        {
            hitPlayer = false;
            var hits = Physics.RaycastAll(start, direction, length, sightMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider == null || h.collider.transform.IsChildOf(transform)) continue;
                if (LayerMask.LayerToName(h.collider.gameObject.layer) == "Projectile") continue;
                hitPlayer = player != null && h.collider.transform.IsChildOf(player.transform);
                return h.point;
            }
            return start + direction * length;
        }
        static float HorizontalDistance(Vector3 a, Vector3 b) { var d = a-b; d.y = 0f; return d.magnitude; }
        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b) { Vector3 d = b-a; return Vector3.Distance(p, a + d * Mathf.Clamp01(Vector3.Dot(p-a,d)/Mathf.Max(0.00001f,d.sqrMagnitude))); }

        void OnEnemyDeath()
        {
            if (stage == Stage.Dying) return;
            stage = Stage.Dying;
            if (attacks != null) StopCoroutine(attacks);
            attacks = null;
            StopMovement(); HideEffect();
            if (navigationAgent != null) navigationAgent.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
            PlayState(deathState);
            if (debugLogs) Debug.Log("[RegularSentinel] Defeated.", this);
        }
        void PlayState(string state)
        {
            if (modelAnimator == null || !modelAnimator.isActiveAndEnabled || modelAnimator.runtimeAnimatorController == null || string.IsNullOrEmpty(state)) return;
            int hash = Animator.StringToHash(state);
            if (!modelAnimator.HasState(0, hash))
            {
                if (debugLogs && missingStates.Add(state)) Debug.LogWarning("[RegularSentinel] Missing Animator state: " + state + ". Check the existing six-state Animator Controller.", this);
                return;
            }
            if (modelAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash == hash && !modelAnimator.IsInTransition(0)) return;
            if (modelAnimator.IsInTransition(0) && modelAnimator.GetNextAnimatorStateInfo(0).fullPathHash == hash) return;
            modelAnimator.CrossFadeInFixedTime(hash, 0.12f);
        }
        void Play(AudioClip clip) { if (sfxSource != null && clip != null) sfxSource.PlayOneShot(clip); }
        void CreateEffect()
        {
            var go = new GameObject("Sentinel attack telegraph"); go.transform.SetParent(transform, false);
            effect = go.AddComponent<LineRenderer>(); effect.useWorldSpace = true; effect.positionCount = 2;
            effect.numCapVertices = 5; effect.numCornerVertices = 3; effect.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; effect.receiveShadows = false;
            if (beamMaterial != null) effect.sharedMaterial = beamMaterial;
            else
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null || !shader.isSupported) shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null || !shader.isSupported) shader = Shader.Find("Unlit/Color");
                if (shader != null && shader.isSupported) { ownedMaterial = new Material(shader); effect.sharedMaterial = ownedMaterial; }
            }
            effect.enabled = false;
        }
        void Tint(Color c)
        {
            effect.startColor = effect.endColor = c;
            if (ownedMaterial != null && ownedMaterial.shader.name != "Sprites/Default")
            {
                if (ownedMaterial.HasProperty("_BaseColor")) ownedMaterial.SetColor("_BaseColor", c);
                if (ownedMaterial.HasProperty("_Color")) ownedMaterial.SetColor("_Color", c);
            }
        }
        void ShowBeam(Vector3 a, Vector3 b, Color c, float width)
        {
            if (effect == null) return;
            effect.loop = false; effect.positionCount = 2; effect.SetPosition(0,a); effect.SetPosition(1,b);
            effect.startWidth = effect.endWidth = width; Tint(c); effect.enabled = true;
        }
        void ShowRing(Color c, float width)
        {
            if (effect == null) return;
            const int count = 64; effect.loop = true; effect.positionCount = count;
            Vector3 center = transform.position + Vector3.up * 0.15f;
            for (int i=0;i<count;i++) { float a = i * Mathf.PI * 2f/count; effect.SetPosition(i, center + new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*pulseRadius); }
            effect.startWidth = effect.endWidth = width; Tint(c); effect.enabled = true;
        }
        void HideEffect() { if (effect != null) effect.enabled = false; }

    }
}
