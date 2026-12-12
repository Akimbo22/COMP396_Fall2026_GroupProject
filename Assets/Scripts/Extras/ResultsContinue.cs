using UnityEngine;
using UnityEngine.SceneManagement;

namespace RobotFPSResultsNavigation
{
    // Runtime-only scene navigation; does not replace ResultsUI or RunTimer.
    [DisallowMultipleComponent]
    public sealed class ResultsContinue : MonoBehaviour
    {
        private bool loading;

        public void ContinueToEndScreen()
        {
            if (loading) return;
            if (!Application.CanStreamedLevelBeLoaded("EndScreen"))
            {
                Debug.LogError("Results: enable EndScreen in the active Build Profile scene list.", this);
                return;
            }
            loading = true;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            // A completed RunTimer is inactive, so moving from Results to
            // EndScreen does not invalidate its completed campaign.
            SceneManager.LoadScene("EndScreen", LoadSceneMode.Single);
        }
    }
}
