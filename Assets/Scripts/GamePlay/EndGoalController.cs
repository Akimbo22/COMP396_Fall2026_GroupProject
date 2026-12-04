using UnityEngine;
using UnityEngine.SceneManagement;

public class EndGoalController : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if(other.CompareTag("Player"))
        {
            UnityEngine.SceneManagement.Scene scene = SceneManager.GetActiveScene();

            if(scene.name == "Level01")
            {
                SceneManager.LoadScene(3);
            }
            if (scene.name == "Level02")
            {
                SceneManager.LoadScene(4);
            }
            if (scene.name == "Level03")
            {
                SceneManager.LoadScene(6);
            }
        }
    }
}
