using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SimpleTitleManager : MonoBehaviour
{
    public GameObject settingPanel;
    public AudioSource sfxAudio;
    [SerializeField] private Slider bgmSlider;
    [SerializeField] private Slider sfxSlider;

    private FishingAudioSettings audioSettings;
    private bool sfxPreviewPending;

    private void Awake()
    {
        audioSettings = FishingAudioConfig.LoadOrFallback(null);
        SyncSliders();
        ApplySfxVolume(FishingBackgroundMusic.SfxVolume);
        FishingBackgroundMusic.SfxVolumeChanged += ApplySfxVolume;

        BindSliderEvent(bgmSlider, EventTriggerType.PointerUp, FishingBackgroundMusic.SavePreferences);
        BindSliderEvent(bgmSlider, EventTriggerType.Deselect, FishingBackgroundMusic.SavePreferences);
        BindSliderEvent(sfxSlider, EventTriggerType.PointerUp, PreviewSfxOnce);
        BindSliderEvent(sfxSlider, EventTriggerType.Submit, PreviewSfxOnce);
        BindSliderEvent(sfxSlider, EventTriggerType.Deselect, FishingBackgroundMusic.SavePreferences);
    }

    private void OnDestroy()
    {
        FishingBackgroundMusic.SfxVolumeChanged -= ApplySfxVolume;
        FishingBackgroundMusic.SavePreferences();
    }

    private static void BindSliderEvent(Slider slider, EventTriggerType kind, System.Action callback)
    {
        if (slider == null) return;
        if (!slider.TryGetComponent(out EventTrigger trigger)) trigger = slider.gameObject.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = kind };
        entry.callback.AddListener(_ => callback());
        trigger.triggers.Add(entry);
    }

    private void SyncSliders()
    {
        if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(FishingBackgroundMusic.BgmVolume);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(FishingBackgroundMusic.SfxVolume);
        sfxPreviewPending = false;
    }

    private void ApplySfxVolume(float volume)
    {
        if (sfxAudio == null) return;
        sfxAudio.volume = volume;
        sfxAudio.mute = volume <= 0f;
    }

    public void PlayClick() => FishingAudioDirector.PlayConfiguredUiClick(sfxAudio, audioSettings);

    public void StartGame()
    {
        PlayClick();
        FishingBackgroundMusic.SavePreferences();
        SceneManager.LoadScene("FishingDemo");
    }

    public void ToggleSetting()
    {
        if (settingPanel == null) return;
        bool opening = !settingPanel.activeSelf;
        if (opening) SyncSliders();
        else FishingBackgroundMusic.SavePreferences();
        settingPanel.SetActive(opening);
        PlayClick();
    }

    public void SetBgmVolume(float volume) => FishingBackgroundMusic.SetBgmVolume(volume);

    public void SetSfxVolume(float volume)
    {
        if (Mathf.Approximately(volume, FishingBackgroundMusic.SfxVolume)) return;
        FishingBackgroundMusic.SetSfxVolume(volume);
        sfxPreviewPending = true;
    }

    private void PreviewSfxOnce()
    {
        if (!sfxPreviewPending) return;
        sfxPreviewPending = false;
        FishingBackgroundMusic.SavePreferences();
        PlayClick();
    }

    public void QuitGame()
    {
        PlayClick();
        FishingBackgroundMusic.SavePreferences();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
