using UnityEngine;
using TMPro;
using System.Text;
namespace RobotFPSMinimal
{
    public class ResultsUI : MonoBehaviour
    {
        public TMP_Text titleText, totalTimeText, bestTimeText, splitsText, collectiblesText;
        public AudioSource audioSource;
        public AudioClip completeSFX, newBestSFX;
        [Header("Optional score fields")]
        public TMP_Text gameplayScoreText, collectibleScoreText, totalScoreText, enemiesDefeatedText;
        void Start()
        {
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            var run = RunTimer.Instance;
            if (run == null) { if (titleText != null) titleText.text = "No run recorded"; return; }
            if (titleText != null) titleText.text = run.Finished ? (run.NewBest ? "NEW PERSONAL BEST" : "MISSION COMPLETE") : "RUN NOT COMPLETED";
            if (totalTimeText != null) totalTimeText.text = "Total: " + RunTimer.FormatTime(run.TotalTime);
            if (bestTimeText != null) bestTimeText.text = "Best: " + RunTimer.FormatTime(run.BestTime);
            if (collectiblesText != null)
            {
                collectiblesText.text = "Collectibles: " + run.TotalCollectibles;
                if (collectibleScoreText == null) collectiblesText.text += "\nItem points: " + run.TotalCollectibleScore.ToString("N0");
                if (totalScoreText == null) collectiblesText.text += "\nTotal score: " + run.TotalScore.ToString("N0");
            }
            if (gameplayScoreText != null) gameplayScoreText.text = "Combat: " + run.TotalGameplayScore.ToString("N0");
            if (collectibleScoreText != null) collectibleScoreText.text = "Item points: " + run.TotalCollectibleScore.ToString("N0");
            if (totalScoreText != null) totalScoreText.text = "Total score: " + run.TotalScore.ToString("N0");
            if (enemiesDefeatedText != null) enemiesDefeatedText.text = "Enemies defeated: " + run.TotalEnemiesDefeated;
            if (splitsText != null)
            {
                var sb = new StringBuilder();
                foreach (var split in run.Splits) sb.AppendLine($"{split.Scene}   {RunTimer.FormatTime(split.Seconds)}   |   {split.Collectibles} items   |   {split.Score:N0} pts");
                splitsText.text = sb.ToString();
            }
            if (run.Finished && audioSource != null)
            { var clip = run.NewBest && newBestSFX != null ? newBestSFX : completeSFX; if (clip != null) audioSource.PlayOneShot(clip); }
        }
        public void Retry() { if (RunTimer.Instance != null) RunTimer.Instance.Retry(); }
    }
}
