using UnityEngine;
using UnityEngine.SceneManagement;

public class GameOverController : MonoBehaviour
{
    private float timeSeen;

    private void Start()
    {
        timeSeen = 0;
    }

    private void OnTriggerStay(Collider other)
    {
        if (other.CompareTag("Enemy"))
        {
            timeSeen += Time.deltaTime;
            if(timeSeen > 5f)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                SceneManager.LoadScene("GameOver");
            }
        }
        if(other.CompareTag("Boss"))
        {
            timeSeen += Time.deltaTime;
            if (timeSeen > 3f)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                SceneManager.LoadScene("GameOver");
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if(other.CompareTag("Enemy") || other.CompareTag("Boss"))
        {
            timeSeen = 0;
        }
    }
}
