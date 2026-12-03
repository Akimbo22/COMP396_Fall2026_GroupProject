using UnityEngine;
using UnityEngine.InputSystem;

public class PauseScreenController : MonoBehaviour
{
    [SerializeField] private GameObject pauseScreen;

    private void Start()
    {
        pauseScreen.SetActive(false);
    }

    private void Update()
    {
        if(Input.GetKeyDown(KeyCode.Escape))
        {
            if(!pauseScreen.activeInHierarchy)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                pauseScreen.SetActive(true);
                Time.timeScale = 0f;
            }
            else if(pauseScreen.activeInHierarchy)
            {
                Cursor.lockState= CursorLockMode.Locked;
                Cursor.visible = false;
                pauseScreen.SetActive(false);
                Time.timeScale = 1f;
            }
        }
    }
}
