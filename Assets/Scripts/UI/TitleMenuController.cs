using UnityEngine;
using UnityEngine.SceneManagement;

public class TitleMenuController : MonoBehaviour
{
    [SerializeField] private GameObject optionsScreen;
    [SerializeField] private GameObject htpScreen;

    void Start()
    {
        optionsScreen.SetActive(false);
        htpScreen.SetActive(false);
    }

    public void StartGame()
    {
        SceneManager.LoadScene(1);
    }

    public void OnExitClick()
    {
        // When clicking exit, if you are in the Unity Editor, it shuts down the test, if you are in a built game, it shuts off the game
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
        Application.Quit();
    }

    public void OpenOptions()
    {
        optionsScreen.SetActive(true);
    }

    public void CloseOptions()
    {
        optionsScreen.SetActive(false);
    }

    public void OpenInstructions()
    {
        htpScreen.SetActive(true);
    }

    public void CloseInstructions()
    {
        htpScreen.SetActive(false);
    }
}
