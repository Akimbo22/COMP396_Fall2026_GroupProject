using UnityEngine;
using UnityEngine.SceneManagement;

public class EndGoalController : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if(other.CompareTag("Player"))
        {
            UnityEngine.SceneManagement.Scene scene = SceneManager.GetActiveScene();

            if(scene.name == "SnowBase")
            {
                SceneManager.LoadScene(3);
            }
            if (scene.name == "InnerFacility")
            {
                SceneManager.LoadScene(4);
            }
            if (scene.name == "MainFrame")
            {
                SceneManager.LoadScene(6);
            }
        }
    }
}
