using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public sealed class FishingOpeningSettings
{
    [Range(.2f, 1.2f)] public float FadeSeconds = .65f;
}

public sealed class FishingOpeningSequence : MonoBehaviour
{
    private EarlyGameQuestSystem progression;
    private GameSaveSystem saveSystem;
    private PixelCharacter player;
    private Camera gameCamera;
    private CameraFollow2D cameraFollow;
    private FishingSpotDefinition firstLake;
    private FishingOpeningSettings settings;
    private FishingVillageStory script;
    private FishingAudioDirector audio;
    private Func<bool> endingReady;
    private Func<string> endingSummary;
    private Func<int> originalDebt;
    private Texture2D shadowFish;
    private Coroutine sequence;
    private FishingStoryShot shot;
    private string sentence = "";
    private string speaker = "";
    private float characters;
    private float fade = 1f;
    private int shotIndex;
    private bool ending;
    public bool IsPresentationPreview { get; private set; }
    private bool summary;
    private bool isBlocking;
    private int finishedFrame = -1;

    public bool IsBlocking => isBlocking || finishedFrame == Time.frameCount;

    public void Setup(EarlyGameQuestSystem questSystem, GameSaveSystem gameSave, PixelCharacter playerCharacter,
        Camera cameraComponent, CameraFollow2D follow, FishingSpotDefinition lake, FishingOpeningSettings openingSettings,
        FishingVillageStory villageStory, FishingAudioDirector director, Texture2D silhouette,
        Func<bool> canShowEnding, Func<string> getSummary, Func<int> getOriginalDebt)
    {
        progression = questSystem;
        saveSystem = gameSave;
        player = playerCharacter;
        gameCamera = cameraComponent;
        cameraFollow = follow;
        firstLake = lake;
        settings = openingSettings ?? new FishingOpeningSettings();
        script = villageStory;
        audio = director;
        shadowFish = silhouette;
        endingReady = canShowEnding;
        endingSummary = getSummary;
        originalDebt = getOriginalDebt;
        saveSystem.NewGameStarted += PlayIfNeeded;
        PlayIfNeeded();
    }

    public void PlayIfNeeded()
    {
        if (progression.OpeningSeen || isBlocking) return;
        Begin(false);
    }

    private void Update()
    {
        if (!isBlocking && progression != null && progression.OpeningSeen && !progression.EndingSeen &&
            (endingReady?.Invoke() ?? false)) Begin(true);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public void ReplayEndingForPresentation()
    {
        if (sequence != null) StopCoroutine(sequence);
        Begin(epilogue: true, preview: true);
    }
#endif

    private void Begin(bool epilogue, bool preview = false)
    {
        ending = epilogue;
        IsPresentationPreview = preview;
        shot = null;
        sentence = speaker = "";
        fade = 1f;
        summary = false;
        isBlocking = true;
        player.StopMovement();
        player.SetVisible(epilogue);
        cameraFollow.enabled = false;
        sequence = StartCoroutine(PlaySequence(epilogue ? script.Epilogue : script.Prologue));
    }

    private IEnumerator PlaySequence(FishingStoryShot[] shots)
    {
        yield return null; // Do not consume the input that started a scene.
        if (shots != null)
            for (shotIndex = 0; shotIndex < shots.Length; shotIndex++)
            {
                shot = shots[shotIndex];
                if (shot == null) continue;
                sentence = "";
                fade = 1f;
                PositionCamera();
                FishingBackgroundMusic.UseStoryMusic(shot.Music);
                if (shot.Sound != null) audio?.PlayStoryCue(shot.Sound);
                else if (!ending && shotIndex == 1) audio?.PlaySplash();
                bool skip = false;
                float transition = Mathf.Max(.1f, settings.FadeSeconds);
                while (fade > 0f && !skip)
                {
                    fade = Mathf.MoveTowards(fade, 0f, Time.unscaledDeltaTime / transition);
                    skip = Input.GetKeyDown(KeyCode.Escape);
                    if (!skip) yield return null;
                }
                if (!skip && shot.Lines != null)
                    foreach (string entry in shot.Lines)
                    {
                        string raw = entry ?? "";
                        int separator = raw.IndexOf('|');
                        speaker = separator >= 0 ? raw.Substring(0, separator) : "";
                        sentence = separator >= 0 ? raw.Substring(separator + 1) : raw;
                        characters = 0f;
                        float time = 0f;
                        while (true)
                        {
                            yield return null;
                            time += Time.unscaledDeltaTime;
                            if (Input.GetKeyDown(KeyCode.Escape)) { skip = true; break; }
                            if (!ending && shotIndex == 1 && time < .45f)
                                gameCamera.transform.position += Vector3.right * Mathf.Sin(time * 64f) * .008f;
                            characters = Mathf.Min(sentence.Length, characters + Time.unscaledDeltaTime * 24f);
                            if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
                            {
                                if (characters >= sentence.Length) break;
                                characters = sentence.Length;
                            }
                            if (characters >= sentence.Length && time >= Mathf.Clamp(sentence.Length / 17f + 2.6f, 3f, 6f))
                                break;
                        }
                        if (skip) break;
                    }
                if (skip) break;
                while (fade < 1f)
                {
                    fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / transition);
                    yield return null;
                    if (Input.GetKeyDown(KeyCode.Escape)) { skip = true; break; }
                }
                if (skip) break;
            }

        if (ending)
        {
            summary = true;
            sentence = "";
            fade = 0f;
            sequence = null;
            if (!IsPresentationPreview)
            {
                progression.MarkEndingSeen();
                saveSystem.Save();
            }
        }
        else
        {
            if (!Input.GetKeyDown(KeyCode.Escape))
            {
                shot = null;
                sentence = "";
                fade = 0f;
                characters = float.MaxValue;
                yield return new WaitForSecondsRealtime(.85f);
            }
            Finish();
        }
    }

    private void PositionCamera()
    {
        Vector2 target = player.transform.position;
        if (firstLake != null && firstLake.WaterCenter != Vector2.zero)
        {
            Vector2 shore = firstLake.ShorePosition;
            if (!ending && shotIndex < 4) target = shotIndex == 2 ? shore : firstLake.WaterCenter;
            if (ending) target = Vector2.Lerp(target, shore, shotIndex == 1 ? .85f : .5f);
        }
        gameCamera.transform.position = new Vector3(target.x, target.y, -10f);
    }

    // Also used by the isolated editor review to finish the intro without injecting OS keys.
    private void Finish()
    {
        if (sequence != null) StopCoroutine(sequence);
        sequence = null;
        shot = null;
        sentence = "";
        fade = 0f;
        summary = false;
        player.SetVisible(true);
        cameraFollow.enabled = true;
        cameraFollow.SnapToTarget();
        FishingBackgroundMusic.UseStoryMusic(null);
        if (!ending)
        {
            progression.MarkOpeningSeen();
            saveSystem.MarkDirty();
        }
        finishedFrame = Time.frameCount;
        isBlocking = false;
        bool resumeUnseenOpening = IsPresentationPreview && !progression.OpeningSeen;
        IsPresentationPreview = false;
        if (resumeUnseenOpening) PlayIfNeeded();
    }

    private void OnGUI()
    {
        if (!isBlocking) return;
        FishingUiTheme.Ensure();
        Matrix4x4 previous = GUI.matrix;
        int previousDepth = GUI.depth;
        GUI.depth = -35;
        float scale = FishingUiTheme.GetUiScale();
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        Rect canvas = new(0, 0, width, height);
        if (shot?.Background != null) GUI.DrawTexture(canvas, shot.Background, ScaleMode.ScaleAndCrop);
        if (shot != null)
        {
            Color tint = shot.Tint;
            tint.a = shot.Background != null ? .16f : .55f;
            FishingUiTheme.DrawFlatRect(canvas, tint);
        }
        if (!ending && shot != null && shotIndex == 1)
            for (int i = 0; i < 34; i++)
            {
                float x = (i * 211.7f) % width;
                float y = Mathf.Repeat(i * 93.4f + Time.unscaledTime * (250f + i % 5 * 24f), height);
                FishingUiTheme.DrawFlatRect(new Rect(x, y, 2f, 21f), new Color(.77f, .88f, .98f, .28f));
            }
        if (!ending && shot != null && shotIndex == 3 && shadowFish != null)
        {
            Color old = GUI.color;
            GUI.color = new Color(.03f, .08f, .11f, .45f);
            GUI.DrawTexture(new Rect(width * .36f, height * .28f, width * .28f, height * .27f), shadowFish, ScaleMode.ScaleToFit);
            GUI.color = old;
        }

        if (summary)
        {
            Rect panel = new((width - Mathf.Min(620f, width - 34f)) / 2f, Mathf.Max(16f, height * .18f),
                Mathf.Min(620f, width - 34f), Mathf.Min(495f, height * .77f));
            FishingUiTheme.DrawDim(canvas);
            FishingUiTheme.DrawPanel(panel);
            GUI.Label(new Rect(panel.x + 16f, panel.y + 20f, panel.width - 32f, 44f), "게임 클리어", FishingUiTheme.Title);
            var wrapped = new GUIStyle(FishingUiTheme.BodyCentered) { wordWrap = true };
            GUI.Label(new Rect(panel.x + 18f, panel.y + 69f, panel.width - 36f, panel.height - 136f), endingSummary?.Invoke(), wrapped);
            float buttonWidth = (panel.width - 46f) * .5f;
            if (FishingUiTheme.StyledButton(new Rect(panel.x + 18f, panel.yMax - 55f, buttonWidth, 38f), "계속 플레이하기", primary: true))
                Finish();
            if (FishingUiTheme.StyledButton(new Rect(panel.x + 28f + buttonWidth, panel.yMax - 55f, buttonWidth, 38f), "메인 메뉴로 돌아가기"))
            {
                Finish();
                SceneManager.LoadScene("StartScene");
            }
        }
        else if (shot != null)
        {
            var header = new Rect(0f, 0f, width, Mathf.Min(122f, height * .19f));
            FishingUiTheme.DrawFlatRect(header, new Color(.065f, .055f, .049f, .88f));
            GUI.Label(new Rect(10f, 17f, width - 20f, 43f), shot.Title, FishingUiTheme.Title);
            string caption = ending && shotIndex == 0 ? $"시작할 때의 빚  {originalDebt?.Invoke():N0}G → 0G" : shot.Caption;
            FishingUiTheme.ColoredLabel(new Rect(10f, 57f, width - 20f, 35f), caption,
                FishingUiTheme.OverlaySmallCentered, FishingUiTheme.Gold);
            var bar = new Rect(0f, height * .74f, width, height * .26f);
            FishingUiTheme.DrawFlatRect(bar, new Color(.07f, .055f, .045f, .94f));
            var style = new GUIStyle(FishingUiTheme.BodyCentered) { wordWrap = true, fontSize = 22 };
            string prefix = string.IsNullOrEmpty(speaker) ? "" : speaker + "  ·  ";
            int visible = Mathf.Min(sentence.Length, Mathf.FloorToInt(characters));
            GUI.Label(new Rect(width * .1f, bar.y + 5f, width * .8f, bar.height - 42f),
                prefix + sentence.Substring(0, visible), style);
            FishingUiTheme.ColoredLabel(new Rect(12f, height - 35f, width - 24f, 25f),
                "Space / 클릭 · 다음     Esc · 건너뛰기", FishingUiTheme.OverlaySmallCentered, FishingUiTheme.Cream);
        }
        else
        {
            FishingUiTheme.DrawDim(canvas);
            GUI.Label(new Rect(16f, height * .43f, width - 32f, 60f), "인생 2회차 : 어부", FishingUiTheme.Title);
        }
        if (!summary && fade > 0f) FishingUiTheme.DrawFlatRect(canvas, new Color(0f, 0f, 0f, fade));
        GUI.matrix = previous;
        GUI.depth = previousDepth;
    }

    private void OnDestroy()
    {
        if (saveSystem != null) saveSystem.NewGameStarted -= PlayIfNeeded;
        if (isBlocking) FishingBackgroundMusic.UseStoryMusic(null);
    }
}
