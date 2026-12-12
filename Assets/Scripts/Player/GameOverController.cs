using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using ModularSciFiPack;
using RobotFPSMinimal;

public class GameOverController : MonoBehaviour
{
    [Header("Background Music")]
    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private GameObject bgmPrefab;

    [Header("Music Clips")]
    [SerializeField] private AudioClip level1Music;
    [SerializeField] private AudioClip level2Music;
    [SerializeField] private AudioClip level3Music;
    [SerializeField] private AudioClip caughtMusic;

    [Header("Player")]
    [SerializeField] private SimpleFirstPersonController player;

    [Header("Game Over")]
    [SerializeField] private string gameOverScene = "GameOver";
    [SerializeField] private float deathDelay = 1f;

    [Header("Debug")]
    [SerializeField] private bool debugLogs = true;

    private AudioClip normalMusic;
    private bool alertActive;
    private bool gameOverStarted;
    private float loadAt;

    private readonly HashSet<Collider> nearbyEnemies =
        new HashSet<Collider>();

    private void Start()
    {
        SetupAudioSource();

        switch (SceneManager.GetActiveScene().name)
        {
            case "SnowBase":
                normalMusic = level1Music;
                break;

            case "InnerFacility":
                normalMusic = level2Music;
                break;

            case "MainFrame":
                normalMusic = level3Music;
                break;
        }

        if (normalMusic == null && bgmSource != null)
            normalMusic = bgmSource.clip;

        PlayMusic(normalMusic);
    }

    private void SetupAudioSource()
    {
        // Use an assigned scene AudioSource.
        if (bgmSource != null &&
            bgmSource.gameObject.scene.IsValid())
        {
            ConfigureAudioSource();
            return;
        }

        // Spawn the assigned background music prefab.
        if (bgmPrefab != null)
        {
            GameObject musicObject = Instantiate(bgmPrefab);

            musicObject.name = "BGMSource_Runtime";

            bgmSource =
                musicObject.GetComponentInChildren<AudioSource>(true);
        }
        // Support an AudioSource assigned from a prefab asset.
        else if (bgmSource != null)
        {
            bgmSource = Instantiate(bgmSource);
        }
        // Check this GameObject for an AudioSource.
        else
        {
            bgmSource = GetComponent<AudioSource>();
        }

        ConfigureAudioSource();
    }

    private void ConfigureAudioSource()
    {
        if (bgmSource == null)
        {
            Debug.LogWarning(
                "[BGM] No background music source assigned.",
                this
            );

            return;
        }

        bgmSource.loop = true;
        bgmSource.spatialBlend = 0f;
        bgmSource.enabled = true;

        if (debugLogs)
        {
            Debug.Log(
                "[BGM] Connected to " + bgmSource.name,
                this
            );
        }
    }

    private void Update()
    {
        // Automatically find the spawned player.
        if (player == null)
        {
            player = FindFirstObjectByType
                <SimpleFirstPersonController>();
        }

        // Only trigger Game Over when the player dies.
        if (player != null &&
            player.IsDead &&
            !gameOverStarted)
        {
            gameOverStarted = true;

            loadAt = Time.unscaledTime +
                     Mathf.Max(0f, deathDelay);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (debugLogs)
                Debug.Log("[GameOver] Player reached zero HP.");
        }

        if (gameOverStarted)
        {
            if (Time.unscaledTime >= loadAt)
            {
                if (Application.CanStreamedLevelBeLoaded(
                    gameOverScene))
                {
                    SceneManager.LoadScene(gameOverScene);
                }
                else
                {
                    Debug.LogError(
                        "Missing Game Over scene: " +
                        gameOverScene
                    );

                    enabled = false;
                }
            }

            return;
        }

        // Remove dead or destroyed enemies from the alert list.
        nearbyEnemies.RemoveWhere(c => !IsLivingEnemy(c));

        bool shouldPlayAlert = nearbyEnemies.Count > 0;

        if (alertActive != shouldPlayAlert)
        {
            alertActive = shouldPlayAlert;

            if (alertActive && caughtMusic != null)
                PlayMusic(caughtMusic);
            else
                PlayMusic(normalMusic);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsLivingEnemy(other))
            nearbyEnemies.Add(other);
    }

    private void OnTriggerStay(Collider other)
    {
        if (IsLivingEnemy(other))
            nearbyEnemies.Add(other);
    }

    private void OnTriggerExit(Collider other)
    {
        nearbyEnemies.Remove(other);
    }

    private bool IsLivingEnemy(Collider other)
    {
        if (other == null ||
            !other.enabled ||
            !other.gameObject.activeInHierarchy)
        {
            return false;
        }

        EnemyHealth health =
            other.GetComponentInParent<EnemyHealth>();

        return health != null && !health.IsDead;
    }

    private void PlayMusic(AudioClip clip)
    {
        if (bgmSource == null || clip == null)
            return;

        if (bgmSource.clip == clip && bgmSource.isPlaying)
            return;

        bgmSource.clip = clip;
        bgmSource.loop = true;
        bgmSource.Play();

        if (debugLogs)
        {
            Debug.Log("[BGM] Playing: " + clip.name, this);
        }
    }
}