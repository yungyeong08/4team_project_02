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
    [Tooltip("Optional NPC ID used by future dialogue and TalkToNpc objectives.")]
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
    public string ActiveMainQuestId = "main_01_new_rod";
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
    private Vector2 movementStart;
    private EarlyTutorialStep tutorialStep;
    private string activeMainQuestId = "";
    private bool nextRegionReady;
    private Func<bool> uiBlocked;
    private readonly Queue<CenterNotice> completionNotices = new();
    private readonly Queue<CenterNotice> objectiveNotices = new();
    private readonly Queue<CenterNotice> informationNotices = new();
    private CenterNotice activeNotice;
    private float activeNoticeTimer;
    private float activeNoticeDuration;
    private float centerNoticeDelay;
    private bool openingSeen;
    private Texture2D questIcon;
    private string lastEnteredAreaId = "";

    public event Action ProgressChanged;
    public event Action<string, int> QuestCompleted;
    public event Action<string> QuestIdCompleted;
    public event Action TutorialAdvanced;

    public EarlyTutorialStep TutorialStep => tutorialStep;
    public EarlyQuestDefinition ActiveQuest => FindQuest(activeMainQuestId);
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
        movementStart = player != null ? (Vector2)player.position : Vector2.zero;
        BuildQuestLine();
        ClearCenterNotices();
    }

    public void SetUiBlocker(Func<bool> blocker) => uiBlocked = blocker;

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
        if (!visualsBlocked) UpdateCenterNoticeQueue();
        if (player == null || tutorialStep == EarlyTutorialStep.Complete) return;

        if (tutorialStep == EarlyTutorialStep.Move && Vector2.Distance(movementStart, player.position) >= 1.35f)
            AdvanceTutorial(EarlyTutorialStep.ReachFirstLake);
        else if (tutorialStep == EarlyTutorialStep.ReachFirstLake && firstLake != null &&
                 Vector2.Distance(player.position, firstLake.ShorePosition) <= 2.6f)
            AdvanceTutorial(EarlyTutorialStep.StartFishing);
        else if (tutorialStep == EarlyTutorialStep.ReachFishMarket && fishMarket != null &&
                 Vector2.Distance(player.position, fishMarket.position) <= 2.5f)
            AdvanceTutorial(EarlyTutorialStep.SellFish);
        else if (tutorialStep == EarlyTutorialStep.ReachRodShop && rodShop != null &&
                 Vector2.Distance(player.position, rodShop.position) <= 2.5f)
            AdvanceTutorial(EarlyTutorialStep.BuyUpgradeRod);
    }

    public void NotifyFishingStarted(string spotId)
    {
        if (tutorialStep == EarlyTutorialStep.StartFishing && spotId == FirstLakeId)
            AdvanceTutorial(EarlyTutorialStep.CatchFirstFish);
    }

    public void NotifyFishCaught(string fishId, FishRarity rarity, string spotId, string rodId)
    {
        if (tutorialStep == EarlyTutorialStep.CatchFirstFish)
            AdvanceTutorial(EarlyTutorialStep.ReachFishMarket);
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
                case EarlyQuestGoal.CatchRarity when rarity == quest.RequiredFishRarity:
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
            AdvanceTutorial(EarlyTutorialStep.ReachFishMarket);
    }

    public void NotifyFishSold(FishDefinition fish, int soldCount, int earnedGold)
    {
        if (soldCount <= 0) return;
        if (tutorialStep == EarlyTutorialStep.SellFish)
            AdvanceTutorial(EarlyTutorialStep.ReachRodShop);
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
        if (tutorialStep == EarlyTutorialStep.BuyUpgradeRod && rodId == UpgradeRodId)
            AdvanceTutorial(EarlyTutorialStep.Complete);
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
            if (quest.Goal == EarlyQuestGoal.RepayDebt) AddQuestProgress(quest, amount);
            else if (quest.Goal == EarlyQuestGoal.RepayAllDebt && playerDebt != null && playerDebt.RemainingDebt <= 0)
                SetQuestProgress(quest, quest.TargetAmount);
        });
    }

    public void NotifyAreaEntered(string spotId)
    {
        if (string.IsNullOrWhiteSpace(spotId)) return;
        lastEnteredAreaId = spotId;
        ProcessActiveQuests(quest =>
        {
            if (quest.Goal == EarlyQuestGoal.VisitArea && spotId == quest.RequiredFishingSpotId)
                SetQuestProgress(quest, quest.TargetAmount);
        });
    }

    /// <summary>Future NPC dialogue hook. Existing quests do not call or require it.</summary>
    public void NotifyNpcTalked(string npcId)
    {
        if (string.IsNullOrWhiteSpace(npcId)) return;
        ProcessActiveQuests(quest =>
        {
            if (quest.Goal == EarlyQuestGoal.TalkToNpc &&
                (string.IsNullOrWhiteSpace(quest.QuestGiverNpcId) || quest.QuestGiverNpcId == npcId))
                AddQuestProgress(quest, 1);
        });
    }

    /// <summary>Acceptance hook for future NPC/side-quest UI. Current main quest remains auto-accepted.</summary>
    public bool TryAcceptQuest(string questId, string npcId = "")
    {
        EarlyQuestDefinition quest = FindQuest(questId);
        if (quest == null || GetState(quest.Id).IsCompleted || IsActive(quest.Id)) return false;
        if (!string.IsNullOrWhiteSpace(quest.RequiredQuestId) && !completedQuestIds.Contains(quest.RequiredQuestId)) return false;
        if (quest.Type == QuestType.Side)
        {
            if (!string.IsNullOrWhiteSpace(quest.QuestGiverNpcId) && quest.QuestGiverNpcId != npcId) return false;
            activeSideQuestIds.Add(quest.Id);
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(activeMainQuestId)) return false;
            activeMainQuestId = quest.Id;
        }
        EnqueueObjective(quest.Title, .2f);
        EvaluateStateObjective(quest);
        ProgressChanged?.Invoke();
        return true;
    }

    /// <summary>Testing helper used by the pause menu to advance the active main quest immediately.</summary>
    public bool TrySkipActiveMainQuest()
    {
        EarlyQuestDefinition quest = ActiveQuest;
        if (quest == null || quest.Type != QuestType.Main || GetState(quest.Id).IsCompleted) return false;
        CompleteQuest(quest);
        return true;
    }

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
        state.CurrentProgress = Mathf.Clamp(value, 0, quest.TargetAmount);
        ProgressChanged?.Invoke();
        if (state.CurrentProgress >= quest.TargetAmount) CompleteQuest(quest);
    }

    private void CompleteQuest(EarlyQuestDefinition completed)
    {
        if (completed == null) return;
        QuestRuntimeSaveData state = GetState(completed.Id);
        if (state.IsCompleted) return;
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
            EarlyQuestDefinition next = FindQuest(completed.NextQuestId);
            if (next != null)
            {
                activeMainQuestId = next.Id;
                EnqueueObjective(next.Title, .35f);
                EvaluateStateObjective(next);
            }
            else nextRegionReady = true;
        }
        ProgressChanged?.Invoke();
    }

    private void EvaluateStateObjective(EarlyQuestDefinition quest)
    {
        if (quest == null) return;
        if (quest.Goal == EarlyQuestGoal.PurchaseRod && rodInventory != null && rodInventory.Owns(quest.RequiredRodId))
            SetQuestProgress(quest, quest.TargetAmount);
        else if (quest.Goal == EarlyQuestGoal.VisitArea && lastEnteredAreaId == quest.RequiredFishingSpotId)
            SetQuestProgress(quest, quest.TargetAmount);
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
        activeMainQuestId = quests.Find(q => q != null && q.Type == QuestType.Main)?.Id ?? "";
    }

    private bool AreAllMainQuestsCompleted()
        => quests.Find(q => q != null && q.Type == QuestType.Main && !GetState(q.Id).IsCompleted) == null;

    private void AdvanceTutorial(EarlyTutorialStep next)
    {
        if (next <= tutorialStep) return;
        tutorialStep = next;
        EnqueueObjective(TutorialMessage, .3f);
        TutorialAdvanced?.Invoke();
        ProgressChanged?.Invoke();
    }

    public void MarkOpeningSeen()
    {
        if (openingSeen) return;
        openingSeen = true;
        EnqueueObjective(TutorialMessage, .35f);
        ProgressChanged?.Invoke();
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
                                !GetState(main.Id).IsCompleted ? main.Id : "";
            if (string.IsNullOrWhiteSpace(activeMainQuestId))
                activeMainQuestId = quests.Find(q => q != null && q.Type == QuestType.Main && !GetState(q.Id).IsCompleted)?.Id ?? "";
            activeSideQuestIds.Clear();
            if (saved.ActiveSideQuestIds != null)
                foreach (string id in saved.ActiveSideQuestIds)
                {
                    EarlyQuestDefinition side = FindQuest(id);
                    if (side != null && side.Type == QuestType.Side && !GetState(id).IsCompleted && !activeSideQuestIds.Contains(id))
                        activeSideQuestIds.Add(id);
                }
        }
        else
        {
            // Old saves keep inventory, money, rods, debt and tutorial state; the finalized quest line starts at Quest 01.
            activeMainQuestId = quests.Find(q => q != null && q.Type == QuestType.Main)?.Id ?? "";
        }
        nextRegionReady = AreAllMainQuestsCompleted();
        openingSeen = saved.OpeningSeen || tutorialStep > EarlyTutorialStep.Move || completedQuestIds.Count > 0;
        movementStart = player != null ? (Vector2)player.position : Vector2.zero;
        ClearCenterNotices();
        ProgressChanged?.Invoke();
    }

    public void ResetProgress()
    {
        tutorialStep = EarlyTutorialStep.Move;
        InitializeQuestRuntime();
        nextRegionReady = false;
        openingSeen = false;
        lastEnteredAreaId = "";
        movementStart = player != null ? (Vector2)player.position : Vector2.zero;
        ClearCenterNotices();
        ProgressChanged?.Invoke();
    }

    private string TutorialMessage => tutorialStep switch
    {
        EarlyTutorialStep.Move => "마을을 둘러보세요.",
        EarlyTutorialStep.ReachFirstLake => "연못으로 이동하세요.",
        EarlyTutorialStep.StartFishing => "낚시를 시작하세요.",
        EarlyTutorialStep.CatchFirstFish => "첫 물고기를 잡아보세요.",
        EarlyTutorialStep.OpenInventory => "잡은 물고기를 확인하세요.",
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

        if (!CenterNoticeSequenceActive) DrawQuestPanel(width, sideWidth, hud);
        DrawCenterNotice(width, hud);
        DrawWorldMarker(scale);
        GUI.matrix = previous;
    }

    private bool CenterNoticeSequenceActive => activeNotice != null || centerNoticeDelay > 0f ||
        completionNotices.Count > 0 || objectiveNotices.Count > 0 || informationNotices.Count > 0;

    private void DrawQuestPanel(float width, float sideWidth, FishingHudSettings hud)
    {
        const float extraMargin = 12f;
        bool showSideQuest = tutorialStep == EarlyTutorialStep.Complete && activeSideQuestIds.Count > 0;
        float panelHeight = tutorialStep != EarlyTutorialStep.Complete || ActiveQuest == null
            ? 120f : showSideQuest ? 198f : 164f;
        Rect questPanel = new(width - hud.ScreenMargin - extraMargin - sideWidth,
            hud.ScreenMargin + extraMargin, sideWidth, panelHeight);
        string questCaption = tutorialStep != EarlyTutorialStep.Complete ? "현재 목표" : "현재 퀘스트";
        if (questIcon != null)
        {
            Rect iconRect = new(questPanel.x, questPanel.y, 34f, 34f);
            GUI.DrawTexture(iconRect, questIcon, ScaleMode.ScaleToFit, true);
            FishingUiTheme.DrawOutlinedLabel(new Rect(questPanel.x + 44f, questPanel.y + 3f, questPanel.width - 44f, 28f),
                questCaption, FishingUiTheme.OverlayCaption, FishingUiTheme.Gold);
        }
        else FishingUiTheme.DrawOutlinedLabel(new Rect(questPanel.x, questPanel.y + 3f, questPanel.width, 28f),
            questCaption, FishingUiTheme.OverlayCaption, FishingUiTheme.Gold);
        FishingUiTheme.DrawFlatRect(new Rect(questPanel.x, questPanel.y + 38f, questPanel.width, 2f),
            new Color(FishingUiTheme.AccentBright.r, FishingUiTheme.AccentBright.g, FishingUiTheme.AccentBright.b, .7f));
        if (tutorialStep != EarlyTutorialStep.Complete)
        {
            FishingUiTheme.DrawOutlinedLabel(new Rect(questPanel.x, questPanel.y + 46f, questPanel.width, 38f),
                CondensedTutorialMessage, FishingUiTheme.OverlayTitle, FishingUiTheme.Cream);
            FishingUiTheme.DrawOutlinedLabel(new Rect(questPanel.x, questPanel.yMax - 27f, questPanel.width, 24f),
                "첫 플레이 가이드", FishingUiTheme.OverlaySmall, FishingUiTheme.Cream);
        }
        else if (ActiveQuest != null)
        {
            FishingUiTheme.DrawOutlinedLabel(new Rect(questPanel.x, questPanel.y + 44f, questPanel.width, 34f),
                ActiveQuest.Title, FishingUiTheme.OverlayTitle, FishingUiTheme.Cream);
            FishingUiTheme.DrawOutlinedLabel(new Rect(questPanel.x, questPanel.y + 80f, questPanel.width, 46f),
                ActiveQuest.Description, FishingUiTheme.OverlayDescription, FishingUiTheme.Cream);
            if (showSideQuest)
                FishingUiTheme.DrawOutlinedLabel(new Rect(questPanel.x, questPanel.y + 127f, questPanel.width, 28f),
                    GetActiveSideSummary(), FishingUiTheme.OverlaySmall, FishingUiTheme.Cream);
            string progressUnit = ActiveQuest.Goal == EarlyQuestGoal.RepayDebt ? " G" : "";
            string progressText = ActiveQuest.Goal == EarlyQuestGoal.RepayAllDebt && playerDebt != null
                ? $"남은 빚 {playerDebt.RemainingDebt:N0} / {playerDebt.InitialDebt:N0} G   ·   보상 게임 클리어"
                : $"진행 {QuestProgress:N0} / {ActiveQuest.TargetAmount:N0}{progressUnit}   ·   보상 {ActiveQuest.RewardGold:N0} G";
            FishingUiTheme.DrawOutlinedLabel(new Rect(questPanel.x, questPanel.yMax - 31f, questPanel.width, 28f),
                progressText,
                FishingUiTheme.OverlaySmall, FishingUiTheme.AccentBright);
        }
        else
        {
            FishingUiTheme.DrawOutlinedLabel(new Rect(questPanel.x, questPanel.y + 46f, questPanel.width, 34f),
                "첫 지역 퀘스트 완료", FishingUiTheme.OverlayTitle, FishingUiTheme.Cream);
            FishingUiTheme.DrawOutlinedLabel(new Rect(questPanel.x, questPanel.y + 81f, questPanel.width, 29f),
                "더 좋은 낚시터에 갈 준비가 되었습니다.", FishingUiTheme.OverlaySmall, FishingUiTheme.Cream);
        }
    }

    private string GetActiveSideSummary()
    {
        EarlyQuestDefinition side = activeSideQuestIds.Count > 0 ? FindQuest(activeSideQuestIds[0]) : null;
        if (side == null) return "";
        QuestRuntimeSaveData state = GetState(side.Id);
        string suffix = activeSideQuestIds.Count > 1 ? $"  외 {activeSideQuestIds.Count - 1}개" : "";
        return $"서브 · {side.Title}  {state.CurrentProgress:N0}/{side.TargetAmount:N0}{suffix}";
    }

    private string CondensedTutorialMessage => tutorialStep switch
    {
        EarlyTutorialStep.Move => "마을을 둘러보기",
        EarlyTutorialStep.ReachFirstLake => "첫 연못으로 이동",
        EarlyTutorialStep.StartFishing => "연못에서 낚시 시작",
        EarlyTutorialStep.CatchFirstFish => "첫 물고기 낚기",
        EarlyTutorialStep.OpenInventory => "잡은 물고기 확인",
        EarlyTutorialStep.ReachFishMarket => "판매소로 이동",
        EarlyTutorialStep.SellFish => "물고기 판매하기",
        EarlyTutorialStep.ReachRodShop => "낚시 상점으로 이동",
        EarlyTutorialStep.BuyUpgradeRod => "튼튼한 낚싯대 구매",
        _ => "자유롭게 낚시하기"
    };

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
        Vector3? target = tutorialStep switch
        {
            EarlyTutorialStep.ReachFishMarket or EarlyTutorialStep.SellFish when fishMarket != null => fishMarket.position,
            EarlyTutorialStep.ReachRodShop or EarlyTutorialStep.BuyUpgradeRod when rodShop != null => rodShop.position,
            EarlyTutorialStep.ReachFirstLake or EarlyTutorialStep.StartFishing when firstLake != null => firstLake.ShorePosition,
            _ => null
        };
        Camera camera = Camera.main;
        if (target == null || camera == null) return;
        Vector3 screen = camera.WorldToScreenPoint(target.Value + Vector3.up * .75f);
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
