using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PlayerCaughtController : MonoBehaviour
{
    [SerializeField] private Image topBar;

    [SerializeField] private Image bottomBar;
    [SerializeField] private TMP_Text status;

    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip caughtSFX;

    private float outOfTime;

    private void Start()
    {
        outOfTime = 0f;
    }

    private void OnTriggerEnter(Collider other)
    {
        if(other.CompareTag("Player"))
        {
            if(gameObject.CompareTag("Enemy"))
            {
                sfxSource.clip = caughtSFX;
                sfxSource.Play();
            }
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

            outOfTime = 0f;
        }
    }

    private void Update()
    {
        // This will simply revert the colors in case you killed the enemy while in their trigger
        if(topBar.color == Color.red)
        {
            outOfTime += Time.deltaTime;
            if(outOfTime > 7f)
            {
                status.text = "- STATUS -\nSECURE";
                topBar.color = Color.darkTurquoise;
                bottomBar.color = Color.darkTurquoise;

                outOfTime = 0f;
            }
        }
    }
}
