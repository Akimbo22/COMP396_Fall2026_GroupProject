using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.AI;
using ModularSciFiPack;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RobotFPSMinimal
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyHealth))]
    public sealed class MainframeSentinel : MonoBehaviour
    {
        [Header("Encounter")]
        public string bossName = "MAINFRAME SENTINEL";
        [TextArea(2, 5)] public string intro = "Unauthorized access to the MainFrame. Your mission ends here. Initiating termination protocol.";
        [TextArea(2, 5)] public string victory = "Sentinel offline. MainFrame access granted. Mission objectives complete. Transmitting final report.";
        public float activationRange = 15f;
        public float turnSpeed = 180f;
        public float modelYawOffset = 0f;
        public bool requireSightToActivate = true;
        public LayerMask sightMask = ~0;
        public Transform muzzle;
        public Animator modelAnimator;
        [Tooltip("Solid root collider on the same GameObject as EnemyHealth. Enabled when the introduction ends.")]
        public CapsuleCollider damageHitbox;
        [Tooltip("Keeps the solid hitbox enabled during combat if an imported script disables it.")]
        public bool maintainCombatHitbox = true;
        [Header("Movement (optional NavMeshAgent)")]
        public bool enableMovement = true;
        public NavMeshAgent navigationAgent;
        [Min(0.1f)] public float phaseOneMoveSpeed = 2.5f;
        [Min(0.1f)] public float phaseTwoMoveSpeed = 4.0f;
        [Min(1f)] public float preferredCombatDistance = 4f;
        [Min(0.1f)] public float destinationRefresh = 0.25f;
        public string runState = "Base Layer.Run";
        [Header("Combat")]
        public float attackRange = 26f;
        public float burstWindup = 0.65f, burstSpacing = 0.22f, chargeWindup = 1.5f, pulseWindup = 1.1f;
        public int burstDamage = 5, chargeDamage = 22, pulseDamage = 16;
        public float pulseRadius = 5f, pulseHeightTolerance = 2.5f, chargeHitRadius = 0.65f;
        public float phaseTwoAt = 0.5f;
        public float normalRecovery = 1.5f, overdriveRecovery = 0.85f;
        public float deathAnimationSeconds = 2.2f;
        [Header("Animation state names (optional)")]
        public string idleState = "Base Layer.Idle", burstState = "Base Layer.Burst", chargeState = "Base Layer.Charge", pulseState = "Base Layer.Pulse", deathState = "Base Layer.Death";
        [Header("Audio and effects")]
        public AudioSource sfxSource;
        public AudioClip introSFX, burstSFX, chargeSFX, pulseSFX, phaseSFX, victorySFX;
        public Material beamMaterial;
        [Header("Debug")]
        public bool debugLogs = true;

        enum Stage { Dormant, Intro, Combat, Dying, Victory, Complete, Aborted }
        Stage stage;
        EnemyHealth health;
        SimpleFirstPersonController player;
        Collider[] dormantColliders;
        bool[] colliderWasEnabled;
        Coroutine attacks, deathRoutine;
        int phase = 1, attackIndex;
        string attackLabel = "STANDBY", completionError = "";
        float nextSearch, dialogueAt, phaseUntil;
        float nextDestination;
        bool movementWarning;
        bool ownsPause, oldCursorVisible;
        float oldScale;
        CursorLockMode oldLock;
        LineRenderer effect;
        Material ownedMaterial;
        readonly System.Collections.Generic.HashSet<string> missingStates = new System.Collections.Generic.HashSet<string>();
        GUIStyle title, sub, body, button, right;
        Texture2D white;
        static readonly Color Cyan = new Color(0.36f, 0.87f, 1f), Red = new Color(1f, 0.28f, 0.22f), Gold = new Color(1f, 0.76f, 0.33f);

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
            EnsureDamageHitbox();
            if (navigationAgent == null) navigationAgent = GetComponent<NavMeshAgent>();
            if (navigationAgent != null)
            {
                navigationAgent.updateRotation = false;
                navigationAgent.updatePosition = true;
                navigationAgent.autoBraking = true;
                if (navigationAgent.isActiveAndEnabled && navigationAgent.isOnNavMesh)
                    StopMovement();
            }
            if (sfxSource == null) sfxSource = GetComponent<AudioSource>();
            if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            // The boss owns its own attacks and must survive until the victory dialogue ends.
            health.despawnAfterDeath = false;
            health.allowMeleeAlongsideRanged = false;
            health.attackDamage = 0; // Legacy animation melee events must not deal additional damage.
            foreach (var shooter in GetComponentsInChildren<EnemyRangedShooter>(true)) shooter.enabled = false;
            dormantColliders = GetComponentsInChildren<Collider>(true);
            colliderWasEnabled = new bool[dormantColliders.Length];
            for (int i = 0; i < dormantColliders.Length; i++)
            {
                var c = dormantColliders[i];
                colliderWasEnabled[i] = c.enabled;
                if (!c.isTrigger) c.enabled = false;
            }
            CreateEffect();
        }
        void EnsureDamageHitbox()
        {
            if (damageHitbox == null || damageHitbox.gameObject != gameObject)
                damageHitbox = GetComponent<CapsuleCollider>();
            if (damageHitbox == null)
            {
                damageHitbox = gameObject.AddComponent<CapsuleCollider>();
                // Fit in root local space, including model children. Ignore disabled renderers.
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
                if (debugLogs) Debug.LogWarning("[Sentinel] Missing damage hitbox recreated. Use the editor repair tool to verify its fit.",this);
            }
            damageHitbox.isTrigger=false;
        }
        [ContextMenu("Test/Print boss combat status")]
        void PrintCombatStatus()
        {
            if (!Application.isPlaying) return;
            Debug.Log($"[Sentinel] Stage={stage}, HP={(health != null ? health.CurrentHP : -1)}, hitbox={(damageHitbox != null && damageHitbox.enabled)}, trigger={(damageHitbox != null && damageHitbox.isTrigger)}, animator={(modelAnimator != null && modelAnimator.runtimeAnimatorController != null)}, runScoring={(RunTimer.Instance != null && RunTimer.Instance.IsScoring)}",this);
        }
        void OnEnable() { if (health != null) health.onDeath.AddListener(OnBossDeath); }
        void OnDisable()
        {
            if (health != null) health.onDeath.RemoveListener(OnBossDeath);
            StopAllCoroutines();
            attacks = deathRoutine = null;
            StopMovement();
            HideEffect();
            ReleasePause();
        }
        void OnDestroy() { if (ownedMaterial != null) Destroy(ownedMaterial); }

        void Update()
        {
            if (stage == Stage.Complete || stage == Stage.Aborted) return;
            if (player == null && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 0.3f;
                var cam = Camera.main;
                if (cam != null) player = cam.GetComponentInParent<SimpleFirstPersonController>();
                if (player == null) player = FindFirstObjectByType<SimpleFirstPersonController>();
            }
            if (player != null && player.IsDead)
            {
                StopAllCoroutines(); StopMovement(); HideEffect(); ReleasePause(); stage = Stage.Aborted; return;
            }
            if (stage == Stage.Intro || stage == Stage.Victory)
            {
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                if (Time.unscaledTime - dialogueAt > 0.35f && DialogueConfirmed()) AdvanceDialogue();
                return;
            }
            if (stage == Stage.Dying || player == null || Time.timeScale <= 0f) return;
            if (stage == Stage.Dormant)
            {
                // A legacy transition can be showing the previous level summary over MainFrame.
                if (RunTimer.Instance != null && !RunTimer.Instance.IsScoring) return;
                if (Vector3.Distance(transform.position, PlayerPoint()) <= activationRange && (!requireSightToActivate || ClearSight(PlayerPoint())))
                    StartEncounter();
                return;
            }
            if (stage != Stage.Combat || health.IsDead) return;
            if (maintainCombatHitbox && damageHitbox != null && (!damageHitbox.enabled || damageHitbox.isTrigger))
            {
                damageHitbox.isTrigger = false;
                damageHitbox.enabled = true;
            }
            if (phase == 1 && health.CurrentHP <= Mathf.Max(1, health.maxHP) * Mathf.Clamp01(phaseTwoAt))
            {
                phase = 2; phaseUntil = Time.time + 3f; Play(phaseSFX);
                if (debugLogs) Debug.Log("[Sentinel] Phase 2: OVERDRIVE", this);
            }
            // Charged beam locks its aim during the windup; other attacks track normally.
            bool navigating = navigationAgent != null && navigationAgent.isActiveAndEnabled && navigationAgent.isOnNavMesh && !navigationAgent.isStopped && navigationAgent.velocity.sqrMagnitude > 0.04f;
            if (!navigating && attackLabel != "CHARGED LASER / AIM LOCKED") Face(PlayerPoint());
        }

        public void StartEncounter()
        {
            if (stage != Stage.Dormant || health.IsDead || player == null || player.IsDead || Time.timeScale <= 0f) return;
            if (RunTimer.Instance != null && !RunTimer.Instance.IsScoring) return;
            StopMovement();
            FaceInstant(PlayerPoint());
            stage = Stage.Intro; dialogueAt = Time.unscaledTime; Play(introSFX); AcquirePause();
            if (debugLogs) Debug.Log("[Sentinel] Encounter initiated", this);
        }
        public void AdvanceDialogue()
        {
            if (stage == Stage.Intro)
            {
                stage = Stage.Combat;
                for (int i = 0; i < dormantColliders.Length; i++)
                    if (dormantColliders[i] != null) dormantColliders[i].enabled = colliderWasEnabled[i];
                // The dedicated damage hitbox must be live even if it was disabled in the prefab.
                EnsureDamageHitbox();
                damageHitbox.isTrigger = false;
                damageHitbox.enabled = true;
                Physics.SyncTransforms();
                if (debugLogs) Debug.Log($"[Sentinel] Combat hitbox ENABLED: {damageHitbox.name}, layer={LayerMask.LayerToName(gameObject.layer)}, bounds={damageHitbox.bounds.size}, HP={health.CurrentHP}/{health.maxHP}", this);
                if (player != null && (player.combatMask.value & (1 << gameObject.layer)) == 0)
                    Debug.LogWarning("[Sentinel] Player Combat Mask excludes the boss hitbox layer. Include that layer on the actual player prefab.", this);
                StartCoroutine(BeginCombatNextFrame());
            }
            else if (stage == Stage.Victory)
            {
                var run = RunTimer.Instance;
                if (run == null) { completionError = "RunTimer missing. Start the campaign from SnowBase (or add a temporary manager for standalone testing)."; return; }
                if (!run.IsScoring) { completionError = "RunTimer is not scoring. Check the campaign transition log."; return; }
                ReleasePause();
                stage = Stage.Complete;
                if (!run.CompleteLevel(""))
                {
                    stage = Stage.Victory; dialogueAt = Time.unscaledTime;
                    completionError = "Could not complete MainFrame. Verify Results is enabled in Build Profiles.";
                    AcquirePause(); return;
                }
                if (debugLogs) Debug.Log("[Sentinel] MainFrame recorded; RunTimer owns the results transition.", this);
            }
        }
        IEnumerator BeginCombatNextFrame()
        {
            yield return null; // Do not let the dialogue click also fire the player gun.
            if (stage != Stage.Combat) yield break;
            ReleasePause(); Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            StopMovement();
            PlayState(idleState); attacks = StartCoroutine(AttackLoop());
        }
        void AcquirePause()
        {
            if (ownsPause) return;
            oldScale = Time.timeScale; oldLock = Cursor.lockState; oldCursorVisible = Cursor.visible;
            ownsPause = true; Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
        void ReleasePause()
        {
            if (!ownsPause) return;
            ownsPause = false; Time.timeScale = oldScale;
            Cursor.lockState = oldLock; Cursor.visible = oldCursorVisible;
        }
        bool CanNavigate()
        {
            if (!enableMovement) return false;
            bool ready = navigationAgent != null && navigationAgent.isActiveAndEnabled && navigationAgent.isOnNavMesh;
            if (!ready && !movementWarning)
            {
                movementWarning = true;
                Debug.LogWarning("[Sentinel] Movement unavailable. Add a NavMeshAgent on the boss root and place it on a baked NavMesh. Stationary attacks remain enabled.", this);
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
                if (NavMesh.SamplePosition(target, out NavMeshHit sample, 2.5f, navigationAgent.areaMask))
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
                if (distance < pulseRadius * 0.9f && choice != 1) choice = 2;
                else if (choice == 2 && distance > pulseRadius) choice = 0;
                if (choice == 0) yield return Burst();
                else if (choice == 1) yield return Charge();
                else yield return Pulse();
                HideEffect(); attackLabel = "REPOSITIONING / RECHARGING"; PlayState(idleState);
                yield return RepositionFor(Mathf.Max(0.2f, phase == 2 ? overdriveRecovery : normalRecovery));
            }
            StopMovement();
        }
        IEnumerator Burst()
        {
            attackLabel = "BURST FIRE / TAKE COVER"; PlayState(burstState);
            yield return new WaitForSeconds(Mathf.Max(0.1f, burstWindup));
            int count = phase == 2 ? 4 : 3;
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
        bool CanAttack() => stage == Stage.Combat && !health.IsDead && player != null && !player.IsDead && Vector3.Distance(Origin(), PlayerPoint()) <= attackRange;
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

        void OnBossDeath()
        {
            if (stage == Stage.Dying || stage == Stage.Victory || stage == Stage.Complete || stage == Stage.Aborted) return;
            ReleasePause(); stage = Stage.Dying; attackLabel = "SENTINEL OFFLINE";
            StopMovement();
            if (navigationAgent != null) navigationAgent.enabled = false;
            if (attacks != null) StopCoroutine(attacks); attacks = null;
            HideEffect();
            foreach (var c in dormantColliders) if (c != null) c.enabled = false;
            PlayState(deathState);
            deathRoutine = StartCoroutine(VictoryAfterDeath());
            if (debugLogs) Debug.Log("[Sentinel] Defeated. Waiting for victory dialogue.", this);
        }
        IEnumerator VictoryAfterDeath()
        {
            yield return new WaitForSeconds(Mathf.Max(0.1f, deathAnimationSeconds));
            if (stage != Stage.Dying || player == null || player.IsDead) yield break;
            stage = Stage.Victory; dialogueAt = Time.unscaledTime; Play(victorySFX); AcquirePause();
        }
        void PlayState(string state)
        {
            if (modelAnimator == null || modelAnimator.runtimeAnimatorController == null || string.IsNullOrEmpty(state)) return;
            int hash = Animator.StringToHash(state);
            if (!modelAnimator.HasState(0, hash))
            {
                if (debugLogs && missingStates.Add(state)) Debug.LogWarning("[Sentinel] Missing Animator state: " + state + ". Rebuild the boss animator using actual imported clips.", this);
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

        // IMGUI intentionally needs no Canvas, TMP, EventSystem, or extra UI assemblies.
        Rect DialogueButton() => new Rect(800f-285f, 690f, 570f, 58f);
        float UIScale() => Mathf.Max(0.01f, Mathf.Min(Screen.width / 1600f, Screen.height / 900f));
        Vector2 UIOrigin(float s) => new Vector2((Screen.width-1600*s)*0.5f, (Screen.height-900*s)*0.5f);
        bool DialogueConfirmed()
        {
            bool key, click; Vector2 pointer;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var m = Mouse.current;
            key = k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame);
            click = m != null && m.leftButton.wasPressedThisFrame; pointer = m != null ? m.position.ReadValue() : Vector2.zero;
#else
            key = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.E);
            click = Input.GetMouseButtonDown(0); pointer = Input.mousePosition;
#endif
            float s=UIScale(); Vector2 p=(new Vector2(pointer.x,Screen.height-pointer.y)-UIOrigin(s))/s;
            return key || (click && DialogueButton().Contains(p));
        }
        void Styles()
        {
            if (title != null) return;
            white = Texture2D.whiteTexture;
            title = new GUIStyle(GUI.skin.label) { fontSize=34, fontStyle=FontStyle.Bold, alignment=TextAnchor.MiddleCenter, wordWrap=true };
            sub = new GUIStyle(GUI.skin.label) { fontSize=19, fontStyle=FontStyle.Bold, alignment=TextAnchor.MiddleCenter, wordWrap=true };
            body = new GUIStyle(GUI.skin.label) { fontSize=25, alignment=TextAnchor.MiddleCenter, wordWrap=true };
            button = new GUIStyle(GUI.skin.label) { fontSize=21, fontStyle=FontStyle.Bold, alignment=TextAnchor.MiddleCenter };
            right = new GUIStyle(GUI.skin.label) { fontSize=18, alignment=TextAnchor.MiddleRight, fontStyle=FontStyle.Bold };
        }
        void RectFill(Rect r, Color c) { var old=GUI.color; GUI.color=c; GUI.DrawTexture(r,white); GUI.color=old; }
        void Label(Rect r,string text,GUIStyle style,Color c) { style.normal.textColor=c; GUI.Label(r,text,style); }
        void OnGUI()
        {
            if (stage == Stage.Dormant || stage == Stage.Complete || stage == Stage.Aborted || health == null) return;
            Styles(); var old = GUI.matrix; int oldDepth = GUI.depth; GUI.depth = -50;
            float scale=UIScale(); Vector2 origin=UIOrigin(scale);
            GUI.matrix=Matrix4x4.TRS(origin,Quaternion.identity,new Vector3(scale,scale,1f));
            if (stage == Stage.Intro || stage == Stage.Victory)
            {
                bool win=stage==Stage.Victory; Color accent=win?Cyan:Red;
                RectFill(new Rect(0,0,1600,900),new Color(0.015f,0.03f,0.05f,0.80f));
                RectFill(new Rect(335,212,930,570),new Color(0.055f,0.10f,0.15f,0.99f));
                RectFill(new Rect(335,212,930,5),accent);
                Label(new Rect(360,236,880,35),win?"MAINFRAME // TRANSMISSION COMPLETE":"MAINFRAME // INCOMING TRANSMISSION",sub,accent);
                Label(new Rect(360,282,880,76),win?"MISSION COMPLETE":bossName,title,accent);
                RectFill(new Rect(385,374,830,2),new Color(0.23f,0.36f,0.43f));
                Label(new Rect(405,395,790,150),win?victory:intro,body,Color.white);
                Label(new Rect(405,557,790,60),win?"NEXT: FINAL LEVEL SCORE + CAMPAIGN REPORT":"THREAT CLASS: OMEGA   /   TWO COMBAT PHASES",sub,Gold);
                if (!string.IsNullOrEmpty(completionError)) Label(new Rect(390,617,820,60),completionError,sub,Red);
                RectFill(DialogueButton(),new Color(0.14f,0.30f,0.38f));
                Label(DialogueButton(),win?"CONTINUE TO RESULTS  [ENTER / E]":"ENGAGE SENTINEL  [ENTER / E]",button,Color.white);
            }
            else
            {
                RectFill(new Rect(430,32,740,118),new Color(0.035f,0.07f,0.11f,0.94f));
                RectFill(new Rect(430,32,740,3),phase==2?Red:Cyan);
                Label(new Rect(445,40,710,32),bossName+"  //  PHASE "+phase,sub,phase==2?Red:Cyan);
                RectFill(new Rect(455,79,690,22),new Color(0.19f,0.24f,0.29f));
                RectFill(new Rect(455,79,690*Mathf.Clamp01((float)health.CurrentHP/Mathf.Max(1,health.maxHP)),22),phase==2?Red:Cyan);
                Label(new Rect(455,78,680,24),health.CurrentHP+" / "+health.maxHP+" HP",right,Color.white);
                Label(new Rect(445,105,710,36),attackLabel,sub,Gold);
                if (phase==2 && Time.time<phaseUntil) Label(new Rect(400,190,800,65),"OVERDRIVE PROTOCOL ACTIVATED",title,Red);
            }
            GUI.matrix=old; GUI.depth=oldDepth;
        }
    }
}
