using Unity.Behavior;
using UnityEngine;
using UnityEngine.InputSystem;

public class GunController : MonoBehaviour
{
    [SerializeField] private GameObject _bulletPrefab;
    [SerializeField] private Transform _spawnPoint;
    [SerializeField] private float _forceMultiplier;
    [SerializeField] private Animator _playerAnimator;

    private void Update()
    {
        if(Mouse.current.leftButton.wasPressedThisFrame)
        {
            _playerAnimator.SetBool("Shooting", true);
            var bullet = Instantiate(_bulletPrefab, _spawnPoint.position, Quaternion.identity);
            bullet.GetOrAddComponent<Bullet>();
            bullet.GetComponent<Rigidbody>().AddForce(_spawnPoint.forward * _forceMultiplier, ForceMode.Impulse);
            Destroy(bullet, 2f);
        }
        if(Mouse.current.leftButton.wasReleasedThisFrame)
        {
            _playerAnimator.SetBool("Shooting", false);
        }
    }
}
