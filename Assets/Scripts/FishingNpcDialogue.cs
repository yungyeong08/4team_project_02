using System.Collections.Generic;
using UnityEngine;

public sealed class FishingNpcDialogue : MonoBehaviour
{
    private const float TalkRange = 1.6f;

    private sealed class Npc
    {
        public string Id;
        public Transform Root;
        public SpriteRenderer Renderer;
        public Sprite Front;
        public Sprite Back;
        public Sprite Left;
        public Sprite Right;
        public Sprite Portrait;
        public Sprite FrontIdleSecond; public Sprite FrontIdleThird;
    }

    private readonly List<Npc> villagers = new();
    private PixelCharacter player;
    private EarlyGameQuestSystem quests;
    private FishingVillageStory story;
    private FishingAudioDirector audio;
    private Sprite speakerSprite;
    private System.Action afterDialogue;
    private int idleDialogueIndex;
    private System.Func<bool> hideMarkers;
    private Npc current;
    private string[] lines = System.Array.Empty<string>();
    private readonly List<EarlyQuestDefinition> choices = new();
    private EarlyQuestDefinition offer;
    private bool showQuestList;
    private int line;
    private float characters;
    private int closedFrame = -1;
    private GUIStyle dialogueBody;
    private GUIStyle dialogueName;
    private GUIStyle dialogueButton;
    private static readonly Color Parchment = new(.97f, .91f, .77f);
    private static readonly Color Ink = new(.29f, .17f, .12f);
    private static readonly Color Wood = new(.54f, .36f, .24f);

    public bool IsBlocking => current != null || closedFrame == Time.frameCount;
    public bool IsOpen => current != null;

    public void Setup(PixelCharacter character, EarlyGameQuestSystem questSystem, FishingVillageStory text,
        Transform world, Vector2 veteranPosition, Vector2 merchantPosition, System.Func<bool> markerBlocker,
        FishingAudioDirector audioDirector)
    {
        player = character;
        quests = questSystem;
        story = text;
        hideMarkers = markerBlocker;
        audio = audioDirector;
        Texture2D playerArt = Resources.Load<Texture2D>("Sprites/Player/MainCharacter/Player1");
        if (playerArt != null) speakerSprite = Sprite.Create(playerArt, new Rect(0, 0, playerArt.width, playerArt.height), Vector2.one * .5f);
        AddVillager(world, EarlyGameQuestSystem.VeteranNpcId, veteranPosition);
        AddVillager(world, EarlyGameQuestSystem.MerchantNpcId, merchantPosition);
        quests.SetNpcLocator(Locate);
    }

    private void AddVillager(Transform parent, string npcId, Vector2 position)
    {
        GameObject prefab = Resources.Load<GameObject>($"Sprites/Npc/{npcId}/{npcId}");
        GameObject root = prefab != null ? Instantiate(prefab, parent) : new GameObject();
        root.name = FishingVillageStory.NpcName(npcId);
        root.transform.SetParent(parent, false);
        root.transform.position = position;
        if (!root.TryGetComponent(out CircleCollider2D collider))
        {
            collider = root.AddComponent<CircleCollider2D>();
            collider.radius = .22f;
            collider.offset = new Vector2(0, .14f);
        }
        if (!root.TryGetComponent(out SpriteRenderer renderer)) renderer = root.AddComponent<SpriteRenderer>();
        var npc = new Npc
        {
            Id = npcId,
            Root = root.transform,
            Renderer = renderer,
            Front = Load(npcId, "Idle_Front_01"),
            Back = Load(npcId, "Idle_Back"),
            Left = Load(npcId, "Idle_Left"),
            Right = Load(npcId, "Idle_Right"),
            Portrait = Load(npcId, "Portrait"),
            FrontIdleSecond = Load(npcId, "Idle_Front_02"),
            FrontIdleThird = Load(npcId, "Idle_Front_03")
        };
        npc.Renderer.sprite = npc.Front;
        npc.Renderer.sortingOrder = 4;
        villagers.Add(npc);
    }

    private static Sprite Load(string id, string name) => Resources.Load<Sprite>($"Sprites/Npc/{id}/{name}");

    public Vector2? Locate(string id)
    {
        Npc npc = villagers.Find(candidate => candidate.Id == id);
        return npc == null ? null : (Vector2)npc.Root.position;
    }

    public string FindNearest(Vector2 playerPosition, out float distance)
    {
        distance = float.PositiveInfinity;
        string result = null;
        foreach (Npc npc in villagers)
        {
            float currentDistance = Vector2.Distance(playerPosition, npc.Root.position);
            if (currentDistance > TalkRange || currentDistance >= distance) continue;
            distance = currentDistance;
            result = npc.Id;
        }
        return result;
    }

    public bool Begin(string npcId)
    {
        if (IsBlocking || player == null) return false;
        Npc npc = villagers.Find(candidate => candidate.Id == npcId);
        if (npc == null || Vector2.Distance(player.transform.position, npc.Root.position) > TalkRange) return false;
        current = npc;
        player.StopMovement();
        string greetingId = npcId + "_first";
        bool firstMeeting = !quests.HasSeenStoryBeat(greetingId);
        quests.NotifyNpcTalked(npcId);
        choices.Clear();
        if (npcId == EarlyGameQuestSystem.MerchantNpcId && quests.CanShowFinalDialogue)
        {
            FishingStoryDialogue ending = story.FindDialogue(EarlyGameQuestSystem.FinalDebtQuestId, true);
            ShowLines(ending?.Lines ?? new[] { "남은 빚은 이제 0G입니다. 정말 수고하셨어요." },
                onRead: quests.CompleteFinalDialogue);
            return true;
        }
        foreach (EarlyQuestDefinition quest in quests.Quests)
            if (quest != null && quest.QuestGiverNpcId == npcId && (quests.CanReport(quest.Id) || quests.CanAccept(quest)))
                choices.Add(quest);
        choices.Sort(CompareChoices);

        if (firstMeeting && !choices.Exists(quest => quests.CanReport(quest.Id)))
        {
            ShowLines(npcId == EarlyGameQuestSystem.VeteranNpcId ? story.VeteranGreeting : story.MerchantGreeting,
                listAfter: choices.Count > 0, onRead: () => quests.MarkStoryBeat(greetingId));
        }
        else if (choices.Count == 0)
        {
            EarlyQuestDefinition pending = quests.ActiveQuest ?? quests.NextMainQuest;
            string message;
            if (pending?.Id == EarlyGameQuestSystem.LegendaryQuestId && !quests.LegendaryAvailable &&
                npcId == EarlyGameQuestSystem.VeteranNpcId)
                message = "상급 호수에 전설의 물고기가 나타나면 다시 찾아오게. 지금은 그 녀석의 흔적만 남아 있네.";
            else if (pending != null && pending.QuestGiverNpcId == npcId && quests.ActiveQuest == pending)
                message = npcId == EarlyGameQuestSystem.MerchantNpcId
                    ? $"천천히 하셔도 돼요. {pending.Description} ({quests.QuestProgress:N0}/{pending.TargetAmount:N0})"
                    : $"서두르지 말게. {pending.Description} ({quests.QuestProgress:N0}/{pending.TargetAmount:N0})";
            else if (pending != null && pending.QuestGiverNpcId != npcId)
                message = $"{FishingVillageStory.NpcName(pending.QuestGiverNpcId)}에게 들러 보게.";
            else
            {
                bool merchant = npcId == EarlyGameQuestSystem.MerchantNpcId;
                string[] idle = quests.EndingSeen ? (merchant ? story.MerchantAfter : story.VeteranAfter) :
                    quests.IsQuestCompleted("main_11_rare") ? (merchant ? story.MerchantMiddle : story.VeteranMiddle) :
                    (merchant ? story.MerchantIdle : story.VeteranIdle);
                message = idle == null || idle.Length == 0 ? "오늘도 낚시하기 좋은 날이군." : idle[idleDialogueIndex++ % idle.Length];
            }
            ShowLines(new[] { message });
        }
        else ShowLines(System.Array.Empty<string>(), listAfter: true);
        return true;
    }

    private int CompareChoices(EarlyQuestDefinition a, EarlyQuestDefinition b)
    {
        int reportOrder = quests.CanReport(b.Id).CompareTo(quests.CanReport(a.Id));
        return reportOrder != 0 ? reportOrder : a.Type.CompareTo(b.Type);
    }

    private void SelectQuest(EarlyQuestDefinition quest)
    {
        if (quests.CanReport(quest.Id))
        {
            string npcId = current.Id;
            FishingStoryDialogue beat = story.FindDialogue(quest.Id, true);
            string[] report = beat?.Lines ?? (quest.Id switch
            {
                EarlyGameQuestSystem.BeginnerQuestId => story.FirstCatchReport,
                EarlyGameQuestSystem.FirstSaleQuestId => story.FirstSaleReport,
                _ => new[] { quest.RewardGold > 0 ? $"약속한 보상 {quest.RewardGold:N0}G를 받게." : "수고했네." }
            });
            ShowLines(report, onRead: () =>
            {
                quests.MarkStoryBeat(beat?.Id ?? "report_" + quest.Id);
                quests.TryReportQuest(quest.Id, npcId);
            });
        }
        else if (quests.CanAccept(quest))
        {
            string hint = quest.Id switch
            {
                EarlyGameQuestSystem.BeginnerQuestId => "\n연못은 마을 입구 옆에 있어. 물가 표지판 앞에서 F를 눌러 보게.",
                EarlyGameQuestSystem.FirstSaleQuestId => "\n옆 건물에서 팔 수 있네. 가지고 있는 물고기가 모자라면 연못으로 돌아가게.",
                "main_01_new_rod" => "\n먼저 광장 아래 상점에서 튼튼한 낚싯대를 마련하게.",
                "main_09_new_area" => "\n광장 북쪽으로 난 오솔길을 따라가게.",
                "main_15_challenge" => "\n광장 동쪽 길을 따라가면 상급 호수가 나오네.",
                _ => ""
            };
            FishingStoryDialogue beat = story.FindDialogue(quest.Id, false);
            ShowLines(beat?.Lines ?? new[] { quest.Description + hint }, pendingOffer: quest,
                onRead: () => quests.MarkStoryBeat(beat?.Id ?? "brief_" + quest.Id));
        }
    }

    private void ShowLines(string[] dialogue, bool listAfter = false, EarlyQuestDefinition pendingOffer = null,
        System.Action onRead = null)
    {
        lines = dialogue ?? System.Array.Empty<string>();
        line = 0;
        characters = 0f;
        showQuestList = listAfter;
        offer = pendingOffer;
        afterDialogue = onRead;
    }

    private string RawLine => line < lines.Length ? lines[line] ?? "" : "";
    private bool PlayerSpeaking => RawLine.StartsWith("나|", System.StringComparison.Ordinal);
    private string CurrentLine => PlayerSpeaking ? RawLine.Substring(2) : RawLine;

    private void Advance()
    {
        if (line >= lines.Length) return;
        if (characters < CurrentLine.Length)
        {
            characters = CurrentLine.Length;
            return;
        }
        if (story.DialogueAdvance != null) audio?.PlayStoryCue(story.DialogueAdvance);
        else audio?.PlayUiClick();
        line++;
        characters = 0f;
        if (line >= lines.Length)
        {
            var complete = afterDialogue;
            afterDialogue = null;
            complete?.Invoke();
            if (!showQuestList && offer == null) Close();
        }
    }

    public void DismissForPresentation()
    {
        if (IsOpen) Close();
    }

    private void Close()
    {
        current = null;
        offer = null;
        afterDialogue = null;
        closedFrame = Time.frameCount;
    }

    private void Update()
    {
        foreach (Npc npc in villagers)
        {
            if (npc == current)
            {
                Vector2 delta = player.transform.position - npc.Root.position;
                Sprite facing = Mathf.Abs(delta.x) > Mathf.Abs(delta.y) ? (delta.x < 0 ? npc.Left : npc.Right) :
                    delta.y > 0 ? npc.Back : npc.Front;
                npc.Renderer.sprite = facing != null ? facing : npc.Front;
            }
            else
            {
                float offset = npc.Id == EarlyGameQuestSystem.MerchantNpcId ? 1.1f : 0f;
                float time = Mathf.Repeat(Time.unscaledTime + offset, 3.8f);
                Sprite frame = time < 3.48f ? npc.Front : time < 3.65f ? npc.FrontIdleSecond : npc.FrontIdleThird;
                npc.Renderer.sprite = frame != null ? frame : npc.Front;
            }
        }
        if (current == null) return;
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        characters += Time.unscaledDeltaTime * 45f;
        if (Input.GetKeyDown(KeyCode.Space)) Advance();
    }

    private void OnGUI()
    {
        if (current == null && (hideMarkers?.Invoke() ?? false)) return;
        FishingUiTheme.Ensure();
        float scale = FishingUiTheme.GetUiScale();
        Matrix4x4 previous = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        int previousDepth = GUI.depth;
        if (current == null) DrawMarkers(scale);
        else DrawDialogue(Screen.width / scale, Screen.height / scale);
        GUI.depth = previousDepth;
        GUI.matrix = previous;
    }

    private void DrawMarkers(float scale)
    {
        Camera camera = Camera.main;
        if (camera == null) return;
        foreach (Npc npc in villagers)
        {
            NpcQuestMarker marker = quests.GetNpcMarker(npc.Id);
            if (marker == NpcQuestMarker.None) continue;
            Vector3 position = camera.WorldToScreenPoint(npc.Root.position + Vector3.up * 1.5f);
            if (position.z <= 0 || position.x < 0 || position.x > Screen.width || position.y < 0 || position.y > Screen.height) continue;
            string glyph = marker is NpcQuestMarker.Report or NpcQuestMarker.Active ? "?" : "!";
            Color color = marker is NpcQuestMarker.Report or NpcQuestMarker.Offer ? FishingUiTheme.Gold : new Color(.74f, .74f, .71f);
            FishingUiTheme.DrawOutlinedLabel(new Rect(position.x / scale - 18, (Screen.height - position.y) / scale - 18, 36, 36),
                glyph, FishingUiTheme.Title, color);
        }
    }

    private void DrawDialogue(float width, float height)
    {
        GUI.depth = -20;
        bool selectingQuest = line >= lines.Length && showQuestList;
        bool confirmingOffer = line >= lines.Length && offer != null;
        float cardWidth = Mathf.Min(830f, width - 36f);
        float cardHeight = selectingQuest ? 244f : 222f;
        Rect card = new((width - cardWidth) * .5f, height - cardHeight - 20f, cardWidth, cardHeight);
        if (dialogueBody == null)
        {
            dialogueBody = new GUIStyle(FishingUiTheme.OverlayDescription) { fontSize = 22, wordWrap = true };
            dialogueName = new GUIStyle(FishingUiTheme.OverlayCaption) { fontSize = 22 };
            dialogueButton = new GUIStyle(dialogueBody) { alignment = TextAnchor.MiddleCenter, fontSize = 17 };
        }
        FishingUiTheme.DrawFlatRect(card, Wood);
        FishingUiTheme.DrawFlatRect(new Rect(card.x + 3, card.y + 3, card.width - 6, card.height - 6), Parchment);
        FishingUiTheme.DrawFlatRect(new Rect(card.x + 13, card.y + 13, card.width - 26, 1), new Color(.78f, .61f, .43f));
        Sprite portrait = PlayerSpeaking && speakerSprite != null ? speakerSprite :
            current.Portrait != null ? current.Portrait : current.Front;
        float portraitSize = Mathf.Min(124f, cardWidth * .2f);
        if (portrait != null)
            GUI.DrawTexture(new Rect(card.x + 20, card.y + 38, portraitSize, cardHeight - 61), portrait.texture,
                ScaleMode.ScaleToFit, true);
        float left = card.x + portraitSize + 38;
        float textWidth = card.xMax - left - 20;
        FishingUiTheme.ColoredLabel(new Rect(left, card.y + 15, textWidth, 29), PlayerSpeaking ? "나" : FishingVillageStory.NpcName(current.Id),
            dialogueName, Ink);
        FishingUiTheme.DrawFlatRect(new Rect(left, card.y + 48, textWidth, 1), new Color(.76f, .61f, .45f));
        if (selectingQuest)
        {
            float buttonWidth = (textWidth - 10f) * .5f;
            for (int i = 0; i < choices.Count; i++)
            {
                EarlyQuestDefinition quest = choices[i];
                string prefix = quests.CanReport(quest.Id) ? "보고 · " : quest.Type == QuestType.Main ? "메인 · " : "서브 · ";
                if (DialogButton(new Rect(left + (i % 2) * (buttonWidth + 10), card.y + 57 + (i / 2) * 48, buttonWidth, 41),
                        prefix + quest.Title))
                {
                    SelectQuest(quest);
                    return;
                }
            }
        }
        else
        {
            string body = confirmingOffer ? $"{offer.Title} · 보상 {offer.RewardGold:N0}G\n{offer.Description}" :
                CurrentLine.Substring(0, Mathf.Min(CurrentLine.Length, Mathf.FloorToInt(characters)));
            FishingUiTheme.ColoredLabel(new Rect(left, card.y + 60, textWidth, 100), body,
                dialogueBody, Ink);
            if (confirmingOffer)
            {
                if (DialogButton(new Rect(left, card.yMax - 48, 115, 34), "수락", true))
                {
                    if (quests.TryAcceptQuest(offer.Id, current.Id))
                    {
                        if (story.QuestAccept != null) audio?.PlayStoryCue(story.QuestAccept);
                        else audio?.PlayUiClick();
                        Close();
                    }
                    return;
                }
                if (DialogButton(new Rect(left + 125, card.yMax - 48, 115, 34), "나중에")) Close();
                return;
            }
            if (DialogButton(new Rect(card.xMax - 218, card.yMax - 45, 198, 32), "다음 · SPACE / 클릭"))
                Advance();
            else if (Event.current.type == EventType.MouseUp && Event.current.button == 0 && card.Contains(Event.current.mousePosition))
            {
                Event.current.Use();
                Advance();
            }
        }
    }
    private bool DialogButton(Rect rect, string title, bool primary = false)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        Color fill = primary ? new Color(.76f, .81f, .64f) : new Color(.88f, .77f, .60f);
        FishingUiTheme.DrawFlatRect(rect, Wood);
        FishingUiTheme.DrawFlatRect(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2),
            hover ? Color.Lerp(fill, Color.white, .23f) : fill);
        FishingUiTheme.ColoredLabel(rect, title, dialogueButton, Ink);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }
}
