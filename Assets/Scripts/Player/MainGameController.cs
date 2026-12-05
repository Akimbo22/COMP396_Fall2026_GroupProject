using Unity.Cinemachine;
using UnityEngine;

public class MainGameController : MonoBehaviour
{
    [SerializeField] private GameObjectEventChannel _goEvent;
    [SerializeField] private GameObject _playerPrefab;
    [SerializeField] private GameObject _playerFollowCam;
    [SerializeField] private GameObject _mainCam;
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip _dyingSFX;

    private void OnEnable()
    {
        GameObject playerBody = Instantiate(_playerPrefab, Vector3.zero, Quaternion.identity);
        GameObject playerFollowCam = Instantiate(_playerFollowCam, Vector3.zero, Quaternion.identity);
        playerFollowCam.GetComponent<CinemachineCamera>().Target = new CameraTarget
        {
            TrackingTarget = playerBody.transform.GetChild(0).transform
        };
        Instantiate(_mainCam, Vector3.zero, Quaternion.identity);
        _goEvent?.RaiseEvent(playerBody);
        _goEvent.OnEventTypeRaised += DebugEventLog;
    }

    private void OnDisable()
    {
        _goEvent.OnEventTypeRaised -= DebugEventLog;
    }

    private void DebugEventLog(GameObject go, GameObjectEventType eventType)
    {
        switch (eventType)
        {
            case GameObjectEventType.Death:
                sfxSource.clip = _dyingSFX;
                sfxSource.Play();
                break;
            case GameObjectEventType.SpawnParticle:
                Debug.Log($"[GameObjectEventType] - {go.name} at {go.transform.position} on an event of {eventType}");
                break;
            case GameObjectEventType.None:
            default:
                break;
        }
    }
}
