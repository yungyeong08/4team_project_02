using System.Collections.Generic;
using UnityEngine;

/// <summary>Inspector-editable main and NPC side quest data.</summary>
[CreateAssetMenu(fileName = "EarlyGameQuestConfig", menuName = "Fishing/Quest Config")]
public sealed class EarlyGameQuestConfig : ScriptableObject
{
    [Header("HUD Art")]
    public Texture2D QuestIcon;

    [Header("Quest Line")]
    public List<EarlyQuestDefinition> Quests = new();

    public void ApplyDefaults()
    {
        Quests = new List<EarlyQuestDefinition>
        {
            Main("main_01_new_rod", "새 낚싯대 사용", "업그레이드 낚시대로 물고기 2마리 잡기",
                EarlyQuestGoal.CatchWithUpgradedRod, 2, 400, requiredQuest: "main_03_first_profit", next: "main_04_debt_start"),
            Main("main_02_beginner", "초보 낚시꾼", "첫 번째 호수에서 물고기 3마리 잡기",
                EarlyQuestGoal.CatchAtSpot, 3, 200, spot: EarlyGameQuestSystem.FirstLakeId,
                next: "main_03_first_profit"),
            Main("main_03_first_profit", "첫 번째 수익", "물고기 5마리 판매하기",
                EarlyQuestGoal.SellFish, 5, 300, requiredQuest: "main_02_beginner", next: "main_01_new_rod"),
            Main("main_04_debt_start", "빚 갚기의 시작", "빚을 500G 상환하기",
                EarlyQuestGoal.RepayDebt, 500, 100, requiredQuest: "main_01_new_rod", next: "main_05_variety"),
            Main("main_05_variety", "다양한 물고기", "서로 다른 종류의 물고기 3종 낚기",
                EarlyQuestGoal.CatchUniqueFish, 3, 300, requiredQuest: "main_04_debt_start", next: "main_06_skill"),
            Main("main_06_skill", "낚시 실력 향상", "물고기 10마리 잡기",
                EarlyQuestGoal.CatchFish, 10, 500, requiredQuest: "main_05_variety", next: "main_07_regular"),
            Main("main_07_regular", "단골 손님", "물고기 10마리 판매하기",
                EarlyQuestGoal.SellFish, 10, 400, requiredQuest: "main_06_skill", next: "main_08_better_gear"),
            Main("main_08_better_gear", "더 좋은 장비", "두 번째 낚싯대 구매하기",
                EarlyQuestGoal.PurchaseRod, 1, 500, rod: EarlyGameQuestSystem.SecondRodId,
                requiredQuest: "main_07_regular", next: "main_09_new_area"),
            Main("main_09_new_area", "새로운 낚시터", "두 번째 낚시터 방문하기",
                EarlyQuestGoal.VisitArea, 1, 300, spot: EarlyGameQuestSystem.SecondLakeId,
                requiredQuest: "main_08_better_gear", next: "main_10_adapt"),
            Main("main_10_adapt", "새로운 환경에 적응하기", "두 번째 낚시터에서 물고기 5마리 잡기",
                EarlyQuestGoal.CatchAtSpot, 5, 500, spot: EarlyGameQuestSystem.SecondLakeId,
                requiredQuest: "main_09_new_area", next: "main_11_rare"),
            Main("main_11_rare", "희귀한 물고기", "희귀 등급 물고기 2마리 잡기",
                EarlyQuestGoal.CatchRarity, 2, 700, rarity: FishRarity.Rare,
                requiredQuest: "main_10_adapt", next: "main_12_debt_path"),
            Main("main_12_debt_path", "빚 상환의 길", "빚을 추가로 2,000G 상환하기",
                EarlyQuestGoal.RepayDebt, 2000, 500, requiredQuest: "main_11_rare", next: "main_13_skilled"),
            Main("main_13_skilled", "숙련된 낚시꾼", "물고기 30마리 잡기",
                EarlyQuestGoal.CatchFish, 30, 800, requiredQuest: "main_12_debt_path", next: "main_14_best_gear"),
            Main("main_14_best_gear", "최상급 장비", "세 번째 낚싯대 구매하기",
                EarlyQuestGoal.PurchaseRod, 1, 1000, rod: EarlyGameQuestSystem.ThirdRodId,
                requiredQuest: "main_13_skilled", next: "main_15_challenge"),
            Main("main_15_challenge", "새로운 도전", "세 번째 낚시터 방문하기",
                EarlyQuestGoal.VisitArea, 1, 500, spot: EarlyGameQuestSystem.ThirdLakeId,
                requiredQuest: "main_14_best_gear", next: "main_16_legend_trace"),
            Main("main_16_legend_trace", "전설의 흔적", "서로 다른 종류의 물고기 8종 낚기",
                EarlyQuestGoal.CatchUniqueFish, 8, 1000, requiredQuest: "main_15_challenge", next: "main_17_legend"),
            Main("main_17_legend", "전설에 도전하다", "전설의 물고기 낚기",
                EarlyQuestGoal.CatchRarity, 1, 2000, spot: EarlyGameQuestSystem.ThirdLakeId, rarity: FishRarity.Legendary,
                requiredQuest: "main_16_legend_trace", next: "main_18_final_debt"),
            Main("main_18_final_debt", "마지막 빚 상환", "남은 빚 전액 상환하기",
                EarlyQuestGoal.RepayAllDebt, 1, 0, requiredQuest: "main_17_legend"),

            Side("side_veteran_practice", "낚시 연습", "물고기 5마리 잡기",
                EarlyQuestGoal.CatchFish, 5, 300, "VeteranFisher"),
            Side("side_veteran_proof", "실력 증명", "희귀 물고기 1마리 잡기",
                EarlyQuestGoal.CatchRarity, 1, 500, "VeteranFisher", FishRarity.Rare),
            Side("side_merchant_order", "오늘의 주문", "물고기 5마리 판매하기",
                EarlyQuestGoal.SellFish, 5, 300, "FishMerchant"),
            Side("side_merchant_special", "특별 주문", "고급 물고기 3마리 판매하기",
                EarlyQuestGoal.SellRarity, 3, 700, "FishMerchant", FishRarity.Uncommon)
        };
    }

    public bool EnsureValid()
    {
        if (Quests != null && Quests.Count == 22 &&
            Quests.Exists(q => q != null && q.Id == "main_01_new_rod") &&
            Quests.Exists(q => q != null && q.Id == "main_18_final_debt")) return false;
        ApplyDefaults();
        return true;
    }

    private static EarlyQuestDefinition Main(string id, string title, string description, EarlyQuestGoal goal,
        int target, int reward, string spot = "", string rod = "", FishRarity rarity = FishRarity.Common,
        string requiredQuest = "", string next = "")
        => new(id, title, description, goal, target, reward, QuestType.Main, spot, rod, rarity,
            requiredQuest, next, goal is EarlyQuestGoal.SellFish or EarlyQuestGoal.PurchaseRod or
                EarlyQuestGoal.RepayDebt or EarlyQuestGoal.RepayAllDebt ? EarlyGameQuestSystem.MerchantNpcId :
                EarlyGameQuestSystem.VeteranNpcId, false);

    private static EarlyQuestDefinition Side(string id, string title, string description, EarlyQuestGoal goal,
        int target, int reward, string npcId, FishRarity rarity = FishRarity.Common)
        => new(id, title, description, goal, target, reward, QuestType.Side, "", "", rarity,
            "", "", npcId, false);
}
