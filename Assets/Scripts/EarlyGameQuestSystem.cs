using System;
using System.Collections.Generic;
using UnityEngine;

public enum EarlyTutorialStep
{
    Move,
    ReachFirstLake,
    StartFishing,
    CatchFirstFish,
    OpenInventory,
    ReachFishMarket,
    SellFish,
    ReachRodShop,
    BuyUpgradeRod,
    Complete
}

public enum EarlyQuestGoal
{
    CatchAtSpot,
    SellFish,
    PurchaseRod,
    CatchWithUpgradedRod,
    RepayDebt,
    TalkToNpc,
    CatchFish,
    CatchUniqueFish,
    VisitArea,
    CatchRarity,
    SellRarity,
    RepayAllDebt
}

public enum QuestType { Main, Side }
public enum NpcQuestMarker { None, Locked, Active, Offer, Report }

[Serializable]
public sealed class EarlyQuestDefinition
{
    public string Id;
    public string Title;
    public string Description;
    public EarlyQuestGoal Goal;
    public int TargetAmount;
    public int RewardGold;
    [Tooltip("Fishing Spot ID used by catch/visit objectives.")]
    public string RequiredFishingSpotId;
    [Tooltip("Rod ID used by purchase objectives.")]
    public string RequiredRodId;
    public FishRarity RequiredFishRarity;
    [Tooltip("Quest that must be completed before this quest can be accepted.")]
    public string RequiredQuestId;
    public string NextQuestId;
    public QuestType Type = QuestType.Main;
    [Tooltip("NPC who offers this quest and accepts its completion report.")]
    public string QuestGiverNpcId;
    public bool AutoAccept = true;

    public EarlyQuestDefinition(string id, string title, string description, EarlyQuestGoal goal,
        int targetAmount, int rewardGold, QuestType type, string requiredFishingSpotId,
        string requiredRodId, FishRarity requiredFishRarity, string requiredQuestId,
        string nextQuestId, string questGiverNpcId, bool autoAccept)
    {
        Id = id;
        Title = title;
        Description = description;
        Goal = goal;
        TargetAmount = Mathf.Max(1, targetAmount);
        RewardGold = Mathf.Max(0, rewardGold);
        Type = type;
        RequiredFishingSpotId = requiredFishingSpotId;
        RequiredRodId = requiredRodId;
        RequiredFishRarity = requiredFishRarity;
        RequiredQuestId = requiredQuestId;
        NextQuestId = nextQuestId;
        QuestGiverNpcId = questGiverNpcId;
        AutoAccept = autoAccept;
    }
}

[Serializable]
public sealed class QuestRuntimeSaveData
{
    public string QuestId;
    public int CurrentProgress;
    public bool IsCompleted;
    public bool IsRewardGranted;
    public List<string> UniqueFishIds = new();
}

[Serializable]
public sealed class EarlyGameProgressSaveData
{
    public int TutorialStep;
    public string ActiveQuestId = "first_catch";
    public int QuestProgress;
    public List<string> CompletedQuestIds = new();
    public bool NextRegionReady;
    public bool OpeningSeen;
    public string ActiveMainQuestId = "";
    public List<string> MetNpcIds = new();
    public List<string> VisitedAreaIds = new();
    public List<string> SeenStoryBeats = new();
    public string StoryStage;
    public bool EndingSeen;
    public float PlaySeconds;
    public List<string> ActiveSideQuestIds = new();
    public List<QuestRuntimeSaveData> QuestStates = new();
}

/// <summary>Connects the existing fishing, shop, inventory, and wallet systems into the first-area progression.</summary>
public sealed class EarlyGameQuestSystem : MonoBehaviour
{
    private enum CenterNoticeKind { Objective, Information, Completion }

    private sealed class CenterNotice
    {
        public CenterNoticeKind Kind;
        public string Title;
        public string Message;
        public int Reward;
        public float Duration;
    }

    public const string FirstLakeId = "village_pond";
    public const string SecondLakeId = "deep_lake";
    public const string ThirdLakeId = "legend_lake";
    public const string UpgradeRodId = "sturdy_rod";
    public const string SecondRodId = "sturdy_rod";
    public const string ThirdRodId = "river_rod";

    private readonly List<EarlyQuestDefinition> quests = new();
    private readonly List<string> completedQuestIds = new();
    private readonly Dictionary<string, QuestRuntimeSaveData> questStates = new();
    private readonly List<string> activeSideQuestIds = new();
    private Transform player;
    private Transform fishMarket;
    private Transform rodShop;
    private PlayerWallet wallet;
    private PlayerDebt playerDebt;
    private FishingRodInventory rodInventory;
    private FishingSpotDefinition firstLake;
    private EarlyTutorialStep tutorialStep;
    private string activeMainQuestId = "";
    private bool nextRegionReady;
    private Func<bool> uiBlocked;
    private Func<string, Vector2?> npcLocator;
    private Func<string, FishingSpotDefinition> spotLocator;
    private readonly Queue<CenterNotice> completionNotices = new();
    private readonly Queue<CenterNotice> objectiveNotices = new();
    private readonly Queue<CenterNotice> informationNotices = new();
    private CenterNotice activeNotice;
    private float activeNoticeTimer;
    private float activeNoticeDuration;
    private float centerNoticeDelay;
    private bool openingSeen;
    private Texture2D questIcon;
    private readonly HashSet<string> metNpcIds = new();
    private readonly HashSet<string> visitedAreaIds = new();
    private readonly HashSet<string> seenStoryBeats = new();
    private Func<bool> canReportEnding;
    private string requiredLegendaryRod;
    private bool endingSeen;
    private float playSeconds;
    private bool legendaryAvailable = true;

    public const string VeteranNpcId = "VeteranFisher";
    public const string MerchantNpcId = "FishMerchant";
    public const string BeginnerQuestId = "main_02_beginner";
    public const string FirstSaleQuestId = "main_03_first_profit";
    public const string LegendaryQuestId = "main_17_legend";
    public const string FinalDebtQuestId = "main_18_final_debt";
    public bool EndingSeen => endingSeen;
    public bool CanShowFinalDialogue => playerDebt?.IsFullyRepaid == true && !endingSeen && !HasSeenStoryBeat("final_report");

    public void CompleteFinalDialogue()
    {
        if (!CanShowFinalDialogue) return;
        MarkStoryBeat("final_report");
        if (ActiveQuest?.Id == FinalDebtQuestId && CanReport(FinalDebtQuestId))
            TryReportQuest(FinalDebtQuestId, MerchantNpcId);
        playerDebt.TryFinishGame();
    }
    public float PlaySeconds => playSeconds;
    public string StoryStage => endingSeen ? "새로운 인생" : !openingSeen ? "모든 것을 잃은 어부" :
        IsQuestCompleted("main_16_legend_trace") ? "마지막 낚시" : IsQuestCompleted("main_11_rare") ? "전설을 향하여" :
        IsQuestCompleted("main_08_better_gear") ? "깊은 호수의 소문" : IsQuestCompleted(BeginnerQuestId) ? "새로운 시작" : "낯선 마을에서";

    public bool HasSeenStoryBeat(string id) => seenStoryBeats.Contains(id);
    public bool MarkStoryBeat(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || !seenStoryBeats.Add(id)) return false;
        ProgressChanged?.Invoke();
        return true;
    }
    public void MarkEndingSeen()
    {
        if (endingSeen) return;
        endingSeen = true;
        ProgressChanged?.Invoke();
    }
    public void ConfigureEnding(Func<bool> finalReportGate, string legendaryRod)
    {
        canReportEnding = finalReportGate;
        requiredLegendaryRod = legendaryRod;
    }

    public event Action ProgressChanged;
    public event Action<string, int> QuestCompleted;
    public event Action<string> QuestIdCompleted;
    public event Action TutorialAdvanced;
    public event Action ChapterChanged;

    public EarlyTutorialStep TutorialStep => tutorialStep;
    public EarlyQuestDefinition ActiveQuest => FindQuest(activeMainQuestId);
    public EarlyQuestDefinition NextMainQuest => ActiveQuest == null
        ? quests.Find(q => q != null && q.Type == QuestType.Main && !GetState(q.Id).IsCompleted && PrerequisiteMet(q)) : null;
    public bool LegendaryAvailable => legendaryAvailable;
    public int QuestProgress => ActiveQuest != null ? GetState(ActiveQuest.Id).CurrentProgress : 0;
    public bool NextRegionReady => nextRegionReady;
    public bool OpeningSeen => openingSeen;
    public IReadOnlyList<EarlyQuestDefinition> Quests => quests;
    public IReadOnlyList<string> CompletedQuestIds => completedQuestIds;
    public IReadOnlyList<string> ActiveSideQuestIds => activeSideQuestIds;
    public int GetQuestProgress(string questId) => FindQuest(questId) != null ? GetState(questId).CurrentProgress : 0;
    public bool IsQuestCompleted(string questId) => FindQuest(questId) != null && GetState(questId).IsCompleted;
    public bool IsQuestRewardGranted(string questId) => FindQuest(questId) != null && GetState(questId).IsRewardGranted;

    public void Setup(Transform playerTransform, PlayerWallet playerWallet, FishingSpotDefinition beginnerLake,
        Transform marketTarget, Transform shopTarget, PlayerDebt debt = null, FishingRodInventory rods = null)
    {
        player = playerTransform;
        wallet = playerWallet;
        playerDebt = debt;
        rodInventory = rods;
        firstLake = beginnerLake;
        fishMarket = marketTarget;
        rodShop = shopTarget;
        BuildQuestLine();
        ClearCenterNotices();
    }

    public void SetUiBlocker(Func<bool> blocker) => uiBlocked = blocker;
    public void SetNpcLocator(Func<string, Vector2?> locator) => npcLocator = locator;
    public void SetSpotLocator(Func<string, FishingSpotDefinition> locator) => spotLocator = locator;

    private void BuildQuestLine()
    {
        quests.Clear();
        EarlyGameQuestConfig config = Resources.Load<EarlyGameQuestConfig>("Data/EarlyGameQuestConfig");
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<EarlyGameQuestConfig>();
            config.ApplyDefaults();
        }
        else config.EnsureValid();
        questIcon = config.QuestIcon;
        if (config.Quests != null) quests.AddRange(config.Quests);
        InitializeQuestRuntime();
    }

    private void Update()
    {
        bool visualsBlocked = uiBlocked != null && uiBlocked();
        if (openingSeen && Time.timeScale > 0f) playSeconds += Time.unscaledDeltaTime;
        if (!visualsBlocked) UpdateCenterNoticeQueue();
        if (!visualsBlocked && ActiveQuest?.Id == BeginnerQuestId && tutorialStep == EarlyTutorialStep.ReachFirstLake &&
            player != null && firstLake != null && Vector2.Distance(player.position, firstLake.ShorePosition) <= 2.6f)
            AdvanceTutorial(EarlyTutorialStep.StartFishing);
    }

    public void NotifyFishingStarted(string spotId)
    {
        if (tutorialStep == EarlyTutorialStep.StartFishing && spotId == FirstLakeId)
            AdvanceTutorial(EarlyTutorialStep.CatchFirstFish);
    }

    public void NotifyFishCaught(string fishId, FishRarity rarity, string spotId, string rodId)
    {
        if (ActiveQuest?.Id == BeginnerQuestId && spotId == FirstLakeId &&
            tutorialStep is EarlyTutorialStep.ReachFirstLake or EarlyTutorialStep.StartFishing or EarlyTutorialStep.CatchFirstFish)
            AdvanceTutorial(EarlyTutorialStep.OpenInventory);
        ProcessActiveQuests(quest =>
        {
            switch (quest.Goal)
            {
                case EarlyQuestGoal.CatchFish:
                    AddQuestProgress(quest, 1);
                    break;
                case EarlyQuestGoal.CatchAtSpot when spotId == quest.RequiredFishingSpotId:
                    AddQuestProgress(quest, 1);
                    break;
                case EarlyQuestGoal.CatchWithUpgradedRod
                    when !string.IsNullOrWhiteSpace(rodId) && rodId != FishingRodCatalog.DefaultRodId:
                    AddQuestProgress(quest, 1);
                    break;
                case EarlyQuestGoal.CatchRarity when rarity == quest.RequiredFishRarity &&
                    (string.IsNullOrWhiteSpace(quest.RequiredFishingSpotId) || spotId == quest.RequiredFishingSpotId) &&
                    (quest.Id != LegendaryQuestId || string.IsNullOrEmpty(requiredLegendaryRod) || rodId == requiredLegendaryRod):
                    AddQuestProgress(quest, 1);
                    break;
                case EarlyQuestGoal.CatchUniqueFish when !string.IsNullOrWhiteSpace(fishId):
                    QuestRuntimeSaveData state = GetState(quest.Id);
                    if (!state.UniqueFishIds.Contains(fishId))
                    {
                        state.UniqueFishIds.Add(fishId);
                        SetQuestProgress(quest, state.UniqueFishIds.Count);
                    }
                    break;
            }
        });
    }

    // Retained for editor utilities and old integrations; new gameplay supplies fish identity and rarity.
    public void NotifyFishCaught(string spotId, string rodId)
        => NotifyFishCaught("", FishRarity.Common, spotId, rodId);

    public void NotifyInventoryOpened()
    {
        if (tutorialStep == EarlyTutorialStep.OpenInventory)
            AdvanceTutorial(EarlyTutorialStep.Complete);
    }

    public void NotifyFishSold(FishDefinition fish, int soldCount, int earnedGold)
    {
        if (soldCount <= 0) return;
        ProcessActiveQuests(quest =>
        {
            if (quest.Goal == EarlyQuestGoal.SellFish) AddQuestProgress(quest, soldCount);
            else if (quest.Goal == EarlyQuestGoal.SellRarity && fish != null && fish.Rarity == quest.RequiredFishRarity)
                AddQuestProgress(quest, soldCount);
        });
    }

    public void NotifyFishSold(int soldCount) => NotifyFishSold(null, soldCount, 0);

    public void NotifyRodPurchased(string rodId)
    {
        if (string.IsNullOrWhiteSpace(rodId)) return;
        ProcessActiveQuests(quest =>
        {
            if (quest.Goal == EarlyQuestGoal.PurchaseRod && rodId == quest.RequiredRodId)
                AddQuestProgress(quest, 1);
        });
    }

    public void NotifyDebtRepaid(int amount)
    {
        if (amount <= 0) return;
        ProcessActiveQuests(quest =>
        {
            if (quest.Goal == EarlyQuestGoal.RepayDebt)
            {
                AddQuestProgress(quest, amount);
                EvaluateStateObjective(quest);
            }
            else if (quest.Goal == EarlyQuestGoal.RepayAllDebt && playerDebt != null && playerDebt.RemainingDebt <= 0)
                SetQuestProgress(quest, quest.TargetAmount);
        });
    }

    public void NotifyAreaEntered(string spotId)
    {
        if (string.IsNullOrWhiteSpace(spotId)) return;
        if (visitedAreaIds.Add(spotId)) ProgressChanged?.Invoke();
        ProcessActiveQuests(quest =>
        {
            if (quest.Goal == EarlyQuestGoal.VisitArea && spotId == quest.RequiredFishingSpotId)
                SetQuestProgress(quest, quest.TargetAmount);
        });
    }

    public bool HasMetNpc(string npcId) => metNpcIds.Contains(npcId);

    public void NotifyNpcTalked(string npcId)
    {
        if (string.IsNullOrWhiteSpace(npcId)) return;
        if (metNpcIds.Add(npcId)) ProgressChanged?.Invoke();
        ProcessActiveQuests(quest =>
        {
            if (quest.Goal == EarlyQuestGoal.TalkToNpc && quest.QuestGiverNpcId == npcId)
                AddQuestProgress(quest, 1);
        });
    }

    public void SetLegendaryAvailability(bool available) => legendaryAvailable = available;

    private bool PrerequisiteMet(EarlyQuestDefinition quest) =>
        string.IsNullOrWhiteSpace(quest.RequiredQuestId) || completedQuestIds.Contains(quest.RequiredQuestId);

    public bool CanAccept(EarlyQuestDefinition quest) => quest != null && !IsQuestCompleted(quest.Id) &&
        !IsActive(quest.Id) && PrerequisiteMet(quest) &&
        (quest.Type == QuestType.Side || quest == NextMainQuest) && (quest.Id != LegendaryQuestId || legendaryAvailable);

    public bool CanReport(string questId) => FindQuest(questId) is { } quest && IsActive(questId) &&
        !GetState(questId).IsCompleted && GetState(questId).CurrentProgress >= quest.TargetAmount;

    public NpcQuestMarker GetNpcMarker(string npcId)
    {
        if (npcId == MerchantNpcId && CanShowFinalDialogue) return NpcQuestMarker.Report;
        NpcQuestMarker marker = NpcQuestMarker.None;
        foreach (EarlyQuestDefinition quest in quests)
        {
            if (quest == null || quest.QuestGiverNpcId != npcId || IsQuestCompleted(quest.Id)) continue;
            NpcQuestMarker candidate = CanReport(quest.Id) ? NpcQuestMarker.Report : CanAccept(quest)
                ? NpcQuestMarker.Offer : IsActive(quest.Id) ? NpcQuestMarker.Active : NpcQuestMarker.Locked;
            if (candidate > marker) marker = candidate;
        }
        return marker;
    }

    public bool TryAcceptQuest(string questId, string npcId)
    {
        EarlyQuestDefinition quest = FindQuest(questId);
        if (quest == null || quest.QuestGiverNpcId != npcId || !CanAccept(quest)) return false;
        if (quest.Type == QuestType.Side) activeSideQuestIds.Add(quest.Id);
        else activeMainQuestId = quest.Id;
        if (quest.Id == BeginnerQuestId && tutorialStep == EarlyTutorialStep.Move)
            AdvanceTutorial(EarlyTutorialStep.ReachFirstLake);
        EvaluateStateObjective(quest);
        ProgressChanged?.Invoke();
        return true;
    }

    public bool TryReportQuest(string questId, string npcId)
    {
        EarlyQuestDefinition quest = FindQuest(questId);
        if (quest == null || quest.QuestGiverNpcId != npcId || !CanReport(questId) ||
            (questId == FinalDebtQuestId && canReportEnding != null && !canReportEnding())) return false;
        CompleteQuest(quest);
        return true;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public bool TrySkipCurrentMainQuest()
    {
        EarlyQuestDefinition quest = ActiveQuest ?? NextMainQuest;
        // The debug shortcut must not mark the final debt or ending as cleared.
        if (quest == null || quest.Id == FinalDebtQuestId) return false;
        GetState(quest.Id).CurrentProgress = quest.TargetAmount;
        CompleteQuest(quest);
        return true;
    }
#endif

    private void AddQuestProgress(EarlyQuestDefinition quest, int amount)
    {
        if (quest == null || amount <= 0) return;
        SetQuestProgress(quest, GetState(quest.Id).CurrentProgress + amount);
    }

    private void SetQuestProgress(EarlyQuestDefinition quest, int value)
    {
        if (quest == null) return;
        QuestRuntimeSaveData state = GetState(quest.Id);
        if (state.IsCompleted) return;
        int next = Mathf.Clamp(value, 0, quest.TargetAmount);
        if (state.CurrentProgress == next) return;
        state.CurrentProgress = next;
        ProgressChanged?.Invoke();
    }

    private void CompleteQuest(EarlyQuestDefinition completed)
    {
        if (completed == null) return;
        QuestRuntimeSaveData state = GetState(completed.Id);
        if (state.IsCompleted) return;
        string previousStage = StoryStage;
        state.IsCompleted = true;
        if (!completedQuestIds.Contains(completed.Id)) completedQuestIds.Add(completed.Id);
        if (!state.IsRewardGranted)
        {
            if (completed.RewardGold > 0) wallet?.AddMoney(completed.RewardGold);
            state.IsRewardGranted = true;
        }
        QuestCompleted?.Invoke(completed.Title, completed.RewardGold);
        QuestIdCompleted?.Invoke(completed.Id);
        EnqueueCompletion("퀘스트 완료", completed.Title, completed.RewardGold, 1.45f);

        if (completed.Type == QuestType.Side)
        {
            activeSideQuestIds.Remove(completed.Id);
        }
        else
        {
            activeMainQuestId = "";
            nextRegionReady = AreAllMainQuestsCompleted();
            if (completed.Id == BeginnerQuestId) AdvanceTutorial(EarlyTutorialStep.Complete);
            if (completed.Id == FinalDebtQuestId) playerDebt?.TryFinishGame();
        }
        if (previousStage != StoryStage) AnnounceChapter();
        ProgressChanged?.Invoke();
    }

    private void EvaluateStateObjective(EarlyQuestDefinition quest)
    {
        if (quest == null) return;
        if (quest.Goal == EarlyQuestGoal.PurchaseRod && rodInventory != null && rodInventory.Owns(quest.RequiredRodId))
            SetQuestProgress(quest, quest.TargetAmount);
        else if (quest.Goal == EarlyQuestGoal.VisitArea && visitedAreaIds.Contains(quest.RequiredFishingSpotId))
            SetQuestProgress(quest, quest.TargetAmount);
        else if (quest.Goal == EarlyQuestGoal.RepayDebt && playerDebt != null &&
            (playerDebt.IsFullyRepaid || playerDebt.RemainingDebt + GetQuestProgress(quest.Id) < quest.TargetAmount))
            SetQuestProgress(quest, playerDebt.IsFullyRepaid ? quest.TargetAmount : playerDebt.LifetimeRepaid);
        else if (quest.Goal == EarlyQuestGoal.RepayAllDebt && playerDebt != null && playerDebt.IsFullyRepaid)
            SetQuestProgress(quest, quest.TargetAmount);
    }

    private void ProcessActiveQuests(Action<EarlyQuestDefinition> visitor)
    {
        EarlyQuestDefinition main = ActiveQuest;
        if (main != null) visitor(main);
        string[] sideIds = activeSideQuestIds.ToArray();
        for (int i = 0; i < sideIds.Length; i++)
        {
            EarlyQuestDefinition side = FindQuest(sideIds[i]);
            if (side != null && !GetState(side.Id).IsCompleted) visitor(side);
        }
    }

    private bool IsActive(string questId)
        => activeMainQuestId == questId || activeSideQuestIds.Contains(questId);

    private EarlyQuestDefinition FindQuest(string questId)
        => string.IsNullOrWhiteSpace(questId) ? null : quests.Find(q => q != null && q.Id == questId);

    private QuestRuntimeSaveData GetState(string questId)
    {
        if (!questStates.TryGetValue(questId, out QuestRuntimeSaveData state))
        {
            state = new QuestRuntimeSaveData { QuestId = questId };
            questStates[questId] = state;
        }
        state.UniqueFishIds ??= new List<string>();
        return state;
    }

    private void InitializeQuestRuntime()
    {
        questStates.Clear();
        completedQuestIds.Clear();
        activeSideQuestIds.Clear();
        for (int i = 0; i < quests.Count; i++)
            if (quests[i] != null && !string.IsNullOrWhiteSpace(quests[i].Id)) GetState(quests[i].Id);
        activeMainQuestId = "";
    }

    private bool AreAllMainQuestsCompleted()
        => quests.Find(q => q != null && q.Type == QuestType.Main && !GetState(q.Id).IsCompleted) == null;

    private void AdvanceTutorial(EarlyTutorialStep next)
    {
        if (next <= tutorialStep) return;
        tutorialStep = next;
        if (next != EarlyTutorialStep.Complete) EnqueueObjective(TutorialMessage, .3f);
        TutorialAdvanced?.Invoke();
        ProgressChanged?.Invoke();
    }

    public void MarkOpeningSeen()
    {
        if (openingSeen) return;
        openingSeen = true;
        AnnounceChapter();
        ProgressChanged?.Invoke();
    }

    private void AnnounceChapter()
    {
        ChapterChanged?.Invoke();
        string chapter = StoryStage switch
        {
            "낯선 마을에서" => "Chapter 1",
            "새로운 시작" => "Chapter 2",
            "깊은 호수의 소문" => "Chapter 3",
            "전설을 향하여" => "Chapter 4",
            _ => "Final Chapter"
        };
        objectiveNotices.Enqueue(new CenterNotice { Kind = CenterNoticeKind.Information, Title = chapter, Message = StoryStage, Duration = 1.7f });
        if (activeNotice == null) centerNoticeDelay = Mathf.Max(centerNoticeDelay, .2f);
    }

    public void NotifyCodexDiscovery()
    {
        if (OpeningSeen && MarkStoryBeat("codex_tutorial"))
            QueueSystemMessages("처음 낚은 물고기는 도감에 기록됩니다. C 키로 도감을 열어 보세요.");
    }

    private void QueueSystemMessages(params string[] messages)
    {
        informationNotices.Clear();
        if (messages != null)
            foreach (string message in messages)
                if (!string.IsNullOrWhiteSpace(message)) informationNotices.Enqueue(new CenterNotice
                {
                    Kind = CenterNoticeKind.Information,
                    Title = "안내",
                    Message = message,
                    Duration = 1.45f
                });
        if (activeNotice == null) centerNoticeDelay = Mathf.Max(centerNoticeDelay, .2f);
    }

    private void EnqueueObjective(string message, float delay)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        objectiveNotices.Clear();
        objectiveNotices.Enqueue(new CenterNotice
        {
            Kind = CenterNoticeKind.Objective,
            Title = "새로운 목표",
            Message = message,
            Duration = 1.35f
        });
        if (activeNotice == null) centerNoticeDelay = Mathf.Max(centerNoticeDelay, delay);
    }

    private void EnqueueCompletion(string title, string message, int reward, float duration)
    {
        completionNotices.Enqueue(new CenterNotice
        {
            Kind = CenterNoticeKind.Completion,
            Title = title,
            Message = message,
            Reward = reward,
            Duration = duration
        });
        if (activeNotice == null) centerNoticeDelay = Mathf.Max(centerNoticeDelay, .2f);
    }

    private void UpdateCenterNoticeQueue()
    {
        float delta = Time.unscaledDeltaTime;
        if (activeNotice != null)
        {
            activeNoticeTimer -= delta;
            if (activeNoticeTimer <= 0f)
            {
                activeNotice = null;
                activeNoticeTimer = 0f;
                centerNoticeDelay = .3f;
            }
            return;
        }

        if (centerNoticeDelay > 0f)
        {
            centerNoticeDelay -= delta;
            return;
        }

        if (completionNotices.Count > 0) activeNotice = completionNotices.Dequeue();
        else if (objectiveNotices.Count > 0) activeNotice = objectiveNotices.Dequeue();
        else if (informationNotices.Count > 0) activeNotice = informationNotices.Dequeue();
        if (activeNotice == null) return;
        activeNoticeDuration = Mathf.Max(.6f, activeNotice.Duration);
        activeNoticeTimer = activeNoticeDuration;
    }

    private void ClearCenterNotices()
    {
        completionNotices.Clear();
        objectiveNotices.Clear();
        informationNotices.Clear();
        activeNotice = null;
        activeNoticeTimer = 0f;
        activeNoticeDuration = 0f;
        centerNoticeDelay = 0f;
    }

    public EarlyGameProgressSaveData CreateSnapshot()
    {
        var states = new List<QuestRuntimeSaveData>();
        foreach (QuestRuntimeSaveData state in questStates.Values)
            states.Add(new QuestRuntimeSaveData
            {
                QuestId = state.QuestId,
                CurrentProgress = state.CurrentProgress,
                IsCompleted = state.IsCompleted,
                IsRewardGranted = state.IsRewardGranted,
                UniqueFishIds = new List<string>(state.UniqueFishIds ?? new List<string>())
            });
        return new EarlyGameProgressSaveData
        {
            TutorialStep = (int)tutorialStep,
            ActiveQuestId = ActiveQuest?.Id ?? "",
            QuestProgress = QuestProgress,
            CompletedQuestIds = new List<string>(completedQuestIds),
            NextRegionReady = nextRegionReady,
            OpeningSeen = openingSeen,
            ActiveMainQuestId = activeMainQuestId,
            MetNpcIds = new List<string>(metNpcIds),
            VisitedAreaIds = new List<string>(visitedAreaIds),
            SeenStoryBeats = new List<string>(seenStoryBeats),
            StoryStage = StoryStage,
            EndingSeen = endingSeen,
            PlaySeconds = playSeconds,
            ActiveSideQuestIds = new List<string>(activeSideQuestIds),
            QuestStates = states
        };
    }

    public void Restore(EarlyGameProgressSaveData saved)
    {
        if (quests.Count == 0) BuildQuestLine();
        if (saved == null)
        {
            ResetProgress();
            return;
        }

        InitializeQuestRuntime();
        metNpcIds.Clear();
        visitedAreaIds.Clear();
        if (saved.MetNpcIds != null) metNpcIds.UnionWith(saved.MetNpcIds);
        if (saved.VisitedAreaIds != null) visitedAreaIds.UnionWith(saved.VisitedAreaIds);
        seenStoryBeats.Clear();
        if (saved.SeenStoryBeats != null) seenStoryBeats.UnionWith(saved.SeenStoryBeats);
        endingSeen = saved.EndingSeen;
        playSeconds = float.IsNaN(saved.PlaySeconds) || float.IsInfinity(saved.PlaySeconds) ? 0f : Mathf.Max(0f, saved.PlaySeconds);
        tutorialStep = (EarlyTutorialStep)Mathf.Clamp(saved.TutorialStep, 0, (int)EarlyTutorialStep.Complete);
        bool hasCurrentQuestData = saved.QuestStates != null && saved.QuestStates.Count > 0;
        if (hasCurrentQuestData)
        {
            foreach (QuestRuntimeSaveData source in saved.QuestStates)
            {
                EarlyQuestDefinition definition = FindQuest(source?.QuestId);
                if (definition == null) continue;
                QuestRuntimeSaveData state = GetState(definition.Id);
                state.CurrentProgress = Mathf.Clamp(source.CurrentProgress, 0, definition.TargetAmount);
                state.IsCompleted = source.IsCompleted;
                state.IsRewardGranted = source.IsRewardGranted || source.IsCompleted;
                state.UniqueFishIds = source.UniqueFishIds != null
                    ? new List<string>(source.UniqueFishIds.FindAll(id => !string.IsNullOrWhiteSpace(id)))
                    : new List<string>();
                if (state.IsCompleted && !completedQuestIds.Contains(definition.Id)) completedQuestIds.Add(definition.Id);
            }
            activeMainQuestId = FindQuest(saved.ActiveMainQuestId) is { Type: QuestType.Main } main &&
                                !GetState(main.Id).IsCompleted && PrerequisiteMet(main) ? main.Id : "";
            activeSideQuestIds.Clear();
            if (saved.ActiveSideQuestIds != null)
                foreach (string id in saved.ActiveSideQuestIds)
                {
                    EarlyQuestDefinition side = FindQuest(id);
                    if (side != null && side.Type == QuestType.Side && !GetState(id).IsCompleted && !activeSideQuestIds.Contains(id))
                        activeSideQuestIds.Add(id);
                }
        }
        else if (saved.CompletedQuestIds != null)
        {
            foreach (string id in saved.CompletedQuestIds)
            {
                EarlyQuestDefinition quest = FindQuest(id);
                if (quest == null || IsQuestCompleted(id)) continue;
                QuestRuntimeSaveData state = GetState(id);
                state.CurrentProgress = quest.TargetAmount;
                state.IsCompleted = state.IsRewardGranted = true;
                completedQuestIds.Add(id);
            }
        }
        ProcessActiveQuests(EvaluateStateObjective);
        nextRegionReady = AreAllMainQuestsCompleted();
        openingSeen = saved.OpeningSeen || tutorialStep > EarlyTutorialStep.Move || completedQuestIds.Count > 0;
        ClearCenterNotices();
        ProgressChanged?.Invoke();
    }

    public void ResetProgress()
    {
        tutorialStep = EarlyTutorialStep.Move;
        InitializeQuestRuntime();
        nextRegionReady = false;
        openingSeen = false;
        visitedAreaIds.Clear();
        metNpcIds.Clear();
        seenStoryBeats.Clear();
        endingSeen = false;
        playSeconds = 0f;
        ClearCenterNotices();
        ProgressChanged?.Invoke();
    }

    private string TutorialMessage => tutorialStep switch
    {
        EarlyTutorialStep.Move => "마을을 둘러보세요.",
        EarlyTutorialStep.ReachFirstLake => "연못으로 이동하세요.",
        EarlyTutorialStep.StartFishing => "F로 던지고 입질을 기다리세요. Space를 누르면 오른쪽, 놓으면 왼쪽으로 움직입니다.",
        EarlyTutorialStep.CatchFirstFish => "첫 물고기를 잡아보세요.",
        EarlyTutorialStep.OpenInventory => "I 키로 가방에서 잡은 물고기를 확인할 수 있어요.",
        EarlyTutorialStep.ReachFishMarket => "물고기 판매소로 이동하세요.",
        EarlyTutorialStep.SellFish => "잡은 물고기를 판매하세요.",
        EarlyTutorialStep.ReachRodShop => "낚시 상점으로 이동하세요.",
        EarlyTutorialStep.BuyUpgradeRod => "튼튼한 낚싯대를 구매하세요.",
        _ => "튜토리얼 완료 · 현재 퀘스트를 진행하세요."
    };

    private void OnGUI()
    {
        if (uiBlocked != null && uiBlocked()) return;
        float scale = FishingUiTheme.GetUiScale();
        Matrix4x4 previous = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        FishingUiTheme.Ensure();

        FishingHudSettings hud = FishingUiTheme.Settings;
        float sideWidth = Mathf.Min(hud.SidePanelWidth + 80f, (width - hud.ScreenMargin * 4f) * .31f);

        DrawQuestPanel(width, sideWidth, hud);
        DrawCenterNotice(width, hud);
        DrawWorldMarker(scale);
        GUI.matrix = previous;
    }

    private void DrawQuestPanel(float width, float sideWidth, FishingHudSettings hud)
    {
        if (!OpeningSeen) return;
        const float extraMargin = 12f;
        EarlyQuestDefinition quest = ActiveQuest;
        EarlyQuestDefinition pending = NextMainQuest;
        Rect panel = new(width - hud.ScreenMargin - extraMargin - sideWidth, hud.ScreenMargin + extraMargin, sideWidth, 160f);
        float x = panel.x;
        if (questIcon != null)
        {
            GUI.DrawTexture(new Rect(x, panel.y, 34f, 34f), questIcon, ScaleMode.ScaleToFit, true);
            x += 42f;
        }
        string caption = CanShowFinalDialogue ? "마지막 이야기" : quest != null && CanReport(quest.Id) ? "완료 보고 가능" : StoryStage;
        FishingUiTheme.DrawOutlinedLabel(new Rect(x, panel.y + 3f, panel.xMax - x, 30f),
            caption, FishingUiTheme.OverlayCaption, FishingUiTheme.Gold);
        FishingUiTheme.DrawFlatRect(new Rect(panel.x, panel.y + 38f, panel.width, 2f), FishingUiTheme.AccentBright);

        string title;
        string description;
        string status = "";
        if (CanShowFinalDialogue)
        {
            title = "빚 전액 상환 완료";
            description = "생선 상인에게 마지막 인사를 하세요.";
        }
        else if (quest == null)
        {
            bool unavailable = pending?.Id == LegendaryQuestId && !LegendaryAvailable;
            title = pending == null ? "메인 퀘스트 완료" : unavailable ? pending.Title :
                $"{FishingVillageStory.NpcName(pending.QuestGiverNpcId)}에게 말 걸기";
            description = pending == null ? "마을에서 자유롭게 낚시할 수 있어요." : unavailable ?
                "전설 물고기가 추가되면 이 도전을 이어갈 수 있어요." :
                pending.Id == BeginnerQuestId ? "WASD 이동 · 가까이에서 F로 대화" : pending.Title;
        }
        else
        {
            title = quest.Title;
            description = CanReport(quest.Id) ? $"{FishingVillageStory.NpcName(quest.QuestGiverNpcId)}에게 돌아가기" : quest.Description;
            if (quest.Id == LegendaryQuestId && !CanReport(quest.Id) && !string.IsNullOrEmpty(requiredLegendaryRod) &&
                rodInventory != null && rodInventory.EquippedRodId != requiredLegendaryRod)
                description = "최상위 낚싯대 구입 후 I → 장비에서 장착하기";
            if (quest.Goal == EarlyQuestGoal.CatchWithUpgradedRod && !CanReport(quest.Id) &&
                rodInventory?.EquippedRodId == FishingRodCatalog.DefaultRodId)
                description = rodInventory.Owns(UpgradeRodId) ? "I → 장비에서 새 낚싯대를 장착하기" : "마을 상점에서 튼튼한 낚싯대 구입하기";
            string unit = quest.Goal == EarlyQuestGoal.RepayDebt ? " G" : "";
            status = quest.Goal == EarlyQuestGoal.RepayAllDebt && playerDebt != null ?
                $"남은 빚 {playerDebt.RemainingDebt:N0} G" : $"진행 {QuestProgress:N0} / {quest.TargetAmount:N0}{unit}   ·   보상 {quest.RewardGold:N0} G";
        }
        FishingUiTheme.DrawOutlinedLabel(new Rect(panel.x, panel.y + 45, panel.width, 38), title,
            FishingUiTheme.OverlayDescription, FishingUiTheme.Cream);
        FishingUiTheme.DrawOutlinedLabel(new Rect(panel.x, panel.y + 84, panel.width, 46), description,
            FishingUiTheme.OverlayDescription, FishingUiTheme.Cream);
        FishingUiTheme.DrawOutlinedLabel(new Rect(panel.x, panel.y + 129, panel.width, 25), status,
            FishingUiTheme.OverlaySmall, FishingUiTheme.AccentBright);
        if (activeSideQuestIds.Count > 0)
            FishingUiTheme.DrawOutlinedLabel(new Rect(panel.x, panel.y + 154, panel.width, 25), GetActiveSideSummary(),
                FishingUiTheme.OverlaySmall, FishingUiTheme.Cream);
    }

    private string GetActiveSideSummary()
    {
        EarlyQuestDefinition side = activeSideQuestIds.Count > 0 ? FindQuest(activeSideQuestIds[0]) : null;
        if (side == null) return "";
        QuestRuntimeSaveData state = GetState(side.Id);
        string suffix = activeSideQuestIds.Count > 1 ? $"  외 {activeSideQuestIds.Count - 1}개" : "";
        return $"서브 · {side.Title}  {state.CurrentProgress:N0}/{side.TargetAmount:N0}{suffix}";
    }

    private void DrawCenterNotice(float width, FishingHudSettings hud)
    {
        if (activeNotice == null || activeNoticeTimer <= 0f) return;
        float elapsed = activeNoticeDuration - activeNoticeTimer;
        float alpha = Mathf.Clamp01(Mathf.Min(elapsed / .2f, activeNoticeTimer / .22f));
        float yOffset = Mathf.Lerp(-12f, 0f, Mathf.Clamp01(elapsed / .2f));
        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        if (activeNotice.Kind == CenterNoticeKind.Completion)
        {
            Rect card = new((width - 560f) * .5f, 318f + yOffset, 560f, 132f);
            FishingUiTheme.DrawOutlinedLabel(new Rect(card.x + 24f, card.y + 15f, card.width - 48f, 34f),
                activeNotice.Title, FishingUiTheme.Title, FishingUiTheme.Gold);
            FishingUiTheme.DrawOutlinedLabel(new Rect(card.x + 24f, card.y + 51f, card.width - 48f, 42f),
                activeNotice.Message, FishingUiTheme.OverlayBodyCentered, FishingUiTheme.Cream);
            if (activeNotice.Reward > 0)
                FishingUiTheme.DrawOutlinedLabel(new Rect(card.x + 24f, card.yMax - 31f, card.width - 48f, 22f),
                    $"보상  +{activeNotice.Reward:N0} G", FishingUiTheme.OverlaySmallCentered, FishingUiTheme.Gold);
        }
        else
        {
            Rect card = new((width - 600f) * .5f, hud.ScreenMargin + 136f + yOffset, 600f, 86f);
            FishingUiTheme.DrawOutlinedLabel(new Rect(card.x + 18f, card.y + 5f, card.width - 36f, 24f),
                activeNotice.Title, FishingUiTheme.OverlaySmallCentered,
                FishingUiTheme.Gold);
            FishingUiTheme.DrawOutlinedLabel(new Rect(card.x + 18f, card.y + 30f, card.width - 36f, 43f),
                activeNotice.Message, FishingUiTheme.OverlayStatusCentered, FishingUiTheme.Cream);
        }
        GUI.color = old;
    }

    private void DrawWorldMarker(float uiScale)
    {
        if (!OpeningSeen) return;
        EarlyQuestDefinition quest = ActiveQuest;
        EarlyQuestDefinition pending = NextMainQuest;
        Vector2? target = null;
        if (CanShowFinalDialogue) target = npcLocator?.Invoke(MerchantNpcId);
        else if (quest != null && CanReport(quest.Id)) target = npcLocator?.Invoke(quest.QuestGiverNpcId);
        else if (quest == null && pending != null && (pending.Id != LegendaryQuestId || LegendaryAvailable))
            target = npcLocator?.Invoke(pending.QuestGiverNpcId);
        else if (quest?.Id == BeginnerQuestId && firstLake != null) target = firstLake.ShorePosition;
        else if (quest?.Goal is EarlyQuestGoal.SellFish or EarlyQuestGoal.SellRarity && fishMarket != null)
            target = fishMarket.position;
        else if (quest != null && rodShop != null && (quest.Goal == EarlyQuestGoal.PurchaseRod ||
                 (quest.Goal == EarlyQuestGoal.CatchWithUpgradedRod && rodInventory != null && !rodInventory.Owns(UpgradeRodId)) ||
                 (quest.Id == LegendaryQuestId && !string.IsNullOrEmpty(requiredLegendaryRod) &&
                  rodInventory != null && !rodInventory.Owns(requiredLegendaryRod)))) target = rodShop.position;
        else if (quest != null && !string.IsNullOrWhiteSpace(quest.RequiredFishingSpotId) &&
                 spotLocator?.Invoke(quest.RequiredFishingSpotId) is { } objectiveSpot)
            target = objectiveSpot.ShorePosition;
        Camera camera = Camera.main;
        if (target == null || camera == null) return;
        Vector3 screen = camera.WorldToScreenPoint((Vector3)target.Value + Vector3.up * 1.9f);
        if (screen.z <= 0f) return;
        float x = screen.x / uiScale;
        float y = (Screen.height - screen.y) / uiScale;
        float logicalWidth = Screen.width / uiScale;
        float logicalHeight = Screen.height / uiScale;
        x = Mathf.Clamp(x, 34f, logicalWidth - 34f);
        y = Mathf.Clamp(y, 150f, logicalHeight - 82f);
        float bob = Mathf.Sin(Time.unscaledTime * 4f) * 5f;
        FishingUiTheme.ColoredLabel(new Rect(x - 24f, y - 45f + bob, 48f, 36f), "▼",
            FishingUiTheme.Title, FishingUiTheme.Gold);
    }
}
