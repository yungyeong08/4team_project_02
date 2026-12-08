using System;
using UnityEngine;

/// <summary>Keeps the fishing game's background music playing across scene changes.</summary>
public sealed class FishingBackgroundMusic : MonoBehaviour
{
    private const string MusicResourcePath = "Audio/BGM/Stillness_at_the_Pier";
    private const float DefaultVolume = 0.3f;

    private const string BgmVolumeKey = "Fishing.Audio.Bgm";
    private const string SfxVolumeKey = "Fishing.Audio.Sfx";
    private static FishingBackgroundMusic instance;
    private static bool loadedPreferences;
    private static float bgmVolume = 1f;
    private static float sfxVolume = 1f;
    public static event Action<float> SfxVolumeChanged;
    public static float BgmVolume { get { LoadPreferences(); return bgmVolume; } }
    public static float SfxVolume { get { LoadPreferences(); return sfxVolume; } }
    private AudioSource musicSource;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        loadedPreferences = false;
        SfxVolumeChanged = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsurePlayerExists()
    {
        if (instance != null) return;

        var musicObject = new GameObject("Background Music");
        instance = musicObject.AddComponent<FishingBackgroundMusic>();
        DontDestroyOnLoad(musicObject);
    }

    private static string PreferenceKey(string key)
    {
#if UNITY_EDITOR
        string isolated = Environment.GetEnvironmentVariable("FISHING_AUDIO_TEST_PREFS");
        if (!string.IsNullOrWhiteSpace(isolated)) return isolated + "." + key;
#endif
        return key;
    }

    private static void LoadPreferences()
    {
        if (loadedPreferences) return;
        bgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PreferenceKey(BgmVolumeKey), 1f));
        sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PreferenceKey(SfxVolumeKey), 1f));
        loadedPreferences = true;
    }

    public static void SetBgmVolume(float value)
    {
        LoadPreferences();
        value = Mathf.Clamp01(value);
        if (bgmVolume == value) return;
        bgmVolume = value;
        PlayerPrefs.SetFloat(PreferenceKey(BgmVolumeKey), value);
        if (instance != null) instance.ApplyMusicVolume();
    }

    public static void SetSfxVolume(float value)
    {
        LoadPreferences();
        value = Mathf.Clamp01(value);
        if (sfxVolume == value) return;
        sfxVolume = value;
        PlayerPrefs.SetFloat(PreferenceKey(SfxVolumeKey), value);
        SfxVolumeChanged?.Invoke(value);
    }

    public static void SavePreferences() => PlayerPrefs.Save();

    private void ApplyMusicVolume()
    {
        if (musicSource == null) return;
        musicSource.volume = DefaultVolume * BgmVolume;
        musicSource.mute = BgmVolume <= 0f;
    }

    private void OnApplicationQuit() => SavePreferences();

    public static void UseStoryMusic(AudioClip clip)
    {
        if (instance?.musicSource == null) return;
        AudioClip chosen = clip != null ? clip : Resources.Load<AudioClip>(MusicResourcePath);
        if (chosen == null || instance.musicSource.clip == chosen) return;
        instance.musicSource.clip = chosen;
        instance.musicSource.Play();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        AudioClip musicClip = Resources.Load<AudioClip>(MusicResourcePath);
        if (musicClip == null) return;

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.clip = musicClip;
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.spatialBlend = 0f;
        ApplyMusicVolume();
        musicSource.priority = 200;
        musicSource.Play();
    }
}
