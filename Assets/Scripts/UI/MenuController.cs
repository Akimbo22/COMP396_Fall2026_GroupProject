using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuController : MonoBehaviour
{
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip buttonSFX;

    public void Level1Start()
    {
        sfxSource.clip = buttonSFX;
        sfxSource.Play();
        SceneManager.LoadScene(2);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void ReturnToTitle()
    {
        sfxSource.clip = buttonSFX;
        sfxSource.Play();
        SceneManager.LoadScene(0);
    }
}
