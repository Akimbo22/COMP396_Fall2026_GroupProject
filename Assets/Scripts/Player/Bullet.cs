using UnityEngine;
using static Codice.Client.Common.EventTracking.TrackFeatureUseEvent.Features.DesktopGUI.Filters;

public class Bullet : MonoBehaviour
{
    [SerializeField] private GameObjectEventChannel _goEvent;
    private void OnCollisionEnter(Collision hitObject)
    {
        if(hitObject.gameObject.CompareTag("Enemy"))
        {
            _goEvent.RaiseEvent(hitObject.gameObject, GameObjectEventType.SpawnParticle);
            _goEvent.RaiseEvent(hitObject.gameObject, GameObjectEventType.Death);
            Destroy(hitObject.gameObject);
        }
        if (hitObject.gameObject.CompareTag("Ground"))
        {
            Destroy(gameObject);
        }
    }
}
