using UnityEngine;
using ModularSciFiPack;

public class GunController : MonoBehaviour
{
    [Header("Projectile")]
    [SerializeField] private GameObject _bulletPrefab;
    [SerializeField] private Transform _spawnPoint;
    [SerializeField] private float _forceMultiplier = 25f;
    [SerializeField] private float _bulletLifetime = 5f;
    [SerializeField] private Vector3 _bulletRotationOffset;

    [Header("Player References")]
    [SerializeField] private SimpleFirstPersonController _player;
    [SerializeField] private Animator _playerAnimator;

    [Header("Animation")]
    [SerializeField] private string _shootingParameter = "Shooting";
    [SerializeField] private float _shootAnimationDuration = 0.3f;

    [Header("Debug")]
    [SerializeField] private bool _debugLogs = true;

    private float _shootAnimationUntil;
    private bool _hasShootingParameter;

    private void Awake()
    {
        if (_player == null)
            _player = GetComponentInParent<SimpleFirstPersonController>();

        if (_playerAnimator == null && _player != null)
            _playerAnimator = _player.GetComponentInChildren<Animator>();

        if (_playerAnimator != null)
        {
            foreach (var parameter in _playerAnimator.parameters)
            {
                if (parameter.name == _shootingParameter &&
                    parameter.type == AnimatorControllerParameterType.Bool)
                {
                    _hasShootingParameter = true;
                    break;
                }
            }
        }
    }

    private void OnEnable()
    {
        if (_player != null)
        {
            _player.onShoot.RemoveListener(LaunchProjectile);
            _player.onShoot.AddListener(LaunchProjectile);

            if (_debugLogs)
                Debug.Log("[Gun] Connected to player shooting system.", this);
        }
        else
        {
            Debug.LogWarning("[Gun] Player controller not found.", this);
        }
    }

    private void OnDisable()
    {
        if (_player != null)
            _player.onShoot.RemoveListener(LaunchProjectile);

        SetShootingAnimation(false);
    }

    private void Update()
    {
        if (Time.time >= _shootAnimationUntil)
            SetShootingAnimation(false);
    }

    public void LaunchProjectile()
    {
        if (_player == null || _player.IsDead ||
            !isActiveAndEnabled || Time.timeScale <= 0f)
            return;

        if (_bulletPrefab == null || _spawnPoint == null)
        {
            Debug.LogWarning(
                "[Gun] Missing bullet prefab or spawn point.",
                this
            );
            return;
        }

        // Match the direction the weapon is facing.
        Quaternion rotation =
            _spawnPoint.rotation *
            Quaternion.Euler(_bulletRotationOffset);

        GameObject bullet = Instantiate(
            _bulletPrefab,
            _spawnPoint.position,
            rotation
        );

        if (bullet.GetComponent<Bullet>() == null)
            bullet.AddComponent<Bullet>();

        Rigidbody rb = bullet.GetComponent<Rigidbody>();

        if (rb == null)
        {
            Debug.LogError("[Gun] Bullet has no Rigidbody.", this);
            Destroy(bullet);
            return;
        }

        // Prevent the bullet from hitting its own player.
        Collider[] bulletColliders =
            bullet.GetComponentsInChildren<Collider>();

        Collider[] playerColliders =
            _player.GetComponentsInChildren<Collider>();

        foreach (Collider bulletCollider in bulletColliders)
        {
            foreach (Collider playerCollider in playerColliders)
            {
                Physics.IgnoreCollision(
                    bulletCollider,
                    playerCollider,
                    true
                );
            }
        }

        // Launch in the actual firing direction.
        rb.AddForce(
            _spawnPoint.forward * _forceMultiplier,
            ForceMode.Impulse
        );

        SetShootingAnimation(true);

        _shootAnimationUntil =
            Time.time + _shootAnimationDuration;

        Destroy(bullet, _bulletLifetime);

        if (_debugLogs)
        {
            Debug.Log(
                "[Gun] Projectile launched. Ammo remaining: " +
                _player.CurrentAmmo,
                this
            );
        }
    }

    private void SetShootingAnimation(bool shooting)
    {
        if (_playerAnimator != null && _hasShootingParameter)
        {
            _playerAnimator.SetBool(
                _shootingParameter,
                shooting
            );
        }
    }
}