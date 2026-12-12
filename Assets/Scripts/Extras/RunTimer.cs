using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using ModularSciFiPack;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RobotFPSMinimal
{
    [DisallowMultipleComponent]
    public class RunTimer : MonoBehaviour
    {
        public static RunTimer Instance { get; private set; }
        [Header("Scenes")]
        [Tooltip("Campaign start scene (fixed to SnowBase at runtime).")]
        public string firstLevel = "SnowBase";
        [Tooltip("Campaign results scene (fixed to Results at runtime).")]
        public string resultsScene = "Results";
        public string recordKey = "RobotFPS.BestRun.v1";
        [Header("Scoring")]
        [Min(0)] public int defaultPointsPerCollectible = 100;
        [Header("Per-level results")]
        public bool showLevelResults = true;

        public class Split
        {
            public string Scene;
            public float Seconds;
            public int Collectibles, CollectibleScore, GameplayScore, EnemiesDefeated;
            public int Score => GameplayScore + CollectibleScore;
            public Split(string scene, float seconds) { Scene = scene; Seconds = seconds; }
        }
        readonly List<Split> splits = new List<Split>();
        public IReadOnlyList<Split> Splits => splits;
        public float LevelTime { get; private set; }
        public float CompletedTime { get; private set; }
        public float TotalTime => CompletedTime + (AwaitingContinue || Finished ? 0f : LevelTime);
        public int LevelCollectibles { get; private set; }
        public int TotalCollectibles { get; private set; }
        public int LevelCollectibleScore { get; private set; }
        public int TotalCollectibleScore { get; private set; }
        public int LevelGameplayScore { get; private set; }
        public int TotalGameplayScore { get; private set; }
        public int LevelEnemiesDefeated { get; private set; }
        public int TotalEnemiesDefeated { get; private set; }
        public int LevelScore => LevelGameplayScore + LevelCollectibleScore;
        public int TotalScore => TotalGameplayScore + TotalCollectibleScore;
        public bool Finished { get; private set; }
        public bool Failed { get; private set; }
        public bool NewBest { get; private set; }
        public bool AwaitingContinue { get; private set; }
        public bool IsScoring => active && !loading && !AwaitingContinue && !Failed && !Finished;
        public float BestTime => PlayerPrefs.GetFloat(recordKey, -1f);
        bool active, loading, ownsPause;
        int completedFrame;
        float previousTimeScale = 1f;
        string levelName, pendingDestination;
        string arrivedScene;
        SimpleFirstPersonController pausedPlayer;
        readonly List<Behaviour> pausedEventSystems = new List<Behaviour>();
        static readonly string[] Campaign = { "SnowBase", "InnerFacility", "MainFrame" };
        static int CampaignIndex(string scene) => System.Array.IndexOf(Campaign, scene);
        bool IsGameplayScene(string scene) => CampaignIndex(scene) >= 0;
        string ExpectedNext(string scene)
        {
            int i = CampaignIndex(scene);
            return i >= 0 && i + 1 < Campaign.Length ? Campaign[i + 1] : null;
        }
        GUIStyle titleStyle, labelStyle, valueStyle, buttonStyle;

        void Awake()
        {
            if (Instance != null && Instance != this) { enabled = false; Destroy(this); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            levelName = SceneManager.GetActiveScene().name;
            // This build is specifically for the three named campaign scenes.
            firstLevel = Campaign[0];
            resultsScene = "Results";
            active = IsGameplayScene(levelName);
            Debug.Log("RunTimer: Ready in " + levelName + "; scoring=" + active);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            RestorePause();
            Instance = null;
        }
        void Update()
        {
            if (Instance != this) return;
            if (IsScoring) LevelTime += Time.deltaTime;
            if (AwaitingContinue && showLevelResults) HoldSummary();
            if (!AwaitingContinue || !showLevelResults || Time.frameCount == completedFrame) return;
            // New Input System-only projects do not send runtime IMGUI mouse events.
            // Poll the same button rectangle explicitly; Enter works with either backend.
            bool enter, click;
            Vector2 pointer;
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            enter = keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
            click = mouse != null && mouse.leftButton.wasPressedThisFrame;
            pointer = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
#else
            enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            click = Input.GetMouseButtonDown(0);
            pointer = Input.mousePosition;
#endif
            if (enter || (click && ContinueButtonScreenRect().Contains(new Vector2(pointer.x, Screen.height - pointer.y)))) ContinueLevel();
        }
        Rect ContinueButtonScreenRect()
        {
            float scale = Mathf.Min(Screen.width / 660f, Screen.height / 520f);
            return new Rect((Screen.width - 600f * scale) / 2f + 30f * scale,
                (Screen.height - 470f * scale) / 2f + 411f * scale, 540f * scale, 42f * scale);
        }
        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Instance != this || mode != LoadSceneMode.Single) return;
            string incoming = scene.name;
            if (loading)
            {
                loading = false;
                BeginScene(incoming);
                return;
            }
            // Initial sceneLoaded notification follows Awake in the same scene.
            if (incoming == levelName && !AwaitingContinue && active) return;

            if (incoming == "GameOver")
            {
                AwaitingContinue = false;
                RestorePause();
                pausedPlayer = null;
                pendingDestination = arrivedScene = null;
                Finished = false;
                Failed = true;
                active = false;
                levelName = incoming;
                Debug.Log("RunTimer: GameOver; campaign failed.");
                return;
            }

            // Handle a legacy Restart button even if it loads SnowBase directly.
            if (incoming == firstLevel && (levelName != firstLevel || Failed || Finished || AwaitingContinue))
            {
                RestorePause();
                ResetRunData();
                BeginScene(incoming);
                return;
            }

            // Recover a legacy scene load that happened after an exit already
            // recorded this level. Keep the existing split, never record twice.
            if (AwaitingContinue && IsExpectedArrival(incoming))
            {
                arrivedScene = incoming;
                Debug.LogWarning("RunTimer: Legacy load during summary; preserving " + levelName + " results.");
                if (showLevelResults) PauseForSummary(); else ContinueLevel();
                return;
            }

            // Recover normal forward scene loads that bypassed LevelExit.
            // The previous level's counters still exist in this persistent manager.
            if (IsScoring && IsExpectedArrival(incoming))
            {
                bool final = levelName == Campaign[Campaign.Length - 1];
                string destination = final ? resultsScene : incoming;
                if (!Application.CanStreamedLevelBeLoaded(destination))
                {
                    Debug.LogError("RunTimer: Enable scene in Build Profiles: " + destination);
                    active = false;
                    Failed = true;
                    return;
                }
                arrivedScene = incoming;
                RecordCompletion(final, destination);
                Debug.LogWarning("RunTimer: Recovered direct transition from " + levelName + " to " + incoming + ".");
                if (showLevelResults) PauseForSummary(); else ContinueLevel();
                return;
            }

            // Results -> EndScreen is a normal completed campaign transition.
            if (Finished && !AwaitingContinue)
            {
                levelName = incoming;
                active = false;
                return;
            }
            // Do not allow arbitrary scene skips to count as a successful run.
            if (AwaitingContinue || (active && incoming != levelName))
            {
                AwaitingContinue = false;
                RestorePause();
                pausedPlayer = null;
                pendingDestination = arrivedScene = null;
                Finished = false;
                Failed = true;
                active = false;
                Debug.LogWarning("RunTimer: Unexpected transition " + levelName + " -> " + incoming + "; run stopped.");
            }
            levelName = incoming;
            active = !Finished && !Failed && IsGameplayScene(incoming);
        }

        bool IsExpectedArrival(string incoming)
        {
            string next = ExpectedNext(levelName);
            if (next != null) return incoming == next;
            return levelName == Campaign[Campaign.Length - 1] &&
                (incoming == resultsScene || incoming == "EndScreen");
        }

        void BeginScene(string scene)
        {
            levelName = scene;
            LevelTime = 0f;
            LevelCollectibles = LevelCollectibleScore = LevelGameplayScore = LevelEnemiesDefeated = 0;
            pendingDestination = arrivedScene = null;
            active = !Finished && !Failed && IsGameplayScene(scene);
            Debug.Log("RunTimer: Entered " + scene + "; scoring=" + active + "; campaign score=" + TotalScore);
        }

        // Existing robot controller calls this method. Count and score each unit exactly once.
        public void AddCollectibles(int amount)
        {
            if (!IsScoring || amount <= 0) return;
            LevelCollectibles += amount;
            TotalCollectibles += amount;
            AdjustCollectiblePoints(amount * Mathf.Max(0, defaultPointsPerCollectible));
        }
        // Pickup uses this to adjust the default award to a custom per-unit value.
        public void AdjustCollectiblePoints(int adjustment)
        {
            if (!IsScoring) return;
            int applied = Mathf.Max(0, LevelCollectibleScore + adjustment) - LevelCollectibleScore;
            LevelCollectibleScore += applied;
            TotalCollectibleScore += applied;
        }
        public void AddGameplayScore(int points)
        {
            if (!IsScoring || points <= 0) return;
            LevelGameplayScore += points;
            TotalGameplayScore += points;
        }
        public void RecordEnemyDefeat(int points)
        {
            if (!IsScoring) return;
            LevelEnemiesDefeated++;
            TotalEnemiesDefeated++;
            AddGameplayScore(points);
        }
        public bool CompleteLevel(string nextScene)
        {
            if (!IsScoring) return false;
            // For this campaign, the scene order is authoritative. This also
            // repairs older LevelExit components with stale or blank destinations.
            bool final = levelName == Campaign[Campaign.Length - 1];
            string destination = final ? resultsScene : ExpectedNext(levelName);
            if (string.IsNullOrWhiteSpace(destination) || !Application.CanStreamedLevelBeLoaded(destination))
            {
                Debug.LogError("RunTimer: Enable scene in Build Profiles: " + destination);
                return false;
            }
            if ((!final && nextScene != destination) || (final && !string.IsNullOrWhiteSpace(nextScene)))
                Debug.LogWarning("RunTimer: Correcting exit destination for " + levelName + " to " + destination);
            arrivedScene = null;
            RecordCompletion(final, destination);
            if (showLevelResults) PauseForSummary(); else ContinueLevel();
            return true;
        }

        void RecordCompletion(bool final, string destination)
        {
            active = false;
            splits.Add(new Split(levelName, LevelTime) {
                Collectibles = LevelCollectibles, CollectibleScore = LevelCollectibleScore,
                GameplayScore = LevelGameplayScore, EnemiesDefeated = LevelEnemiesDefeated
            });
            CompletedTime += LevelTime;
            pendingDestination = destination;
            AwaitingContinue = true;
            completedFrame = Time.frameCount;
            Finished = final;
            // Standalone Level 2/3 tests must not overwrite the full campaign best.
            if (final && splits.Count == Campaign.Length)
            {
                bool fullCampaign = true;
                for (int i = 0; i < Campaign.Length; i++)
                    if (splits[i].Scene != Campaign[i]) fullCampaign = false;
                float best = BestTime;
                NewBest = fullCampaign && (best < 0f || CompletedTime < best);
                if (NewBest) { PlayerPrefs.SetFloat(recordKey, CompletedTime); PlayerPrefs.Save(); }
            }
            Debug.Log("RunTimer: Recorded " + levelName + " | score=" + LevelScore + " | total=" + TotalScore + " | next=" + destination);
        }

        void PauseForSummary()
        {
            if (!ownsPause) { previousTimeScale = Time.timeScale; ownsPause = true; }
            Time.timeScale = 0f;

            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (behaviour != null && behaviour.isActiveAndEnabled &&
                    behaviour.GetType().FullName == "UnityEngine.EventSystems.EventSystem")
                {
                    pausedEventSystems.Add(behaviour);
                    behaviour.enabled = false;
                }
            }
            HoldSummary();
        }

        void HoldSummary()
        {
            if (pausedPlayer == null)
            {
                var player = FindFirstObjectByType<SimpleFirstPersonController>();
                if (player != null && player.isActiveAndEnabled && !player.IsDead)
                {
                    pausedPlayer = player;
                    player.enabled = false;
                }
            }
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void ContinueLevel()
        {
            if (!AwaitingContinue || loading) return;
            string destination = pendingDestination;
            if (string.IsNullOrWhiteSpace(destination) || !Application.CanStreamedLevelBeLoaded(destination))
            { Debug.LogError("RunTimer: Scene unavailable: " + destination); return; }
            bool alreadyThere = arrivedScene == destination && SceneManager.GetActiveScene().name == destination;
            AwaitingContinue = false;
            RestorePause();
            Time.timeScale = 1f;
            if (alreadyThere)
            {
                // The original loader has already opened the next level.
                // Resume it rather than loading it a second time.
                var player = pausedPlayer;
                pausedPlayer = null;
                BeginScene(destination);
                if (player != null && !player.IsDead) player.enabled = true;
                return;
            }
            pausedPlayer = null;
            loading = true;
            LevelTime = 0f;
            SceneManager.LoadScene(destination);
        }

        void RestorePause()
        {
            if (ownsPause) { Time.timeScale = previousTimeScale; ownsPause = false; }
            foreach (var behaviour in pausedEventSystems)
                if (behaviour != null) behaviour.enabled = true;
            pausedEventSystems.Clear();
        }

        public void FailRun()
        {
            if (!Finished && !AwaitingContinue) { Failed = true; active = false; }
        }

        void ResetRunData()
        {
            splits.Clear(); LevelTime = CompletedTime = 0f;
            LevelCollectibles = TotalCollectibles = 0;
            LevelCollectibleScore = TotalCollectibleScore = 0;
            LevelGameplayScore = TotalGameplayScore = 0;
            LevelEnemiesDefeated = TotalEnemiesDefeated = 0;
            Finished = Failed = NewBest = AwaitingContinue = active = false;
            pendingDestination = arrivedScene = null;
            pausedPlayer = null;
        }

        public void Retry()
        {
            if (loading || !Application.CanStreamedLevelBeLoaded(firstLevel)) { Debug.LogError("RunTimer: First level is missing from Scene List: " + firstLevel); return; }
            RestorePause();
            ResetRunData();
            loading = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene(firstLevel);
        }
        public static string FormatTime(float seconds)
        {
            if (seconds < 0f) return "--:--.---";
            long ms = (long)System.Math.Floor(seconds * 1000.0);
            return $"{ms / 60000:00}:{(ms / 1000) % 60:00}.{ms % 1000:000}";
        }

        // Built-in immediate-mode UI: no prefab, EventSystem or additional input package required.
        void OnGUI()
        {
            if (Instance != this || !AwaitingContinue || !showLevelResults) return;
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 27, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                titleStyle.normal.textColor = new Color(0.32f, 0.91f, 1f);
                labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleLeft };
                labelStyle.normal.textColor = new Color(0.77f, 0.85f, 0.9f);
                valueStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold };
                valueStyle.normal.textColor = Color.white;
                buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold };
            }
            int oldDepth = GUI.depth;
            Matrix4x4 oldMatrix = GUI.matrix;
            Color oldColor = GUI.color;
            GUI.depth = -100;
            GUI.matrix = Matrix4x4.identity;
            GUI.color = new Color(0.02f, 0.035f, 0.06f, 0.92f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            float scale = Mathf.Min(Screen.width / 660f, Screen.height / 520f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 600f * scale) / 2f, (Screen.height - 470f * scale) / 2f, 0), Quaternion.identity, new Vector3(scale, scale, 1));
            GUI.color = new Color(0.065f, 0.11f, 0.16f, 1f);
            GUI.DrawTexture(new Rect(0, 0, 600, 470), Texture2D.whiteTexture);
            GUI.color = new Color(0.25f, 0.8f, 0.95f);
            GUI.DrawTexture(new Rect(0, 0, 600, 3), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(20, 15, 560, 42), Finished ? "MISSION COMPLETE" : "LEVEL COMPLETE", titleStyle);
            GUI.Label(new Rect(30, 62, 540, 28), levelName, labelStyle);
            Row(110, "Completion time", FormatTime(LevelTime));
            Row(149, "Enemies defeated", LevelEnemiesDefeated.ToString());
            Row(188, "Gameplay score", LevelGameplayScore.ToString("N0"));
            Row(227, "Collectibles found", LevelCollectibles.ToString());
            Row(266, "Collectible score", LevelCollectibleScore.ToString("N0"));
            Row(315, "TOTAL LEVEL SCORE", LevelScore.ToString("N0"));
            Row(354, "Campaign score", TotalScore.ToString("N0"));
            string button = Finished ? (string.IsNullOrWhiteSpace(pendingDestination) ? "Restart run" : "View campaign results") : "Continue to next level";
            button += "  [Enter]";
            bool pressed = GUI.Button(new Rect(30, 411, 540, 42), button, buttonStyle);
            GUI.matrix = oldMatrix; GUI.color = oldColor; GUI.depth = oldDepth;
            if (pressed && Time.frameCount != completedFrame) ContinueLevel();
        }
        void Row(float y, string label, string value)
        {
            GUI.Label(new Rect(30, y, 320, 30), label, labelStyle);
            GUI.Label(new Rect(350, y, 220, 30), value, valueStyle);
        }
    }
}
