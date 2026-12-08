using Unity.VectorGraphics;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameOverController : MonoBehaviour
{
    private float timeSeen;
    private float enemyDeadTimer;

    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioClip level1Music;
    [SerializeField] private AudioClip level2Music;
    [SerializeField] private AudioClip level3Music;
    [SerializeField] private AudioClip caughtMusic;

    private void Start()
    {
        UnityEngine.SceneManagement.Scene scene = SceneManager.GetActiveScene();
        string sceneName = scene.name;

        bgmSource = FindFirstObjectByType<AudioSource>();

        if(sceneName == "Level01")
        {
            bgmSource.clip = level1Music;
        }
        if (sceneName == "Level02")
        {
            bgmSource.clip = level2Music;
        }
        if (sceneName == "Level03")
        {
            bgmSource.clip = level3Music;
        }

        bgmSource.Play();
        timeSeen = 0;
        enemyDeadTimer = 0;
    }

    private void OnTriggerEnter(Collider other)
    {
        if(other.CompareTag("Enemy"))
        {
            bgmSource.clip = caughtMusic;
            bgmSource.Play();
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (other.CompareTag("Enemy"))
        {
            timeSeen += Time.deltaTime;
            if(timeSeen >= 7f)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                SceneManager.LoadScene("GameOver");
            }
        }
        if(other.CompareTag("Boss"))
        {
            timeSeen += Time.deltaTime;
            if (timeSeen >= 5f)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                SceneManager.LoadScene("GameOver");
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if(other.CompareTag("Enemy"))
        {
            UnityEngine.SceneManagement.Scene scene = SceneManager.GetActiveScene();
            string sceneName = scene.name;
            if (sceneName == "Level01")
            {
                bgmSource.clip = level1Music;
            }
            if (sceneName == "Level02")
            {
                bgmSource.clip = level2Music;
            }
            if (sceneName == "Level03")
            {
                bgmSource.clip = level3Music;
            }

            bgmSource.Play();
            timeSeen = 0;
        }
        if(other.CompareTag("Boss"))
        {
            timeSeen = 0;
        }
    }
}
