using UnityEngine;
using UnityEngine.Events;
using RobotFPSMinimal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ModularSciFiPack
{
    [RequireComponent(typeof(CharacterController))]
    public class SimpleFirstPersonController : MonoBehaviour
    {
        public Transform cameraTransform;
        [Min(0f)] public float walkSpeed = 3f;
        [Range(0.01f, 1f)] public float lookSensitivity = 0.12f;
        [Range(10f, 89f)] public float pitchLimit = 80f;
        public float gravity = -9.81f;
        [Header("Animation / Crouch")]
        public Animator animator;
        [Header("Animation mapping (match your actual Animator parameters)")]
        public string movingBool = "Moving", crouchedBool = "Crouched", speedFloat = "Speed";
        public string hitTrigger = "Hit", meleeTrigger = "Melee", deathBool = "Dead";
        public bool disableRootMotion = true;
        public bool debugDamage = true;
        [Min(0f)] public float crouchSpeed = 1.5f;
        [Range(0.4f, 1f)] public float crouchHeightRatio = 0.6f;
        public LayerMask standObstacles = ~0;
        [Header("Player Health")]
        [Min(1)] public int maxHP = 100;
        public int CurrentHP { get; private set; }
        public bool IsDead { get; private set; }
        public int Collectibles { get; private set; }
        [Header("Combat (disable built-in shooting if using your own gun)")]
        public bool enableBuiltInShooting = true;
        [Min(1)] public int bulletDamage = 25;
        [Min(0.01f)] public float fireInterval = 0.22f;
        [Min(0.1f)] public float gunRange = 60f;
        [Min(1)] public int meleeDamage = 35;
        [Min(0.1f)] public float meleeRange = 2f;
        [Min(0.01f)] public float meleeCooldown = 0.85f;
        public LayerMask combatMask = ~0;
        [Header("Ammunition (single ammo pool, no reload required)")]
        public bool useLimitedAmmo = true;
        [Min(0)] public int startingAmmo = 60;
        [Min(1)] public int maxAmmo = 180;
        public int CurrentAmmo { get; private set; }
        public AudioClip ammoPickupSFX, emptyAmmoSFX;
        [Header("Optional Sound Effects")]
        public AudioSource audioSource;
        public AudioClip shootSFX, meleeSwingSFX, meleeHitSFX, hurtSFX, deathSFX, healSFX, collectibleSFX, powerupSFX;
        [Header("Optional Events")]
        public UnityEvent onDeath = new UnityEvent();
        public UnityEvent onShoot = new UnityEvent();
        public UnityEvent onMelee = new UnityEvent();
        CharacterController body;
        float pitch, fallSpeed, standingHeight, standingBottom, nextShot, nextMelee, speedUntil, damageUntil;
        Vector3 standingCamera;
        float speedBoost = 1f, damageBoost = 1f;
        bool isCrouching;
        public float SpeedBoostRemaining => Mathf.Max(0f, speedUntil - Time.time);
        public float DamageBoostRemaining => Mathf.Max(0f, damageUntil - Time.time);
        public float DamageMultiplier => DamageBoostRemaining > 0f ? damageBoost : 1f;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            if (cameraTransform == null && Camera.main != null && Camera.main.transform.IsChildOf(transform)) cameraTransform = Camera.main.transform;
            if (cameraTransform != null) { pitch = NormalizeAngle(cameraTransform.localEulerAngles.x); standingCamera = cameraTransform.localPosition; }
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            standingHeight = body.height;
            standingBottom = body.center.y - body.height * 0.5f;
            CurrentHP = Mathf.Max(1, maxHP);
            if (animator != null && disableRootMotion) animator.applyRootMotion = false;
            if (debugDamage) Debug.Log($"[PlayerHP] {name} #{GetInstanceID()} spawned {CurrentHP}/{maxHP}", this);
            CurrentAmmo = Mathf.Clamp(startingAmmo, 0, Mathf.Max(1, maxAmmo));
        }
        void OnEnable() => Capture(!IsDead);
        void OnDisable() => Capture(false);
        static void Capture(bool on) { Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on; }
        void Update()
        {
            if (IsDead || Time.timeScale <= 0f) return;
            if (ReleasePressed()) Capture(false);
            bool wasLocked = Cursor.lockState == CursorLockMode.Locked;
            bool clicked = ClickPressed();
            if (clicked && !ReleasePressed()) Capture(true);
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                var look = ReadLook() * lookSensitivity;
                transform.Rotate(0f, look.x, 0f, Space.Self);
                pitch = Mathf.Clamp(pitch - look.y, -pitchLimit, pitchLimit);
                if (cameraTransform != null) cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            UpdateCrouch(CrouchHeld());
            var move = ReadMove();
            var dir = transform.right * move.x + transform.forward * move.y;
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            float speed = (isCrouching ? crouchSpeed : walkSpeed) * (SpeedBoostRemaining > 0f ? speedBoost : 1f);
            
            if (body.isGrounded && fallSpeed < 0f) fallSpeed = -1f;
            fallSpeed += gravity * Time.deltaTime;
            Vector3 beforeMove = transform.position;
            body.Move((dir * speed + Vector3.up * fallSpeed) * Time.deltaTime);
            Vector3 displacement = transform.position - beforeMove;
            displacement.y = 0f;
            float planarSpeed = Time.deltaTime > 0f ? displacement.magnitude / Time.deltaTime : 0f;
            SetAnimBool(movingBool, planarSpeed > 0.08f);
            SetAnimBool(crouchedBool, isCrouching);
            if (HasAnimParam(speedFloat, AnimatorControllerParameterType.Float)) animator.SetFloat(speedFloat, planarSpeed);
            if (wasLocked && Cursor.lockState == CursorLockMode.Locked)
            {
                if (enableBuiltInShooting && clicked) Fire();
                if (MeleePressed()) Melee();
            }
        }
        void UpdateCrouch(bool want)
        {
            float shortHeight = Mathf.Min(standingHeight, Mathf.Max(body.radius * 2f, standingHeight * crouchHeightRatio));
            if (!want && isCrouching && !CanStand()) want = true;
            isCrouching = want;
            body.height = want ? shortHeight : standingHeight;
            Vector3 center = body.center; center.y = standingBottom + body.height * 0.5f; body.center = center;
            if (cameraTransform != null)
            {
                Vector3 target = standingCamera - Vector3.up * (standingHeight - body.height);
                cameraTransform.localPosition = Vector3.Lerp(cameraTransform.localPosition, target, 1f - Mathf.Exp(-14f * Time.deltaTime));
            }
        }
        bool CanStand()
        {
            // Assumes an upright, unit-scale CharacterController root. Test the additional headroom only.
            float radius = Mathf.Max(0.01f, body.radius - body.skinWidth);
            Vector3 currentTop = transform.TransformPoint(body.center + Vector3.up * (body.height * 0.5f - radius));
            Vector3 standingTop = transform.TransformPoint(new Vector3(body.center.x, standingBottom + standingHeight - radius, body.center.z));
            foreach (var c in Physics.OverlapCapsule(currentTop, standingTop, radius, standObstacles, QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(transform)) return false;
            return true;
        }
        public void Fire()
        {
            if (IsDead || !isActiveAndEnabled || Time.timeScale <= 0f || Time.time < nextShot) return;
            nextShot = Time.time + fireInterval;
            if (!TryConsumeAmmo(1)) return;
            Play(shootSFX); onShoot.Invoke();
            DamageAlongAim(gunRange, bulletDamage);
        }
        public void Melee()
        {
            if (IsDead || Time.time < nextMelee) return;
            nextMelee = Time.time + meleeCooldown;
            SetAnimTrigger(meleeTrigger);
            Play(meleeSwingSFX); onMelee.Invoke();
            if (DamageAlongAim(meleeRange, meleeDamage)) Play(meleeHitSFX);
        }
        bool DamageAlongAim(float range, int damage)
        {
            Transform aim = cameraTransform != null ? cameraTransform : transform;
            RaycastHit[] hits = Physics.RaycastAll(aim.position, aim.forward, range, combatMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                EnemyHealth enemy = h.collider.GetComponentInParent<EnemyHealth>();
                if (enemy != null && !enemy.IsDead) { enemy.TakeDamage(Mathf.RoundToInt(damage * DamageMultiplier)); return true; }
                break; // Solid walls and other geometry block the shot.
            }
            return false;
        }
        public void TakeDamage(int amount) => TakeDamage(amount, null);
        public void TakeDamage(int amount, Object source)
        {
            if (IsDead || amount <= 0 || Time.timeScale <= 0f) return;
            int before = CurrentHP;
            CurrentHP = Mathf.Max(0, CurrentHP - amount);
            if (debugDamage) Debug.Log($"[PlayerHP] {name} #{GetInstanceID()}: {before} -> {CurrentHP}/{maxHP}; damage={amount}; source={(source != null ? source.name + " #" + source.GetInstanceID() : "other caller (see Console stack trace)")}; frame={Time.frameCount}", this);
            if (CurrentHP == 0)
            {
                IsDead = true;
                if (HasAnimParam(hitTrigger, AnimatorControllerParameterType.Trigger)) animator.ResetTrigger(hitTrigger);
                if (HasAnimParam(meleeTrigger, AnimatorControllerParameterType.Trigger)) animator.ResetTrigger(meleeTrigger);
                SetAnimBool(movingBool, false); SetAnimBool(crouchedBool, false); SetAnimBool(deathBool, true);
                if (HasAnimParam(speedFloat, AnimatorControllerParameterType.Float)) animator.SetFloat(speedFloat, 0f);
                Play(deathSFX); Capture(false);
                if (RunTimer.Instance != null) RunTimer.Instance.FailRun();
                onDeath.Invoke();
            }
            else { SetAnimTrigger(hitTrigger); Play(hurtSFX); }
        }
        // External weapons: call once before emitting a real shot (not on a hit).
        // Do not also call Fire(), which already consumes ammunition.
        public bool TryConsumeAmmo(int amount = 1)
        {
            if (IsDead || !isActiveAndEnabled || Time.timeScale <= 0f || amount <= 0) return false;
            if (!useLimitedAmmo) return true;
            if (CurrentAmmo < amount) { Play(emptyAmmoSFX); return false; }
            CurrentAmmo -= amount;
            return true;
        }
        // Return false when the box should stay available in the level.
        public bool AddAmmo(int amount)
        {
            int capacity = Mathf.Max(1, maxAmmo);
            if (IsDead || !useLimitedAmmo || amount <= 0 || CurrentAmmo >= capacity) return false;
            CurrentAmmo += Mathf.Min(amount, capacity - CurrentAmmo);
            Play(ammoPickupSFX);
            return true;
        }
        public bool Heal(int amount)
        {
            if (IsDead || amount <= 0 || CurrentHP >= maxHP) return false;
            CurrentHP = Mathf.Min(maxHP, CurrentHP + amount); Play(healSFX); return true;
        }
        public void AddCollectible(int amount)
        {
            if (IsDead || amount <= 0) return;
            Collectibles += amount;
            if (RunTimer.Instance != null) RunTimer.Instance.AddCollectibles(amount);
            Play(collectibleSFX);
        }
        public void ApplySpeedBoost(float multiplier, float seconds) { if (IsDead) return; speedBoost = Mathf.Max(1f, multiplier); speedUntil = Time.time + Mathf.Max(0f, seconds); Play(powerupSFX); }
        public void ApplyDamageBoost(float multiplier, float seconds) { if (IsDead) return; damageBoost = Mathf.Max(1f, multiplier); damageUntil = Time.time + Mathf.Max(0f, seconds); Play(powerupSFX); }
        bool HasAnimParam(string param, AnimatorControllerParameterType type)
        {
            if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(param)) return false;
            foreach (var p in animator.parameters) if (p.name == param && p.type == type) return true;
            return false;
        }
        void SetAnimBool(string param, bool value) { if (HasAnimParam(param, AnimatorControllerParameterType.Bool)) animator.SetBool(param, value); }
        void SetAnimTrigger(string param) { if (HasAnimParam(param, AnimatorControllerParameterType.Trigger)) animator.SetTrigger(param); }
        void Play(AudioClip clip) { if (audioSource != null && clip != null) audioSource.PlayOneShot(clip); }
        static float NormalizeAngle(float a) => a > 180f ? a - 360f : a;
#if ENABLE_INPUT_SYSTEM
        static Vector2 ReadMove() { var k = Keyboard.current; if (k == null) return Vector2.zero; return new Vector2((k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f), (k.wKey.isPressed || k.upArrowKey.isPressed ? 1f : 0f) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1f : 0f)); }
        static Vector2 ReadLook() => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
        static bool ClickPressed() => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        static bool ReleasePressed() => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        static bool CrouchHeld() => Keyboard.current != null && (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.cKey.isPressed);
        static bool MeleePressed() => Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
#else
        static Vector2 ReadMove() => new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        static Vector2 ReadLook() => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
        static bool ClickPressed() => Input.GetMouseButtonDown(0);
        static bool ReleasePressed() => Input.GetKeyDown(KeyCode.Escape);
        static bool CrouchHeld() => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
        static bool MeleePressed() => Input.GetKeyDown(KeyCode.F);
#endif
    }
}
