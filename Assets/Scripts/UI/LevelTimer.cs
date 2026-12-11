using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelTimer : MonoBehaviour
{
    [SerializeField] private TMP_Text finalTimeText;
    private float levelTimer = 0;
    private int finalTime;
    private bool isLevelBeat = false;

    private void Start()
    {
        string sceneName = SceneManager.GetActiveScene().name;

        if (sceneName == "Level01" || sceneName == "Level02" || sceneName == "Level03")
        {
            Timer();
        }

        if (sceneName == "EndScreen")
        {
            int level1Time = (int)PlayerPrefs.GetFloat("Level01Time", 0);
            int level2Time = (int)PlayerPrefs.GetFloat("Level02Time", 0);
            int level3Time = (int)PlayerPrefs.GetFloat("Level03Time", 0);

            // Combines the times for each level
            finalTime = level1Time + level2Time + level3Time;

            if (finalTime > 999) finalTime = 999; // Use 999 as a max time

            finalTimeText.text = finalTime.ToString(); // Applies the final time to the final time text for the end
            // Finally, we clear the keys to avoid any issues when replaying
            PlayerPrefs.DeleteKey("Level01Time");
            PlayerPrefs.DeleteKey("Level02Time");
            PlayerPrefs.DeleteKey("Level03Time");
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if(other.CompareTag("Player"))
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName == "Level01" || sceneName == "Level02")
            {
                isLevelBeat = true;
            }
        }
        if(other.CompareTag("Bullet"))
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName == "Level03")
            {
                isLevelBeat = true;
            }
        }
    }

    private void Timer()
    {
        string sceneName = SceneManager.GetActiveScene().name;

        levelTimer += Time.deltaTime;

        if(isLevelBeat == true)
        {
            PlayerPrefs.SetFloat($"{sceneName}Time", levelTimer);
        }
    }
}
