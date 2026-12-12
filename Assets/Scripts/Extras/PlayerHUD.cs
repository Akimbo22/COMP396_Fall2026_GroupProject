using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ModularSciFiPack;
namespace RobotFPSMinimal
{
    public class PlayerHUD : MonoBehaviour
    {
        public SimpleFirstPersonController player;
        public Slider hpBar;
        public TMP_Text hpText, collectiblesText, levelTimeText, totalTimeText, powerupText;
        public bool showTimer = true;
        [Header("Ammunition (optional)")]
        public TMP_Text ammoText;
        [Header("Optional score text fields")]
        public TMP_Text gameplayScoreText, collectibleScoreText, levelScoreText, campaignScoreText;
        void Start() { if (player == null) player = FindFirstObjectByType<SimpleFirstPersonController>(); }
        void Update()
        {
            var timer = RunTimer.Instance;
            if (player != null)
            {
                if (hpBar != null) { hpBar.maxValue = player.maxHP; hpBar.value = player.CurrentHP; }
                if (hpText != null) hpText.text = $"{player.CurrentHP} / {player.maxHP}";
                if (ammoText != null) ammoText.text = player.useLimitedAmmo
                    ? $"AMMO: {player.CurrentAmmo} / {Mathf.Max(1, player.maxAmmo)}"
                    : "AMMO: UNLIMITED";
                if (powerupText != null)
                {
                    string s = player.SpeedBoostRemaining > 0 ? $"SPEED {player.SpeedBoostRemaining:0.0}s" : "";
                    if (player.DamageBoostRemaining > 0) s += (s.Length > 0 ? "\n" : "") + $"DAMAGE {player.DamageBoostRemaining:0.0}s";
                    powerupText.text = s;
                }
            }
            if (collectiblesText != null)
            {
                collectiblesText.text = "Collectibles: " + (timer != null ? timer.LevelCollectibles : player != null ? player.Collectibles : 0);
                if (timer != null && levelScoreText == null) collectiblesText.text += "  |  Score: " + timer.LevelScore.ToString("N0");
                if (timer != null && collectibleScoreText == null) collectiblesText.text += "\nItem points: " + timer.LevelCollectibleScore.ToString("N0");
            }
            if (levelTimeText != null) { levelTimeText.enabled = showTimer; if (showTimer && timer != null) levelTimeText.text = "Level: " + RunTimer.FormatTime(timer.LevelTime); }
            if (totalTimeText != null) { totalTimeText.enabled = showTimer; if (showTimer && timer != null) totalTimeText.text = "Total: " + RunTimer.FormatTime(timer.TotalTime); }
            if (timer == null) return;
            if (gameplayScoreText != null) gameplayScoreText.text = "Combat: " + timer.LevelGameplayScore.ToString("N0");
            if (collectibleScoreText != null) collectibleScoreText.text = "Item points: " + timer.LevelCollectibleScore.ToString("N0");
            if (levelScoreText != null) levelScoreText.text = "Score: " + timer.LevelScore.ToString("N0");
            if (campaignScoreText != null) campaignScoreText.text = "Campaign: " + timer.TotalScore.ToString("N0");
        }
    }
}
