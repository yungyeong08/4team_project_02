using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Uses Unity's mixed listener output, not the slider labels, to verify the audio routing.</summary>
public sealed class FishingAudioReview
{
    private const string Running = "Fishing.AudioReview";
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static IEnumerator checks;
    private static CustomYieldInstruction waiting;
    private readonly float[] buffer = new float[1024];

    public static void StartReview()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("FISHING_AUDIO_TEST_PREFS")))
            throw new InvalidOperationException("An isolated audio preferences prefix is required.");
        EditorSceneManager.OpenScene("Assets/Scenes/StartScene.unity");
        SessionState.SetBool(Running, true);
        Attach();
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Attach()
    {
        if (!SessionState.GetBool(Running, false)) return;
        EditorApplication.playModeStateChanged -= StateChanged;
        EditorApplication.playModeStateChanged += StateChanged;
    }

    private static void StateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            Application.runInBackground = true;
            EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
            checks = new FishingAudioReview().Verify();
            waiting = null;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            int result = SessionState.GetInt(Running + ".Exit", 1);
            SessionState.SetBool(Running, false);
            EditorApplication.Exit(result);
        }
    }

    private static void Tick()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if (waiting != null && waiting.keepWaiting) return;
        try
        {
            if (checks.MoveNext())
            {
                waiting = checks.Current as CustomYieldInstruction;
                return;
            }
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Complete(1);
            return;
        }
        Complete(0);
    }

    private static void Complete(int status)
    {
        EditorApplication.update -= Tick;
        SessionState.SetInt(Running + ".Exit", status);
        EditorApplication.ExitPlaymode();
    }

    private IEnumerator Verify()
    {
        yield return null;
        SimpleTitleManager menu = Object.FindFirstObjectByType<SimpleTitleManager>();
        Require(menu != null, "active uGUI title manager");
        menu.ToggleSetting();
        Slider bgm = Field<Slider>(menu, "bgmSlider");
        Slider sfx = Field<Slider>(menu, "sfxSlider");
        AudioSource music = Object.FindFirstObjectByType<FishingBackgroundMusic>().GetComponent<AudioSource>();
        Require(bgm != null && sfx != null, "scene sliders are wired");
        if (Environment.GetEnvironmentVariable("FISHING_AUDIO_CHECK_RELAUNCH") == "1")
        {
            Require(bgm.value == .5f && sfx.value == .5f && Mathf.Approximately(music.volume, .15f),
                "fresh Unity process restores both sliders and actual BGM gain");
            Debug.Log("AUDIO_RELAUNCH_OK: preferences restored on startup.");
            yield break;
        }
        Require(sfx.onValueChanged.GetPersistentMethodName(0) == "SetSfxVolume", "SFX dynamic OnValueChanged");
        Require(bgm.onValueChanged.GetPersistentMethodName(0) == "SetBgmVolume", "BGM dynamic OnValueChanged");
        AudioClip tone = AudioClip.Create("Audio verification only", 24000, 1, 48000, false);
        var samples = new float[24000];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = Mathf.Sin(i * Mathf.PI * 2 * 400 / 48000) * .25f;
        Require(tone.SetData(samples, 0), "test signal uploaded");

        menu.sfxAudio.Stop();
        sfx.value = 0;
        FishingBackgroundMusic.UseStoryMusic(tone);
        var bgmRms = new float[3];
        for (int i = 0; i < 3; i++)
        {
            bgm.value = i * .5f;
            yield return new WaitForSecondsRealtime(.28f);
            bgmRms[i] = Rms();
        }
        CheckMixedOutput("BGM", bgmRms);
        bgm.value = 0;

        sfx.value = .5f;
        sfx.value = 1f;
        Require(!menu.sfxAudio.isPlaying, "changing a slider does not replay click sounds");
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        ExecuteEvents.Execute(sfx.gameObject, pointer, ExecuteEvents.pointerUpHandler);
        Require(menu.sfxAudio.isPlaying, "releasing the SFX slider plays the shared click");
        menu.sfxAudio.Stop();
        ExecuteEvents.Execute(sfx.gameObject, pointer, ExecuteEvents.pointerUpHandler);
        Require(!menu.sfxAudio.isPlaying, "release preview is one-shot");
        bgm.value = .5f;
        sfx.value = .5f;
        menu.ToggleSetting();
        menu.ToggleSetting();
        Require(bgm.value == .5f && sfx.value == .5f, "reopening settings preserves both sliders");

        menu.StartGame();
        yield return new WaitForSecondsRealtime(.85f);
        FishingAudioDirector director = Object.FindFirstObjectByType<FishingAudioDirector>();
        Require(director != null && FishingBackgroundMusic.BgmVolume == .5f && FishingBackgroundMusic.SfxVolume == .5f,
            "menu settings carry into the game");
        foreach (string name in new[] { "source", "uiSource", "footstepSource" })
            Require(Mathf.Approximately(Field<AudioSource>(director, name).volume, .5f), name + " receives saved SFX gain");

        FishingBackgroundMusic.SetBgmVolume(0);
        AudioSource gameplay = Field<AudioSource>(director, "source");
        gameplay.Stop();
        gameplay.clip = tone;
        gameplay.loop = true;
        gameplay.Play();
        var sfxRms = new float[3];
        for (int i = 0; i < 3; i++)
        {
            FishingBackgroundMusic.SetSfxVolume(i * .5f);
            yield return new WaitForSecondsRealtime(.28f);
            sfxRms[i] = Rms();
        }
        CheckMixedOutput("SFX", sfxRms);
        FishingBackgroundMusic.SetSfxVolume(0);
        director.SetReeling(true);
        yield return new WaitForSecondsRealtime(.3f);
        Require(Field<AudioSource>(director, "reelSource").mute && Rms() < .0001f, "reel is fully muted at 0%");
        gameplay.Stop();

        FishingBackgroundMusic.SetBgmVolume(.5f);
        FishingBackgroundMusic.SetSfxVolume(.5f);
        FishingBackgroundMusic.SavePreferences();
        typeof(FishingBackgroundMusic).GetField("loadedPreferences", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, false);
        Require(FishingBackgroundMusic.BgmVolume == .5f && FishingBackgroundMusic.SfxVolume == .5f,
            "preferences reload from the isolated persistent store");
        Debug.Log("AUDIO_REVIEW_OK: slider events, single release preview, menu/game persistence, and actual mixer output.");
    }

    private float Rms()
    {
        AudioListener.GetOutputData(buffer, 0);
        float sum = 0f;
        foreach (float value in buffer) sum += value * value;
        return Mathf.Sqrt(sum / buffer.Length);
    }

    private static void CheckMixedOutput(string label, float[] levels)
    {
        Debug.Log($"AUDIO_OUTPUT {label}: 0% = {levels[0]:F6}, 50% = {levels[1]:F6}, 100% = {levels[2]:F6}");
        Require(levels[0] < .0001f && levels[2] > .001f && Mathf.Abs(levels[1] / levels[2] - .5f) < .12f,
            label + " listener output must show silence and approximately half / full amplitude");
    }

    private static T Field<T>(object instance, string name) where T : class =>
        (T)instance.GetType().GetField(name, Private).GetValue(instance);

    private static void Require(bool condition, string title)
    {
        if (!condition) throw new InvalidOperationException("Audio review: " + title);
    }
}
