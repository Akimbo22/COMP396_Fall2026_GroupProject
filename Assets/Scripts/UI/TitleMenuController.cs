using UnityEngine;
using UnityEngine.SceneManagement;

public class TitleMenuController : MonoBehaviour
{
    [SerializeField] private GameObject optionsScreen;
    [SerializeField] private GameObject htpScreen;
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip buttonSFX;

    void Start()
    {
        optionsScreen.SetActive(false);
        htpScreen.SetActive(false);
    }

    public void StartGame()
    {
        sfxSource.clip = buttonSFX;
        sfxSource.Play();
        SceneManager.LoadScene(1);
    }

    public void OnExitClick()
    {
        sfxSource.clip = buttonSFX;
        sfxSource.Play();
        // When clicking exit, if you are in the Unity Editor, it shuts down the test, if you are in a built game, it shuts off the game
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
        Application.Quit();
    }

    public void OpenOptions()
    {
        sfxSource.clip = buttonSFX;
        sfxSource.Play();
        optionsScreen.SetActive(true);
    }

    public void CloseOptions()
    {
        sfxSource.clip = buttonSFX;
        sfxSource.Play();
        optionsScreen.SetActive(false);
    }

    public void OpenInstructions()
    {
        sfxSource.clip = buttonSFX;
        sfxSource.Play();
        htpScreen.SetActive(true);
    }

    public void CloseInstructions()
    {
        sfxSource.clip = buttonSFX;
        sfxSource.Play();
        htpScreen.SetActive(false);
    }
}
