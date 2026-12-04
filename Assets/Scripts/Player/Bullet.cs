using UnityEngine;
using UnityEngine.SceneManagement;
using static Codice.Client.Common.EventTracking.TrackFeatureUseEvent.Features.DesktopGUI.Filters;

public class Bullet : MonoBehaviour
{
    [SerializeField] private GameObjectEventChannel _goEvent;
    //private int numHit = 0;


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
        if (hitObject.gameObject.CompareTag("Boss"))
        {
            //HitBoss();
            //Debug.Log(numHit.ToString());
            //if (numHit >= 15)
            //{
                _goEvent.RaiseEvent(hitObject.gameObject, GameObjectEventType.SpawnParticle);
                _goEvent.RaiseEvent(hitObject.gameObject, GameObjectEventType.Death);
                Destroy(hitObject.gameObject);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                SceneManager.LoadScene("EndScreen");
            //    }
        }
    }

    //private void HitBoss()
    //{
    //    numHit++;
    //}
}
