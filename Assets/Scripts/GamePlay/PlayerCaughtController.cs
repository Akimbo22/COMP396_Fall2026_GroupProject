using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PlayerCaughtController : MonoBehaviour
{
    [SerializeField] private Image topBar;

    [SerializeField] private Image bottomBar;
    [SerializeField] private TMP_Text status;

    private void OnTriggerEnter(Collider other)
    {
        if(other.CompareTag("Player"))
        {
            status.text = "- STATUS -\nALERT";
            topBar.color = Color.red;
            bottomBar.color = Color.red;
        }
    }
    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            status.text = "- STATUS -\nSECURE";
            topBar.color = Color.darkTurquoise;
            bottomBar.color = Color.darkTurquoise;
        }
    }
    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            SceneManager.LoadScene("GameOver");
        }
    }
}
