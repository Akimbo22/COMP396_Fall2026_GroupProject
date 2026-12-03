using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuController : MonoBehaviour
{
    public void Level1Start()
    {
        SceneManager.LoadScene(2);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void ReturnToTitle()
    {
        SceneManager.LoadScene(0);
    }
}
