using System.Collections;
using UnityEngine;

public enum FishingSurfaceType
{
    Grass,
    Dirt,
    Wood,
    WaterEdge
}

[System.Serializable]
public sealed class FishingAudioSettings
{
    [Header("Playback")]
    public bool SoundEffectsEnabled = false;

    [Header("Fishing result clips")]
    [Tooltip("물고기를 실제로 건져 올리는 순간 재생됩니다.")]
    public AudioClip FishCatchSfx;
    [Tooltip("처음 발견한 물고기의 NEW 표시와 함께 재생됩니다.")]
    public AudioClip NewFishSfx;

    [Header("World and fishing clips")]
    [Tooltip("잔디에서 실제로 이동할 때 무작위로 재생할 발걸음입니다.")]
    public AudioClip[] FootstepGrassClips = new AudioClip[3];
    public AudioClip FishingCast;
    public AudioClip WaterSplash;
    public AudioClip FishBite;
    public AudioClip FishingReel;

    [Header("Economy and reward clips")]
    public AudioClip Sell;
    public AudioClip SellAll;
    public AudioClip Purchase;
    [Tooltip("빚 상환 전용 효과음입니다. 적절한 클립이 준비될 때까지 비워둡니다.")]
    public AudioClip DebtRepay;
    public AudioClip QuestComplete;

    [Header("UI clips")]
    public AudioClip UiClick;
    public AudioClip MenuOpen;
    public AudioClip MenuClose;

    [Header("Volume")]
    [Range(0f, 1f)] public float FishCatchVolume = .78f;
    [Range(0f, 1f)] public float NewFishVolume = .68f;
    [Range(0f, 1f)] public float BiteVolume = .82f;
    [Range(0f, 1f)] public float ActionVolume = .68f;
    [Range(0f, 1f)] public float RewardVolume = .72f;
    [Range(0f, 1f)] public float FootstepVolume = .72f;
    [Range(.25f, .7f)] public float FootstepInterval = .42f;
    [Range(.8f, 1f)] public float FootstepPitchMin = .97f;
    [Range(1f, 1.2f)] public float FootstepPitchMax = 1.03f;
    [Range(0f, 1f)] public float UiVolume = .50f;
    [Range(0f, 1f)] public float MenuVolume = .30f;
    [Range(0f, 1f)] public float ReelVolume = .78f;
    [Range(.03f, .08f)] public float ReelFadeDuration = .05f;
    [Min(0f)] public float NewFishDelay = .56f;
    [Min(0f)] public float QuestCompleteDelay = .72f;
}

/// <summary>Central replaceable SFX hooks. Missing clips stay silent; no synthetic fallback tones are generated.</summary>
public sealed class FishingAudioDirector : MonoBehaviour
{
    private AudioSource source;
    private AudioSource uiSource;
    private AudioSource reelSource;
    private AudioSource footstepSource;
    private PixelCharacter player;
    private FishingAudioSettings settings;
    private Coroutine catchSequence;
    private Coroutine questSequence;
    private bool reelRequested;
    private float reelEnvelope;
    private float footstepTimer;
    private int lastFootstepIndex = -1;

    public FishingSurfaceType CurrentSurface { get; set; } = FishingSurfaceType.Grass;

    public void Setup(PixelCharacter playerCharacter, FishingAudioSettings audioSettings)
    {
        player = playerCharacter;
        settings = audioSettings ?? new FishingAudioSettings();
        if (!settings.SoundEffectsEnabled) return;

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 1f;

        if (settings.FootstepGrassClips != null && settings.FootstepGrassClips.Length > 0)
        {
            footstepSource = gameObject.AddComponent<AudioSource>();
            footstepSource.playOnAwake = false;
            footstepSource.spatialBlend = 0f;
            footstepSource.volume = 1f;
        }

        if (settings.UiClick != null || settings.MenuOpen != null || settings.MenuClose != null)
        {
            uiSource = gameObject.AddComponent<AudioSource>();
            uiSource.playOnAwake = false;
            uiSource.spatialBlend = 0f;
            uiSource.volume = 1f;
        }

        if (settings.FishingReel != null)
        {
            reelSource = gameObject.AddComponent<AudioSource>();
            reelSource.playOnAwake = false;
            reelSource.spatialBlend = 0f;
            reelSource.clip = settings.FishingReel;
            reelSource.loop = true;
            reelSource.pitch = 1f;
            reelSource.volume = 0f;
        }
        FishingBackgroundMusic.SfxVolumeChanged += ApplySfxVolume;
        ApplySfxVolume(FishingBackgroundMusic.SfxVolume);
    }

    private void ApplySfxVolume(float volume)
    {
        SetSourceGain(source, volume);
        SetSourceGain(uiSource, volume);
        SetSourceGain(footstepSource, volume);
        SetSourceGain(reelSource, reelEnvelope * volume);
    }

    private static void SetSourceGain(AudioSource output, float gain)
    {
        if (output == null) return;
        output.volume = Mathf.Clamp01(gain);
        output.mute = gain <= 0f;
    }

    private void Update()
    {
        UpdateFootsteps();
        if (reelSource == null) return;

        float targetVolume = reelRequested && CanPlay ? Mathf.Clamp01(settings.ReelVolume) : 0f;
        float fadeDuration = Mathf.Max(.01f, settings.ReelFadeDuration);
        reelEnvelope = Mathf.MoveTowards(reelEnvelope, targetVolume, Time.unscaledDeltaTime / fadeDuration);
        SetSourceGain(reelSource, reelEnvelope * FishingBackgroundMusic.SfxVolume);

        if (!reelRequested && reelSource.isPlaying && reelEnvelope <= .001f)
        {
            reelSource.Stop();
            reelSource.time = 0f;
        }
    }

    private void UpdateFootsteps()
    {
        bool walkingOnGrass = CanPlay && footstepSource != null && player != null && player.isActiveAndEnabled &&
                              player.IsMoving && !player.IsFishing && CurrentSurface == FishingSurfaceType.Grass;
        if (!walkingOnGrass)
        {
            footstepTimer = 0f;
            if (footstepSource != null && footstepSource.isPlaying) footstepSource.Stop();
            return;
        }

        footstepTimer -= Time.deltaTime;
        if (footstepTimer > 0f) return;

        AudioClip[] clips = settings.FootstepGrassClips;
        int availableCount = 0;
        for (int i = 0; i < clips.Length; i++)
            if (clips[i] != null) availableCount++;
        if (availableCount == 0) return;

        int selected = Random.Range(0, clips.Length);
        for (int attempt = 0; attempt < clips.Length * 2 &&
             (clips[selected] == null || (availableCount > 1 && selected == lastFootstepIndex)); attempt++)
            selected = (selected + 1) % clips.Length;
        if (clips[selected] == null) return;

        footstepSource.Stop();
        footstepSource.pitch = Random.Range(settings.FootstepPitchMin, settings.FootstepPitchMax);
        footstepSource.PlayOneShot(clips[selected], Mathf.Clamp01(settings.FootstepVolume));
        lastFootstepIndex = selected;
        float paceMultiplier = player.IsRunning ? .76f : 1f;
        footstepTimer = Mathf.Max(.1f, settings.FootstepInterval * paceMultiplier);
    }

    // Reeling uses one continuously looping source instead of replaying short one-shots,
    // so the whole minigame has one continuous tension sound.
    public void PlayStoryCue(AudioClip clip) => PlayPrimary(clip, settings?.RewardVolume ?? .7f);

    public void PlayCast() => PlayPrimary(settings?.FishingCast, settings?.ActionVolume ?? 0f);
    public void PlaySplash() => PlayPrimary(settings?.WaterSplash, (settings?.ActionVolume ?? 0f) * .9f);
    public void PlayBite() => PlayPrimary(settings?.FishBite, settings?.BiteVolume ?? 0f);

    public void SetReeling(bool active)
    {
        if (!CanPlay || reelSource == null) return;
        reelRequested = active;
        if (!active || reelSource.isPlaying) return;

        reelEnvelope = 0f;
        SetSourceGain(reelSource, 0f);
        reelSource.pitch = 1f;
        reelSource.Play();
    }

    public void StopReel(bool immediate = false)
    {
        reelRequested = false;
        if (!immediate || reelSource == null) return;
        reelSource.Stop();
        reelEnvelope = 0f;
        SetSourceGain(reelSource, 0f);
        reelSource.time = 0f;
    }

    public void PlaySell(bool all)
    {
        if (settings == null) return;
        AudioClip clip = all && settings.SellAll != null ? settings.SellAll : settings.Sell;
        PlayPrimary(clip, settings.RewardVolume);
    }

    public void PlayPurchase() => PlayPrimary(settings?.Purchase, settings?.RewardVolume ?? 0f);
    public void PlayDebtRepay() => PlayPrimary(settings?.DebtRepay, settings?.RewardVolume ?? 0f);

    public void PlayQuestComplete() => PlayPrimary(settings?.QuestComplete, settings?.RewardVolume ?? 0f);

    public void PlayQuestCompleteDelayed(float delay = -1f)
    {
        if (!CanPlay || settings.QuestComplete == null) return;
        if (questSequence != null) StopCoroutine(questSequence);
        float resolvedDelay = delay >= 0f ? delay : settings.QuestCompleteDelay;
        questSequence = StartCoroutine(DelayedQuest(resolvedDelay));
    }

    public void PlayUiClick() => PlayConfiguredUiClick(uiSource, settings);

    public static void PlayConfiguredUiClick(AudioSource channel, FishingAudioSettings configured)
    {
        if (channel == null || configured?.SoundEffectsEnabled != true || configured.UiClick == null) return;
        SetSourceGain(channel, FishingBackgroundMusic.SfxVolume);
        if (channel.mute) return;
        channel.Stop();
        channel.pitch = 1f;
        channel.PlayOneShot(configured.UiClick, Mathf.Clamp01(configured.UiVolume));
    }
    public void PlayMenuOpen() => PlayUi(settings?.MenuOpen, settings?.MenuVolume ?? 0f);
    public void PlayMenuClose() => PlayUi(settings?.MenuClose, settings?.MenuVolume ?? 0f);

    public void PlayCatchSuccess()
    {
        if (catchSequence != null)
        {
            StopCoroutine(catchSequence);
            catchSequence = null;
        }
        PlayPrimary(settings?.FishCatchSfx, settings?.FishCatchVolume ?? 0f);
    }

    public void PlayCatchSequence(bool isNewFish)
    {
        if (!CanPlay) return;
        if (catchSequence != null) StopCoroutine(catchSequence);
        catchSequence = StartCoroutine(CatchSequence(isNewFish));
    }

    private IEnumerator CatchSequence(bool isNewFish)
    {
        PlayPrimary(settings.FishCatchSfx, settings.FishCatchVolume);
        if (isNewFish)
        {
            // The result panel appears after its short reveal delay. Let the NEW badge become
            // visible first, then play the discovery cue without overlapping the catch sound.
            yield return new WaitForSecondsRealtime(settings.NewFishDelay);
            yield return WaitForCurrentSound();
            PlayPrimary(settings.NewFishSfx, settings.NewFishVolume);
        }
        catchSequence = null;
    }

    private IEnumerator DelayedQuest(float delay)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, delay));
        yield return WaitForCurrentSound();
        PlayQuestComplete();
        questSequence = null;
    }

    private IEnumerator WaitForCurrentSound()
    {
        while (CanPlay && source.isPlaying) yield return null;
    }

    private bool CanPlay => settings != null && settings.SoundEffectsEnabled && source != null;

    private void PlayPrimary(AudioClip clip, float volume)
    {
        if (!CanPlay || clip == null) return;
        // A single primary source enforces "one action = one important sound". A newer gameplay
        // action may replace an older cue, but important cues never stack into a noisy cluster.
        source.Stop();
        source.pitch = 1f;
        source.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    private void PlayUi(AudioClip clip, float volume)
    {
        if (!CanPlay || clip == null || uiSource == null) return;
        // Restart on the dedicated UI channel so each accepted button click produces one cue
        // without cutting off a sale/reward sound on the primary gameplay channel.
        uiSource.Stop();
        uiSource.pitch = 1f;
        uiSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    private void OnDisable()
    {
        StopReel(true);
        if (footstepSource != null) footstepSource.Stop();
    }

    private void OnDestroy()
    {
        FishingBackgroundMusic.SfxVolumeChanged -= ApplySfxVolume;
        StopReel(true);
        if (footstepSource != null) footstepSource.Stop();
    }
}
