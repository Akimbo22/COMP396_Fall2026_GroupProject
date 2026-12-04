using UnityEngine;

public class MusicPlayer : MonoBehaviour
{
    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioClip menuMusic;

    private void Start()
    {
        bgmSource.clip = menuMusic;
        bgmSource.Play();
    }
}
