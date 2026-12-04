using UnityEngine;
using UnityEngine.UI;

public class AudioController : MonoBehaviour
{
    [SerializeField] public AudioSource bgmSource;
    [SerializeField] public AudioSource sfxSource;
    private float bgmVolume = 1f;
    private float sfxVolume = 1f;
    [SerializeField] public Slider bgmSlider;
    [SerializeField] public Slider sfxSlider;


    void Start()
    {
        bgmVolume = PlayerPrefs.GetFloat("bgm", 0.75f); // Sets the bgm using player prefs. By default, volume is 75%
        bgmSource.volume = bgmVolume;
        bgmSlider.value = bgmVolume;

        sfxVolume = PlayerPrefs.GetFloat("sfx", 0.75f); // Doing the same for the sfx volume
        sfxSource.volume = sfxVolume;
        sfxSlider.value = sfxVolume;
    }

    void Update()
    {
        bgmSource.volume = bgmVolume;
        PlayerPrefs.SetFloat("bgm", bgmVolume);

        sfxSource.volume = sfxVolume;
        PlayerPrefs.SetFloat("sfx", sfxVolume);
    }

    // Creating the functions for updating the volume of both with sliders
    public void updateBGM(float volume)
    {
        bgmVolume = volume;
    }

    public void updateSFX(float volume)
    {
        sfxVolume = volume;
    }
}
