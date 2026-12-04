using UnityEngine;

/// <summary>Keeps the fishing game's background music playing across scene changes.</summary>
public sealed class FishingBackgroundMusic : MonoBehaviour
{
    private const string MusicResourcePath = "Audio/BGM/Stillness_at_the_Pier";
    private const float DefaultVolume = 0.3f;

    private static FishingBackgroundMusic instance;
    private AudioSource musicSource;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsurePlayerExists()
    {
        if (instance != null) return;

        var musicObject = new GameObject("Background Music");
        instance = musicObject.AddComponent<FishingBackgroundMusic>();
        DontDestroyOnLoad(musicObject);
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
        musicSource.volume = DefaultVolume;
        musicSource.priority = 200;
        musicSource.Play();
    }
}
